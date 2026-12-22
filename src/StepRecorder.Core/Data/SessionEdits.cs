using System.Text.Json.Nodes;

namespace StepRecorder.Data;

/// <summary>Kleine Overlay-Änderungen ohne Leseansicht (Bibliothek): nur mit Revisionsprüfung, Zwischenspeicher wird verworfen.</summary>
public static class SessionEdits
{
    /// <summary>Nächste freie Kennung einer Liste („uc3“). Die Liste muss schon an <paramref name="edits"/> hängen, wenn mehrere Einträge nacheinander entstehen.</summary>
    public static string NextId(JsonObject edits, string list, string prefix)
        => prefix + ((edits.Arr(list) ?? new JsonArray()).Select(x => x.Str("id") is { } id && id.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(id.AsSpan(prefix.Length), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1);

    /// <summary>Hängt Einträge an eine Liste der Bearbeitungen und vergibt dabei fortlaufende, eindeutige Kennungen.</summary>
    public static void Append(JsonObject edits, string list, string prefix, IEnumerable<JsonObject> items)
    {
        var arr = edits[list] as JsonArray;
        if (arr == null) edits[list] = arr = new JsonArray();
        foreach (var o in items) { o["id"] = NextId(edits, list, prefix); arr.Add(o); }
    }

    static readonly string[] GoalFields = { "description", "expected", "reference" };

    /// <summary>
    /// Ziel-Angabe des Autors ändern (04 §13.12). Überlagert wird nur, was von der Aufnahme (<paramref name="recorded"/> = <c>manifest.goal</c>)
    /// abweicht; ein leerer Text nimmt eine Angabe der Aufnahme aus allen Ausgaben. Geänderter Text gilt wieder als nicht durchgesehen.
    /// </summary>
    public static void SetGoal(JsonObject edits, JsonObject? recorded, string field, string value)
    {
        if (!GoalFields.Contains(field)) throw new ArgumentException(nameof(field));
        value = value.Trim();
        var g = edits["goal"] as JsonObject ?? new JsonObject();
        if (value == (recorded.Str(field) ?? "")) g.Remove(field); else g[field] = value;
        if (GoalFields.Any(g.ContainsKey)) { g["atUtc"] = Json.UtcNow(); g["by"] = "user"; edits["goal"] = g; }
        else edits.Remove("goal");
        if (edits.Obj("review")?.Arr("inputs") is { } reviewed)
            foreach (var old in reviewed.OfType<JsonObject>().Where(x => x.Str("key") == "goal:" + field).ToList()) reviewed.Remove(old);
    }

    /// <summary>Setzt den Titel der Anleitung (<c>edits.guide.title</c>); der Ordnername bleibt. false = gleichzeitig geändert oder schreibgeschützt.</summary>
    public static bool SetTitle(string folder, string title)
    {
        title = title.Trim();
        if (title.Length == 0 || title.Length > 300) throw new ArgumentException(nameof(title));
        using var s = Session.Open(folder, recover: false);
        if (s.ReadOnly || s.State == "recording") return false;
        var e = s.LoadEdits() ?? new JsonObject { ["revision"] = 0 };
        long rev = e.Long("revision");
        var g = e.Obj("guide") ?? new JsonObject();
        g["title"] = title;
        e["guide"] = g;
        ClearCache(folder);
        bool ok = s.SaveEdits(e, rev, "library");
        if (ok) ClearCache(folder);
        return ok;
    }

    static void ClearCache(string folder)
    {
        try { var c = Path.Combine(folder, "cache"); if (Directory.Exists(c)) Directory.Delete(c, true); } catch { }
    }
}
