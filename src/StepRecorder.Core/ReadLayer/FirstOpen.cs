using System.Text.Json.Nodes;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.Settings;

namespace StepRecorder.ReadLayer;

/// <summary>
/// Was beim ersten Öffnen einer Aufnahme einmal geschieht: Standardvorlage und Anrede aus den Einstellungen übernehmen, Überflüssiges
/// ausblenden. Editor und Direktexport aus der Bibliothek gehen denselben Weg – sonst sähe dieselbe Anleitung je nach Weg anders aus.
/// </summary>
public static class FirstOpen
{
    /// <summary>Vorlage und Anrede eintragen, wo die Aufnahme noch nichts Eigenes festlegt. true = es hat sich etwas geändert.</summary>
    /// <param name="foreign">Zum Lesen geöffnetes Archiv: nur die Anrede – die eigene Vorlage gehört nicht auf fremde Anleitungen.</param>
    public static bool Defaults(JsonObject edits, AppSettings s, bool foreign = false)
    {
        var guide = edits.Obj("guide");
        string? address = s.Address == "informal" ? "informal" : null;
        JsonObject? doc = null;
        if (!foreign && guide?.Obj("doc") == null && s.DefaultTemplate.Length > 0 && s.DocTemplates.TryGetValue(s.DefaultTemplate, out var t))
        {
            doc = new DocSettings().ToJson();
            foreach (var k in DocSettings.TemplateKeys) if (t[k] != null) doc[k] = t[k]!.DeepClone();
            address ??= t.Str("address");
        }
        if (guide?["address"] != null) address = null;   // in der Aufnahme schon festgelegt
        if (doc == null && address == null) return false;
        if (guide == null) edits["guide"] = guide = new JsonObject();
        if (doc != null) guide["doc"] = doc;
        if (address != null) guide["address"] = address;
        return true;
    }

    /// <summary>Einmaliges Aufräumen: ausblendbare Schritte; null, wenn es schon geschehen oder abgeschaltet ist.</summary>
    public static List<CleanupSuggestion>? Cleanup(SessionView view, AppSettings s)
        => view.Session.ReadOnly || view.Edits["cleanup"] != null || !s.AutoCleanup ? null : StepCleanup.Suggest(view);

    /// <summary>Aufräumen anwenden und vermerken, dass es geschehen ist.</summary>
    public static void ApplyCleanup(JsonObject edits, List<CleanupSuggestion> found)
    {
        if (found.Count > 0) StepCleanup.Apply(edits, found);
        edits["cleanup"] = new JsonObject { ["auto"] = true, ["count"] = found.Count, ["utc"] = Json.UtcNow() };
    }

    /// <summary>Alles ohne Editor: für einen Export aus der Bibliothek. Speichert die Aufnahme; liefert die Zahl der ausgeblendeten Schritte.</summary>
    public static int Prepare(SessionView view, AppSettings s)
    {
        bool changed = Defaults(view.Edits, s, view.Session.ReadOnly);
        if (view.Session.ReadOnly) { if (changed) view.Rebuild(); return 0; }
        var found = Cleanup(view, s);
        if (found != null) ApplyCleanup(view.Edits, found);
        if ((changed || found != null) && !view.SaveEdits("library")) view.ReloadEdits();   // gerade anderswo geändert: deren Stand gilt
        return found?.Count ?? 0;
    }

    /// <summary>Leseansicht für eine Ausgabe – mit denselben Vorgaben, die der Editor zeigt (bei Archiven nur im Speicher).</summary>
    public static SessionView View(string path, AppSettings s, bool headless = false, string? lang = null)
    {
        var v = SessionView.Open(path, headless, lang);
        if (Defaults(v.Edits, s, v.Session.ReadOnly)) v.Rebuild();
        return v;
    }
}
