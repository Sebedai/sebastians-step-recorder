using System.Text.Json.Nodes;
using StepRecorder.Data;
using StepRecorder.Text;

namespace StepRecorder.ReadLayer;

/// <summary>Neuer, vom Autor eingefügter Schritt.</summary>
/// <param name="Image">Kennung des Bilds (<see cref="SessionView.AddAsset"/>) oder null.</param>
/// <param name="Type">„text“ = Textabschnitt ohne Nummer und Bild.</param>
public sealed record NewStep(string Title, string Body = "", string? Image = null, string? Type = null);

/// <summary>
/// Schritt teilen und Ergebnisschritt (13, Paket 34) – als Darstellung der Anleitung, ohne die Aufnahme zu verändern: Der Text des
/// Schritts wird auf ihn und einen neuen, eingefügten Schritt verteilt; der neue Schritt zeigt das Nachher-Bild. KI-Paket, MCP und
/// AutoHotkey behalten den ganzen aufgezeichneten Schritt.
/// </summary>
public static class StepSplit
{
    /// <summary>Alle Schritte in der Folge der Anleitung, samt ausgeblendeter und nebensächlicher – der Bezug für <see cref="InsertAfter"/>.</summary>
    public static List<ViewStep> Shown(SessionView view) => view.Effective(importance: "all", includeManual: true, ordered: true);

    /// <summary>
    /// Neue Schritte direkt hinter <paramref name="prev"/> einfügen (null = ganz vorn), untereinander in der angegebenen Folge; liefert ihre
    /// Anker. Die Reihenfolge der Anleitung wird nur festgeschrieben, wenn es schon eine eigene gibt oder die Stelle sich nicht aus dem
    /// Bezugsschritt ergibt – zwischen zwei eigenen Schritten, die am selben aufgezeichneten Schritt hängen.
    /// </summary>
    /// <param name="shown">Folge vor dem Einfügen (<see cref="Shown"/>).</param>
    public static List<long> InsertAfter(JsonObject edits, IReadOnlyList<ViewStep> shown, ViewStep? prev, params NewStep[] steps)
    {
        if (edits["inserted"] is not JsonArray arr) edits["inserted"] = arr = new JsonArray();
        long last = arr.OfType<JsonObject>().Select(x => -x.Long("anchor") - 1000).DefaultIfEmpty(0).Max();
        var added = new List<long>();
        foreach (var s in steps)
        {
            var o = new JsonObject { ["anchor"] = -(1000 + ++last), ["after"] = prev == null ? 0 : prev.Manual ? prev.After : prev.Anchor, ["title"] = s.Title, ["body"] = s.Body, ["createdUtc"] = Json.UtcNow() };
            if (s.Image != null) o["image"] = s.Image;
            if (s.Type != null) o["type"] = s.Type;
            arr.Add(o);
            added.Add(-(1000 + last));
        }
        int at = 0;
        if (prev != null) { at = shown.ToList().FindIndex(x => x.Anchor == prev.Anchor) + 1; if (at == 0) at = shown.Count; }
        bool ordered = edits["order"] is JsonArray { Count: > 0 };
        if (ordered || at < shown.Count && shown[at].Manual)
        {
            var all = shown.Select(x => x.Anchor).ToList();
            all.InsertRange(at, added);
            edits["order"] = new JsonArray(all.Select(x => (JsonNode)x).ToArray());
        }
        return added;
    }

    /// <summary>Eigenen Text eines Schritts in der Sprache setzen (Titel und Text; <paramref name="rich"/>: der Text trägt Auszeichnung).</summary>
    public static void SetText(JsonObject edits, long anchor, string lang, string title, string body, bool rich = false, string? by = null)
    {
        var arr = edits["steps"] as JsonArray ?? new JsonArray(); edits["steps"] = arr;
        var se = arr.OfType<JsonObject>().FirstOrDefault(x => x.Long("anchor") == anchor);
        if (se == null) { se = new JsonObject { ["anchor"] = anchor }; arr.Add(se); }
        var text = se["text"] as JsonObject ?? new JsonObject(); se["text"] = text;
        var o = new JsonObject { ["title"] = title, ["body"] = body };
        if (by != null) { o["by"] = by; o["atUtc"] = Json.UtcNow(); }
        if (rich) o["fmt"] = 1;
        text[lang] = o;
    }

    /// <summary>
    /// Teilen: Schritt behält Titel 1 und Text 1, ein neuer Schritt danach bekommt Titel 2, Text 2 und das Nachher-Bild
    /// (sonst das Vorher-Bild). Liefert den Anker des neuen Schritts.
    /// </summary>
    public static long Split(JsonObject edits, IReadOnlyList<ViewStep> shown, ViewStep step, string lang, string title1, string body1, string title2, string body2, bool rich1 = false, bool rich2 = false)
    {
        SetText(edits, step.Anchor, lang, title1, body1, rich1);
        long anchor = InsertAfter(edits, shown, step, new NewStep(title2, rich2 ? RichDoc.Parse(body2).Projection() : body2, step.PostFrame ?? step.PreFrame))[0];
        if (rich2) SetText(edits, anchor, lang, title2, body2, rich: true);
        return anchor;
    }

    /// <summary>Ergebnis als eigener Schritt: Nachher-Bild des Schritts mit Überschrift „Ergebnis“.</summary>
    public static long Result(JsonObject edits, IReadOnlyList<ViewStep> shown, ViewStep step, string title, string body)
        => InsertAfter(edits, shown, step, new NewStep(title, body, step.PostFrame ?? step.PreFrame))[0];

    /// <summary>Vorschlag für die Teilung eines Texts an einer Stelle (an Satz- oder Wortgrenze).</summary>
    public static (string first, string second) SplitText(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        return (text[..caret].TrimEnd(), text[caret..].TrimStart());
    }

    /// <summary>
    /// Vorschlag für die Teilung eines formatierten Texts (Auszeichnung beider Hälften): zwischen zwei Absätzen oder Listenpunkten,
    /// bei einem einzigen Absatz an der Satzgrenze, die der Mitte am nächsten liegt. Ohne passende Stelle bleibt alles in der ersten Hälfte.
    /// </summary>
    public static (string first, string second) SplitRich(RichDoc doc)
    {
        static string M(IEnumerable<RichBlock> b) => new RichDoc(b.ToList()).ToMarkup();
        if (doc.Blocks.Count > 1) { int h = (doc.Blocks.Count + 1) / 2; return (M(doc.Blocks.Take(h)), M(doc.Blocks.Skip(h))); }
        if (doc.Blocks.Count == 0) return ("", "");
        var one = doc.Blocks[0];
        if (one.Items is { Count: > 1 } items)
        {
            int h = (items.Count + 1) / 2;
            return (M(new[] { one with { Items = items.Take(h).ToList() } }), M(new[] { one with { Items = items.Skip(h).ToList(), Start = one.Start + h } }));
        }
        if (one.Inlines is not { } inl) return (M(doc.Blocks), "");
        int total = RichDoc.InlineText(inl).Length, pos = 0, best = -1, bestAt = 0, bestDist = int.MaxValue;
        for (int i = 0; i < inl.Count; i++)
        {
            string t = inl[i].Text;
            if (inl[i].Kind is RichKind.Text or RichKind.Break)
                for (int k = 0; k < t.Length; k++)
                    if ((t[k] == '\n' || (t[k] is '.' or '!' or '?' && k + 1 < t.Length && t[k + 1] == ' ')) && Math.Abs(pos + k + 1 - total / 2) is int d && d < bestDist) { bestDist = d; best = i; bestAt = k + 1; }
            pos += t.Length;
        }
        if (best < 0) return (M(doc.Blocks), "");
        var a = inl.Take(best).Append(inl[best] with { Text = inl[best].Text[..bestAt].TrimEnd() }).ToList();
        var b = new List<RichInline> { inl[best] with { Kind = RichKind.Text, Text = inl[best].Text[bestAt..].TrimStart() } }.Concat(inl.Skip(best + 1)).Where(x => x.Text.Length > 0).ToList();
        if (a[^1].Text.Length == 0) a.RemoveAt(a.Count - 1);
        return (M(new[] { one with { Inlines = a } }), M(new[] { one with { Inlines = b } }));
    }
}
