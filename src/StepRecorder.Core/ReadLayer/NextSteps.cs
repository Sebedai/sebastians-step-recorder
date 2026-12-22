using System.Text.Json.Nodes;
using StepRecorder.Data;

namespace StepRecorder.ReadLayer;

/// <summary>Ein Vorschlag, was mit der Aufnahme als Nächstes sinnvoll ist (<see cref="Count"/> = betroffene Schritte oder Kapitel).</summary>
public sealed record NextStep(string Id, int Count = 0);

/// <summary>
/// Zeigt Funktionen dort, wo sie gerade nützen: Statt alle Werkzeuge dauerhaft auszubreiten, nennt der Editor höchstens einen
/// Vorschlag, der zum Zustand der Aufnahme passt. Die Reihenfolge ist die Dringlichkeit; Weggeklicktes kommt nicht wieder.
/// </summary>
public static class NextSteps
{
    public const string Review = "review", Update = "update", Share = "share", Cleanup = "cleanup", Chapters = "chapters";
    /// <summary>Ab so vielen Schritten lohnen sich Kapitel.</summary>
    public const int ChapterMinSteps = 12;

    /// <param name="dismissed">Kennungen der Vorschläge, die der Benutzer bei dieser Aufnahme weggeklickt hat.</param>
    /// <param name="exported">Wurde aus dieser Aufnahme schon etwas erstellt?</param>
    /// <param name="outdated">Fehlen in der zuletzt erstellten Datei spätere Änderungen?</param>
    public static IEnumerable<NextStep> For(SessionView view, IReadOnlyCollection<string>? dismissed = null, bool exported = false, bool outdated = false)
    {
        if (view.Session.ReadOnly) yield break;
        bool Open(string id) => dismissed?.Contains(id) != true;

        // Ungeprüfte Eingaben halten jede Weitergabe auf – deshalb zuerst
        if (Open(Review) && view.UnreviewedCount > 0) yield return new NextStep(Review, view.UnreviewedCount);

        if (Open(Update) && outdated) yield return new NextStep(Update);

        int steps = view.GuideStepCount;
        // Frisch aufgenommen: Vielen reicht das Ergebnis so, wie es ist
        if (Open(Share) && !exported && steps > 0 && !Edited(view)) yield return new NextStep(Share, steps);

        if (Open(Cleanup) && view.Edits["cleanup"] == null && StepCleanup.Suggest(view).Count is int c and > 0) yield return new NextStep(Cleanup, c);

        if (Open(Chapters) && steps >= ChapterMinSteps && !view.All.Any(s => s.ChapterTitle != null) && ChapterSuggest.Suggest(view).Count is int k and > 1)
            yield return new NextStep(Chapters, k);
    }

    /// <summary>Hat jemand schon Hand angelegt? Automatisches Aufräumen und die Durchsicht der Eingaben zählen nicht.</summary>
    public static bool Edited(SessionView view)
    {
        var e = view.Edits;
        foreach (var list in new[] { "annotations", "comments", "inserted", "order", "redactions", "merges", "substitutions" })
            if (e.Arr(list)?.Count > 0) return true;
        return (e.Arr("steps") ?? new JsonArray()).OfType<JsonObject>().Any(s => s.Any(kv => kv.Key is not ("anchor" or "hidden" or "cleanup")));
    }

    /// <summary>
    /// Neue Reihenfolge, wenn <paramref name="moving"/> vor oder nach <paramref name="target"/> rücken. Die verschobenen Schritte behalten
    /// ihre Reihenfolge untereinander; null = es ändert sich nichts.
    /// </summary>
    public static List<long>? Reordered(IReadOnlyList<long> order, IReadOnlyCollection<long> moving, long target, bool after)
    {
        var block = order.Where(moving.Contains).ToList();
        if (block.Count == 0 || !order.Contains(target) || moving.Contains(target)) return null;
        var rest = order.Where(a => !moving.Contains(a)).ToList();
        rest.InsertRange(rest.IndexOf(target) + (after ? 1 : 0), block);
        return rest.SequenceEqual(order) ? null : rest;
    }
}
