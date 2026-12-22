using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StepRecorder.Data;
using StepRecorder.Text;

namespace StepRecorder.ReadLayer;

/// <summary>
/// Suchen und Ersetzen in den Texten einer Anleitung – immer in der Sprache der Ansicht. Formatierte Texte behalten ihre Formatierung:
/// ersetzt wird in den Textläufen, nicht in der Auszeichnung; Linkziele, Querverweise und Platzhalter bleiben unberührt.
/// </summary>
public static class TextReplacer
{
    [Flags]
    public enum Scope { None = 0, Steps = 1, Notes = 2, Chapters = 4, Document = 8, All = 15 }

    /// <summary>Ersetzt in <paramref name="edits"/> und liefert die Zahl der Treffer. Zum bloßen Zählen eine Kopie der Bearbeitungen übergeben.</summary>
    public static int Apply(JsonObject edits, SessionView view, Regex rx, string replacement, Scope scope)
    {
        int hits = 0;
        string lang = view.Language, literal = replacement.Replace("$", "$$");
        string Plain(string? s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            int n = rx.Matches(s).Count; hits += n;
            return n > 0 ? rx.Replace(s, literal) : s;
        }
        string Rich(string? markup)
        {
            if (string.IsNullOrEmpty(markup)) return markup ?? "";
            int before = hits;
            var doc = RichDoc.Parse(markup).Map(x => x.Kind is RichKind.Break or RichKind.Ref or RichKind.Placeholder ? x : x with { Text = Plain(x.Text) });
            return hits > before ? doc.ToMarkup() : markup;
        }
        void Field(JsonObject? o, string key, bool rich)
        {
            if (o == null || o.Str(key) is not { Length: > 0 } t) return;
            string v = rich ? Rich(t) : Plain(t);
            if (v != t) o[key] = v;
        }

        if (scope.HasFlag(Scope.Steps))
        {
            foreach (var s in view.Effective(guide: false, importance: "all", includeManual: true))
            {
                string title = s.AuthorTitle ?? s.Title;
                bool rich = s.BodyRich != null;
                string body = rich ? s.BodyRich!.Doc.ToMarkup() : s.AuthorBody ?? s.Guide;
                string t1 = Plain(title), b1 = rich ? Rich(body) : Plain(body);
                if (t1 != title || b1 != body) StepSplit.SetText(edits, s.Anchor, lang, t1, b1, rich, by: "user");
            }
            // eigene Texte zusammengefasster Schritte
            foreach (var t in (edits.Arr("merges") ?? new JsonArray()).OfType<JsonObject>().Select(m => m.Obj("text")?.Obj(lang)).OfType<JsonObject>())
            {
                Field(t, "title", false);
                Field(t, "body", t.Int("fmt") == 1);
            }
        }
        if (scope.HasFlag(Scope.Notes))
            foreach (var c in (edits.Arr("comments") ?? new JsonArray()).OfType<JsonObject>())
            {
                // gezeigt wird der Text der Sprache, sonst der Grundtext – ersetzt wird, was zu sehen ist
                var t = lang != "de" && c.Obj("i18n")?.Obj(lang) is { } loc && loc.Str("text") is { Length: > 0 } ? loc : c;
                Field(t, "text", t.Int("fmt") == 1);
            }
        if (scope.HasFlag(Scope.Chapters))
            foreach (var ch in (edits.Arr("steps") ?? new JsonArray()).OfType<JsonObject>().Select(x => x.Obj("chapter")).OfType<JsonObject>())
                foreach (var k in new[] { "title", "text" }) Field(lang == "de" ? ch : ch.Obj(lang), k, false);
        if (scope.HasFlag(Scope.Document) && edits.Obj("guide") is { } g)
        {
            var target = lang == "de" ? g : g.Obj("i18n")?.Obj(lang);
            Field(target, "title", false);
            foreach (var k in new[] { "intro", "outro" }) Field(target, k, target?.Obj("fmt")?.Int(k) == 1);
            var doc = lang == "de" ? g.Obj("doc") : target;
            foreach (var k in new[] { "subtitle", "audience", "prerequisites", "footer" }) Field(doc, k, false);
        }
        return hits;
    }
}
