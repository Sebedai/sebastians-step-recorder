using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.Settings;
using StepRecorder.Steps;

namespace StepRecorder.ReadLayer;

/// <summary>
/// Schrittnummern und -namen, wie der Leser sie sieht: Der Editor nennt einen Schritt so, wie er in der fertigen Anleitung heißt, und
/// sagt sonst, warum er dort fehlt. <see cref="ViewStep.Number"/> zählt dagegen alle aufgezeichneten Schritte und bleibt die Nummer in
/// KI-Paket, MCP und Kommandozeile.
/// </summary>
public sealed partial class SessionView
{
    sealed record NumberSet((int from, int to)? Range, Dictionary<long, string> Printed, Dictionary<long, string> Shown, int Count);
    NumberSet? _numbers;

    NumberSet Numbers()
    {
        if (_numbers is { } n && n.Range == Range) return n;
        var printed = GuideExport.StepNumbers(this);
        // Anleitung ohne Nummern: im Programm wird trotzdem gezählt, sonst ließe sich kein Schritt benennen
        var shown = printed.Values.Any(x => x.Length > 0) ? printed : GuideExport.StepNumbers(this, numbering: "flat");
        return _numbers = new NumberSet(Range, printed, shown, shown.Values.Count(x => x.Length > 0));
    }

    /// <summary>Zahl der Schritte in der Anleitung, wie der Leser sie zählt (ohne Textabschnitte, Ausgeblendetes und Nebensächliches).</summary>
    public int GuideStepCount => Numbers().Count;

    /// <summary>Gedruckte Nummer („3“, „2.1“); leer bei Textabschnitten und ohne Nummerierung, null = steht nicht in der Anleitung.</summary>
    public string? PrintedNumber(ViewStep s) => s.State == "active" ? Numbers().Printed.GetValueOrDefault(s.Anchor) : null;

    /// <summary>Nummer, unter der das Programm den Schritt nennt: wie gedruckt, in Anleitungen ohne Nummern fortlaufend.</summary>
    public string? GuideNumber(ViewStep s) => s.State == "active" ? Numbers().Shown.GetValueOrDefault(s.Anchor) : null;

    /// <summary>Nummer des letzten Schritts der Anleitung, der vor diesem aufgenommen wurde – für „nach Schritt 3“. null = davor steht keiner.</summary>
    public string? NumberBefore(ViewStep s)
        => All.Where(x => x.TFrom < s.TFrom).OrderByDescending(x => x.TFrom).Select(GuideNumber).FirstOrDefault(n => n is { Length: > 0 });

    /// <summary>„Schritt 3“ wie in der Anleitung – oder, was der Schritt ist, wenn er dort nicht steht.</summary>
    public string StepName(ViewStep s)
    {
        if (s.State == "replaced") return Loc.L("Ersetzter Schritt", "Replaced step");
        if (s.State != "active") return Loc.L("Nicht verwendeter Schritt", "Unused step");
        if (GuideNumber(s) is { } n) return n.Length > 0 ? Loc.F("Schritt {0}", "Step {0}", n) : Loc.L("Textabschnitt", "Text section");
        if (!s.Manual && MergeOf(s.Anchor) is { lead: false } m && ByNumber(m.leadNumber) is { } lead && GuideNumber(lead) is { Length: > 0 } ln)
            return Loc.F("Teil von Schritt {0}", "Part of step {0}", ln);
        if (s.Kind == "gap") return BreakName(s);
        return s.Importance switch
        {
            "secondary" => Loc.L("Nebenschritt", "Secondary step"),
            "trace" => Loc.L("Spur", "Trace"),
            _ => Loc.L("Ausgeblendeter Schritt", "Hidden step")
        };
    }

    // ---------------- Unterbrechungen der Aufnahme ----------------

    static string Cause(ViewStep gap) => gap.Json.Obj("input")?.Str("cause") ?? "";

    /// <summary>
    /// Steht diese Lücke in der Anleitung (09 §4.1)? Pausen, Privatmodus und Ähnliches gehen den Leser nichts an. Gezeigt wird nur, was
    /// der Autor entfernt hat, was Windows nicht aufzeichnen ließ, und eine Lücke, zu der der Autor selbst etwas geschrieben hat.
    /// </summary>
    public static bool GapInGuide(ViewStep gap)
        => Cause(gap) is "removedByAuthor" or "secureDesktop" or "elevatedWindow" || gap.AuthorTitle != null || gap.AuthorBody != null || gap.Comments.Count > 0;

    /// <summary>Unterbrechung der Aufnahme, die der Leser der Anleitung nicht zu sehen bekommt.</summary>
    public static bool IsBreak(ViewStep s) => s.Kind == "gap" && !GapInGuide(s);

    /// <summary>Gewollte Unterbrechung (Pause, Privatmodus, gesperrter Rechner …) – sonst fehlt etwas, das aufgezeichnet werden sollte.</summary>
    public static bool IsIntendedBreak(ViewStep s) => IsBreak(s) && Cause(s) is "paused" or "privacyMode" or "excludedApp" or "outOfScope" or "sessionLocked" or "sessionDisconnected" or "suspend";

    /// <summary>„Pause“, „Privatmodus“ … bei gewollten Unterbrechungen, sonst „Lücke: Absturz“.</summary>
    static string BreakName(ViewStep s)
    {
        if (!IsIntendedBreak(s)) return s.Title;
        // getrennt und im Ruhezustand heißt für den Betrachter dasselbe wie gesperrt
        string c = TextTemplates.ShortCause(Cause(s) is "sessionDisconnected" or "suspend" ? "sessionLocked" : Cause(s), Loc.Lang);
        return c.Length > 0 ? char.ToUpper(c[0]) + c[1..] : s.Title;
    }

    /// <summary>Lücken zwischen dem ersten und dem letzten Schritt der Anleitung, die etwas Aufzuzeichnendes verschluckt haben können (05, <c>gapInFlow</c>).</summary>
    public List<ViewStep> GapsInFlow(IReadOnlyList<ViewStep> guide)
    {
        var timed = guide.Where(s => !s.Manual).ToList();
        if (timed.Count == 0) return new();
        long from = timed.Min(s => s.TFrom), to = timed.Max(s => s.TTo);
        return Effective(guide: true, importance: "all").Where(s => s.Kind == "gap" && s.TFrom > from && s.TTo < to && (s.Importance == "primary" || Cause(s) == "removedByAuthor")).ToList();
    }
}
