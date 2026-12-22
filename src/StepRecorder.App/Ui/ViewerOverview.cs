using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using StepRecorder.Capture;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// „Über diese Aufnahme“: in Worten, was aufgenommen wurde, was davon in der Anleitung steht, was geschützt ist und wo die Aufnahme
/// unterbrochen war. Der Vollständigkeitsbericht (Buchführung, Belege, Bilder) steht zugeklappt darunter.
/// </summary>
sealed partial class ViewerWindow
{
    const int MaxGapLines = 8;

    /// <summary>Für Entwickler-Schnappschüsse.</summary>
    internal void DevShowOverview() => ShowOverview();

    void ShowOverview()
    {
        var w = new DialogWindow { Title = Loc.L("Über diese Aufnahme", "About this recording"), Width = 600, SizeToContent = SizeToContent.Height, MaxHeight = 760, Owner = this, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
        Theme.Prepare(w, Theme.Surface);
        var body = new StackPanel { Margin = new Thickness(24, 4, 24, 20) };
        body.Children.Add(U.Heading(_view.Title));
        Button Go(string text, Action run)
        {
            var b = new Button { Style = Theme.Style("Link"), Content = text, FontSize = Theme.FsHint, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => { w.Close(); run(); };
            return b.Named(text);
        }
        var size = ReadOnlyText("…", size: Theme.FsHint);

        _infoHost = body;
        try
        {
            AboutRows(Go);
            InfoRow(Loc.L("Speicher", "Storage"), size);
            var tech = new StackPanel();
            var fold = Anim.Calm(new Expander { Header = Loc.L("Technische Einzelheiten", "Technical details"), Content = tech, Margin = new Thickness(0, 20, 0, 0) });
            _infoHost = tech;
            CompletenessRows();
            body.Children.Add(fold);
        }
        finally { _infoHost = _details; }

        // Große Aufnahmen haben Tausende Bilddateien: im Hintergrund zusammenzählen
        string path = _view.Session.Path;
        Task.Run(() => File.Exists(path) ? new FileInfo(path).Length : new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length))
            .ContinueWith(t => size.Text = t.IsCompletedSuccessfully ? Loc.Bytes(t.Result) : "–", TaskScheduler.FromCurrentSynchronizationContext());

        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        w.Content = U.Stack(scroll, U.Footer(
            U.Btn(Theme.IOpen, File.Exists(path) ? Loc.L("Datei zeigen", "Show file") : Loc.L("Ordner öffnen", "Open folder"), () => Shell.Reveal(path)),
            U.Btn(Loc.L("Schließen", "Close"), () => w.Close())));
        w.ShowDialog();
    }

    /// <summary>Das Wichtigste in Worten; <paramref name="go"/> baut einen Verweis, der das Fenster schließt und dorthin führt.</summary>
    void AboutRows(Func<string, Action, Button> go)
    {
        TextBox Value(string text) => ReadOnlyText(text, size: Theme.FsHint);
        var m = _view.Session.Manifest;
        var when = new List<string> { Loc.DateAndTime(_view.Session.StartUtc.ToLocalTime()), Loc.Span(_view.Session.DurationUs) };
        if (RecordingModes.Name(m.Obj("profile").Str("id")) is { } mode) when.Add(mode);
        InfoRow(Loc.L("Aufgenommen", "Recorded"), Value(string.Join("  ·  ", when)));

        var others = LeftOut();
        InfoRow(Loc.L("Anleitung", "Guide"), Value(StepsText(_view.GuideStepCount) + (others.Count > 0 ? "\n" + Loc.F("nicht darin: {0}", "not included: {0}", string.Join(", ", others)) : "")));
        if (ChapterSuggest.Programs(_view) is { Count: > 0 } programs) InfoRow(Loc.L("Programme", "Programs"), Value(string.Join(", ", programs)));

        // Ziel-Angaben ändert man auf der Titelseite – dort, wo sie in der Anleitung stehen
        if (_view.Goal() is { } goal)
        {
            var lines = new[] { goal.Str("description"), goal.Str("expected") is { } e ? Loc.F("Erwartet: {0}", "Expected: {0}", e) : null, goal.Str("reference") is { } r ? Loc.F("Bezug: {0}", "Reference: {0}", r) : null };
            var col = U.Col(Value(string.Join("\n", lines.Where(x => x != null))));
            if (!_view.Session.ReadOnly) col.Children.Add(go(Loc.L("Ändern", "Change"), EditGoal));
            InfoRow(Loc.L("Ziel", "Goal"), col);
        }

        int open = _view.UnreviewedCount, masked = _view.All.Count(s => s.Json.Obj("input").Bool("masked")), redactions = _view.Edits.Arr("redactions")?.Count ?? 0, general = _view.Edits.Arr("substitutions")?.Count ?? 0;
        var guarded = new List<string>();
        if (masked > 0) guarded.Add(Loc.N(masked, "1 geschützte Eingabe nicht aufgezeichnet", "{0} geschützte Eingaben nicht aufgezeichnet", "1 protected input not recorded", "{0} protected inputs not recorded"));
        if (redactions > 0) guarded.Add(Loc.N(redactions, "1 Schwärzung", "{0} Schwärzungen", "1 redaction", "{0} redactions"));
        if (general > 0) guarded.Add(Loc.N(general, "1 Wert verallgemeinert", "{0} Werte verallgemeinert", "1 value generalised", "{0} values generalised"));
        if (guarded.Count == 0) guarded.Add(open > 0 ? Loc.L("noch nichts geschwärzt", "nothing redacted yet") : Loc.L("nichts Auffälliges offen, nichts geschwärzt", "nothing suspicious left, nothing redacted"));
        var guard = U.Col(Value(string.Join("  ·  ", guarded)));
        if (open > 0 && !_view.Session.ReadOnly) guard.Children.Add(go(Loc.N(open, "1 Eingabe durchsehen", "{0} Eingaben durchsehen", "Review 1 input", "Review {0} inputs"), ShowReview));
        InfoRow(Loc.L("Datenschutz", "Privacy"), guard);

        // Jede Lücke mit Grund und Dauer; ein Klick springt zur Stelle
        var gaps = _view.All.Where(s => s.Kind == "gap").ToList();
        if (gaps.Count == 0) return;
        var list = new StackPanel();
        foreach (var s in gaps.Take(MaxGapLines))
        {
            string place = _view.NumberBefore(s) is { } n ? Loc.F("nach Schritt {0}", "after step {0}", n) : Loc.L("vor dem ersten Schritt", "before the first step");
            list.Children.Add(go(BreakText(s) + "  ·  " + place, () => JumpTo(s.Anchor, null)));
        }
        if (gaps.Count > MaxGapLines) list.Children.Add(U.Text(Loc.F("und {0} weitere", "and {0} more", gaps.Count - MaxGapLines), Theme.FsHint, fg: Theme.Muted));
        InfoRow(Loc.L("Unterbrochen", "Interrupted"), list);
    }

    /// <summary>Vollständigkeitsbericht: Buchführung und Belegqualität getrennt (05 §13), dazu Bilder, Wartezeiten und Herkunft.</summary>
    void CompletenessRows()
    {
        TextBox Value(string text) => ReadOnlyText(text, Theme.Fg2, Theme.FsHint);
        var c = _view.Steps.Obj("completeness");
        var bk = c.Obj("bookkeeping"); var ev = c.Obj("evidence"); var fr = c.Obj("frames");
        long orphans = bk.Long("orphans");
        InfoRow(Loc.L("Eingaben", "Inputs"), Value(orphans == 0
            ? Loc.F("{0}, alle einem Schritt zugeordnet", "{0}, all assigned to a step", bk.Long("inputEvents"))
            : Loc.F("{0}, davon {1} ohne Schritt", "{0}, of which {1} without a step", bk.Long("inputEvents"), orphans)));
        InfoRow(Loc.L("Belege", "Evidence"), Value(Loc.F("{0} Aktionen: bei {1} ist die Wirkung beobachtet, bei {2} nur die Eingabe, {3} unbekannt", "{0} actions: effect observed for {1}, input only for {2}, {3} unknown",
            ev.Long("actionSteps"), ev.Long("confirmed"), ev.Long("inputOnly"), ev.Long("unknown"))));
        InfoRow(Loc.L("Bilder", "Images"), Value(Loc.F("{0} gespeichert, {1} unverändert · vor der Eingabe aufgenommen: {2} von {3}", "{0} stored, {1} unchanged · taken before the input: {2} of {3}",
            fr.Long("stored"), fr.Long("same"), fr.Long("preGuaranteed"), fr.Long("preGuaranteed") + fr.Long("preNotGuaranteed"))));
        if (c.Obj("gaps").Long("count") is > 0 and var gaps) InfoRow(Loc.L("Lücken", "Gaps"), Value(gaps + "  ·  " + Fmt.Dur(c.Obj("gaps").Long("totalUs"), Loc.Lang)));
        var (waitMs, thinkMs, slow) = Timing.Totals(_view.All.Where(s => !s.Redacted && s.Importance != "trace").Select(s => s.Json));
        if (waitMs + thinkMs > 0)
        {
            bool de = Loc.Lang == "de";
            InfoRow(Loc.L("Wartezeiten", "Waiting"), Value(Loc.F("Programme {0} · Nachdenken {1}", "programs {0} · thinking {1}", Timing.Ms(waitMs, de), Timing.Ms(thinkMs, de))
                + (slow > 0 ? " · " + Loc.N(slow, "1 langsamer Schritt", "{0} langsame Schritte", "1 slow step", "{0} slow steps") + Loc.F(" (ab {0})", " (from {0})", Timing.Ms(Timing.SlowMs, de)) : "")));
        }
        var m = _view.Session.Manifest;
        var origin = new List<string>
        {
            _view.Session.State switch
            {
                "complete" => Loc.L("regulär beendet", "ended normally"), "recovered" => Loc.L("nach einem Abbruch wiederhergestellt", "recovered after an interruption"),
                "recording" => Loc.L("läuft noch", "still running"), var other => other
            }
        };
        if (m.Obj("recorder").Str("version") is { Length: > 0 } version) origin.Add(Loc.F("Version {0}", "version {0}", version));
        if (m.Obj("settings").Obj("privacy").Str("level") is { } level) origin.Add(level == "strict" ? Loc.L("Schutzstufe „Streng“", "protection level “strict”") : Loc.L("Schutzstufe „Schutznetz“", "protection level “safety net”"));
        InfoRow(Loc.L("Aufnahme", "Recording"), Value(string.Join("  ·  ", origin)));
        InfoRow(Loc.L("Ort", "Location"), Value(_view.Session.Path));
    }

    static string StepsText(int n) => Loc.N(n, "1 Schritt", "{0} Schritte", "1 step", "{0} steps");

    /// <summary>Was aufgezeichnet ist, aber nicht in der Anleitung steht: „2 Nebenschritte“, „1 Unterbrechung“ …</summary>
    List<string> LeftOut()
    {
        var others = new List<string>();
        void Other(int n, string oneDe, string manyDe, string oneEn, string manyEn) { if (n > 0) others.Add(Loc.N(n, oneDe, manyDe, oneEn, manyEn)); }
        Other(_view.All.Count(x => x.Importance == "secondary" && !x.Hidden && !SessionView.IsBreak(x)), "1 Nebenschritt", "{0} Nebenschritte", "1 secondary step", "{0} secondary steps");
        Other(_view.All.Concat(_view.Manual).Count(x => x.Hidden && !SessionView.IsBreak(x)), "1 ausgeblendeter", "{0} ausgeblendete", "1 hidden", "{0} hidden");
        Other(_view.All.Count(SessionView.IsBreak), "1 Unterbrechung", "{0} Unterbrechungen", "1 interruption", "{0} interruptions");
        return others;
    }

    // =====================================================================================
    // Ziel der Aufnahme (Titelseite, „Einleitung und Texte“)
    // =====================================================================================

    TextBox? _goalBox;

    /// <summary>Titelseite öffnen und das Ziel zum Ändern anbieten.</summary>
    void EditGoal()
    {
        SetFold("doc.texts", true);
        if (_cover) DocDetails(); else ShowCover();
        FocusGoal();
    }

    /// <summary>Erst nach dem Anordnen: Ein eben angelegtes Feld nimmt den Fokus sonst nicht an.</summary>
    void FocusGoal() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { _goalBox?.BringIntoView(); _goalBox?.Focus(); });

    /// <summary>
    /// Ziel, erwartetes Ergebnis und Bezug aus dem Aufnahmestart ändern – sie stehen in der fertigen Anleitung unter der Einleitung und im
    /// Fehlerbericht. Hat die Aufnahme keine, genügt eine Schaltfläche.
    /// </summary>
    void GoalFields(Panel host)
    {
        var recorded = _view.Session.Manifest.Obj("goal");
        string Now(string key) => (_view.Edits.Obj("goal")?[key] != null ? _view.Edits.Obj("goal") : recorded).Str(key) ?? "";
        var box = new StackPanel();
        host.Children.Add(box);
        void Fields()
        {
            box.Children.Clear();
            TextBox Field(string key, string label, string placeholder, string? hint, bool lines)
            {
                var t = CommitBox(Now(key), v => QuietChange(e => SessionEdits.SetGoal(e, recorded, key, v)), placeholder, lines);
                t.MaxLength = lines ? 2000 : 200;
                box.Children.Add(U.Field(label, t, hint));
                return t;
            }
            _goalBox = Field("description", Loc.L("Ziel", "Goal"), Loc.L("z. B. Neuen Kontakt im Adressbuch anlegen", "e.g. Create a new contact in the address book"), null, true);
            Field("expected", Loc.L("Erwartetes Ergebnis", "Expected result"), Loc.L("z. B. Der Kontakt erscheint in der Liste", "e.g. The contact appears in the list"), Loc.L("Beides steht in der Anleitung unter der Einleitung.", "Both appear below the introduction in the guide."), true);
            Field("reference", Loc.L("Bezug", "Reference"), Loc.L("z. B. Ticketnummer", "e.g. Ticket number"), Loc.L("Für Fehlerbericht, KI-Paket und Testgerüst.", "For the bug report, AI package and test scaffold."), false);
        }
        _goalBox = null;
        if (new[] { "description", "expected", "reference" }.Any(k => Now(k).Length > 0)) { Fields(); return; }
        if (_view.Session.ReadOnly) return;
        var add = U.Ghost(Theme.IAdd, Loc.L("Ziel und erwartetes Ergebnis", "Goal and expected result"), () => { Fields(); FocusGoal(); }, Loc.L("Was soll am Ende erreicht sein? Steht unter der Einleitung und im Fehlerbericht.", "What should be achieved in the end? Appears below the introduction and in the bug report."));
        add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(-6, -4, 0, 14);
        box.Children.Add(add);
    }
}
