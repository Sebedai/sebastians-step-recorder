using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Kopfbereich des Editors: kurze Menüleiste, Befehlssuche und rechts, was fast jeder braucht – Rückgängig, Prüfen, Kopieren,
/// Exportieren. Darunter höchstens ein Vorschlag, der gerade zur Aufnahme passt (<see cref="NextSteps"/>).
/// </summary>
sealed partial class ViewerWindow
{
    readonly Border _hintHost = new() { Visibility = Visibility.Collapsed };
    NextStep? _hintShown;

    FrameworkElement BuildHeader()
    {
        _undoBtn = CmdButton("undo", null); _redoBtn = CmdButton("redo", null);
        _undoBtn.Margin = _redoBtn.Margin = new Thickness(1, 0, 1, 0);

        var review = MenuCmdButton(Theme.IChecklist, Loc.L("Prüfen", "Check"), Loc.L("Eingaben durchsehen, Qualität prüfen, persönliche Daten finden, aufräumen", "Review input, check quality, find personal data, clean up"), 2, ReviewMenu);
        _reviewCount.HorizontalAlignment = HorizontalAlignment.Center;
        _reviewBadge = new Border { Background = Theme.WarnSoft, CornerRadius = new CornerRadius(999), Padding = new Thickness(7, 1, 7, 2), MinWidth = 22, Margin = new Thickness(8, 0, 0, 0), Child = _reviewCount, VerticalAlignment = VerticalAlignment.Center, ToolTip = Loc.L("Ungeprüfte Eingaben – vor dem Weitergeben ansehen", "Unreviewed input – look at it before sharing") };
        ((StackPanel)review.Content).Children.Insert(2, _reviewBadge);
        var copy = MenuCmdButton(Theme.ICopy, Loc.L("Kopieren", "Copy"), Loc.L("Schritt oder ganze Anleitung in die Zwischenablage – zum Einfügen in E-Mail, Word oder Teams", "Copy the step or the whole guide to the clipboard – to paste into e-mail, Word or Teams"), 2, CopyMenu);
        var export = MenuCmdButton(Theme.IExport, Loc.L("Exportieren", "Export"), Loc.F("Anleitung erstellen: PDF, Word, HTML … ({0} öffnet alle Optionen)", "Create the guide: PDF, Word, HTML … ({0} opens all options)", Cmd("export").Gesture), 0, ExportMenu, "Primary");
        export.Margin = new Thickness(8, 0, 0, 0);

        var cmds = U.Row(_undoBtn, _redoBtn, U.VSep(), review, copy, export);
        cmds.VerticalAlignment = VerticalAlignment.Center;
        var search = BuildCommandSearch();
        search.HorizontalAlignment = HorizontalAlignment.Center;
        // Menü links, Suche in der Mitte, Befehle rechts – die Tab-Taste geht in derselben Reihenfolge
        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); bar.ColumnDefinitions.Add(new ColumnDefinition()); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.Children.Add(BuildMenuBar());
        Grid.SetColumn(search, 1); bar.Children.Add(search);
        Grid.SetColumn(cmds, 2); bar.Children.Add(cmds);
        return new Border { Padding = new Thickness(8, 0, 16, 8), Child = bar };
    }

    /// <summary>Suchfeld „Was möchten Sie tun?“: öffnet die Befehlspalette – so muss niemand wissen, in welchem Menü etwas steckt.</summary>
    Button BuildCommandSearch()
    {
        var label = new TextBlock { Text = Loc.L("Was möchten Sie tun?", "What do you want to do?"), Foreground = Theme.Muted, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var key = new TextBlock { Text = GestureOf("palette"), FontSize = Theme.FsCaption, Foreground = Theme.Muted, Margin = new Thickness(28, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var b = U.Make(null).Named(Loc.L("Befehl suchen", "Search command"), TipOf("palette"));
        b.Content = U.Row(U.Icon(Theme.ISearch, 14, Theme.Muted), label, key);
        b.ToolTip = Loc.F("Jede Funktion per Namen finden, z. B. „schwärzen“ oder „Kapitel“ ({0})", "Find any function by name, e.g. “redact” or “chapter” ({0})", GestureOf("palette"));
        b.Click += (_, _) => Run("palette");
        _labels.Add((label, 1)); _labels.Add((key, 3));
        return b;
    }

    // =====================================================================================
    // Exportieren mit einem Klick
    // =====================================================================================

    (string id, string name, string info, string glyph)[] QuickFormats() => ExportRunner.QuickFormats(Purpose);

    /// <summary>Aufnahmemodus („guide“, „support“, „bugRepro“ …), wie er in der Aufnahme steht.</summary>
    string? Purpose => _view.Session.Manifest.Obj("profile")?.Str("id");

    /// <summary>Menü des Knopfs „Exportieren“: ein Klick auf das Format genügt; alles Weitere steht im Dialog.</summary>
    List<object> ExportMenu()
    {
        var items = new List<object>();
        var ui = AppState.Load().PeekSession(SessionKey);
        // seit dem letzten Export geändert: Das Naheliegende steht oben
        bool changed = OutdatedFile(ui) is { } file && (File.Exists(file) || Directory.Exists(file));
        if (changed) { items.Add(U.MiInfo(Loc.F("„{0}“ aktualisieren", "Update “{0}”", ShortName(ui!.ExportFile!)), Loc.L("mit Ihren letzten Änderungen", "with your latest changes"), () => Run("repeatExport"), Theme.ISync)); items.Add(Sep()); }
        foreach (var (id, name, info, glyph) in QuickFormats()) { string f = id; items.Add(U.MiInfo(name, info, () => QuickExport(f), glyph)); }
        items.Add(Sep());
        if (!changed && ui?.Export is { } last)
            items.Add(Item("repeatExport", Loc.F("Wie zuletzt: {0}", "Same as last time: {0}", Path.GetFileName((last.Str("target") ?? "").TrimEnd('\\', '/')) is { Length: > 0 } t ? t : last.Str("format"))));
        items.Add(Item("copyGuide")); items.Add(Item("print")); items.Add(Item("preview")); items.Add(Item("publish"));
        items.Add(Sep());
        items.Add(Item("export", Loc.L("Alle Formate und Optionen …", "All formats and options …")));
        return items;
    }

    /// <summary>Export ohne Dialog: Optionen wie beim letzten Mal, Ziel im gemerkten Ordner – ohne fremde Dateien zu ersetzen.</summary>
    internal void QuickExport(string format)
    {
        if (_exporting) return;
        InlineCommit();
        if (!ReviewedFor(format)) return;
        var st = AppState.Load();
        var r = ExportRunner.Initial(_view, format, st);
        r.Target = ExportRunner.QuickTarget(_view, r, st);
        ExportRunner.Remember(_view, r, null);
        RunExport(r);
    }

    // =====================================================================================
    // Vorschlag unter der Kopfzeile
    // =====================================================================================

    /// <summary>Zuletzt erstellte Datei, wenn ihr spätere Änderungen fehlen und das beim Öffnen des Fensters festgestellt wurde.</summary>
    string? _staleExport;
    bool _hintPending;

    /// <summary>Die zuletzt erstellte Datei, falls sich die Anleitung seitdem geändert hat (ob es die Datei noch gibt, prüft der Aufrufer).</summary>
    string? OutdatedFile(SessionUiState? ui) => ui is { ExportFile: { Length: > 0 } file, ExportState: { } state } && state != EditHistory.Fingerprint(_view.Edits) ? file : null;

    static string ShortName(string path)
    {
        string name = Path.GetFileName(path.TrimEnd('\\', '/'));
        return name.Length <= 44 ? name : name[..28] + " … " + name[^12..];
    }

    /// <summary>
    /// Fehlen der zuletzt erstellten Datei Änderungen? Geprüft wird beim Öffnen und bei jeder Rückkehr ins Fenster – nicht während der
    /// Arbeit, damit die Seite dabei nicht springt. Der Blick auf die Datei läuft im Hintergrund, sie kann auf einem Netzlaufwerk liegen.
    /// </summary>
    async void CheckExport()
    {
        try
        {
            string? file = OutdatedFile(AppState.Load().PeekSession(SessionKey));
            if (file != null && !await Task.Run(() => File.Exists(file) || Directory.Exists(file))) file = null;
            if (_closed || file == _staleExport) return;
            _staleExport = file;
            UpdateHint();
        }
        catch (Exception ex) { AppLog.Write("Letzter Export: " + ex.Message); }
    }

    /// <summary>Vorschlag prüfen – nach einer Änderung einmal, sobald die Oberfläche Zeit hat; beim Aufbau des Fensters sofort.</summary>
    void UpdateHint()
    {
        if (!IsLoaded) { ShowHint(); return; }
        if (_hintPending) return;
        _hintPending = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => { _hintPending = false; if (!_closed) ShowHint(); });
    }

    /// <summary>Zeigt den dringendsten passenden Vorschlag oder nichts (abschaltbar in den Einstellungen).</summary>
    void ShowHint()
    {
        NextStep? next = null;
        try
        {
            if (AppSettings.Load().EditorHints)
            {
                var ui = AppState.Load().PeekSession(SessionKey);
                if (_staleExport != null && OutdatedFile(ui) != _staleExport) _staleExport = null;   // zurückgenommen oder neu erstellt
                next = NextSteps.For(_view, ui?.Dismissed, ui?.Export != null, _staleExport != null).FirstOrDefault();
            }
        }
        catch (Exception ex) { AppLog.Write("Vorschlag: " + ex.Message); }
        if (next == _hintShown) return;
        _hintShown = next;
        _hintHost.Visibility = next != null ? Visibility.Visible : Visibility.Collapsed;
        _hintHost.Child = next != null ? HintBar(next) : null;
    }

    FrameworkElement HintBar(NextStep h)
    {
        var acts = new List<Button>();
        void Act(string? glyph, string text, Action a, string? tip = null, bool main = false) => acts.Add(U.Btn(glyph, text, a, tip, main ? null : "Ghost"));
        string glyph, msg;
        switch (h.Id)
        {
            case NextSteps.Review:
                glyph = Theme.IShield;
                msg = Loc.N(h.Count, "1 Eingabe könnte vertraulich sein. Kurz ansehen, bevor Sie die Anleitung weitergeben.", "{0} Eingaben könnten vertraulich sein. Kurz ansehen, bevor Sie die Anleitung weitergeben.",
                    "1 input may be confidential. Take a quick look before you share the guide.", "{0} inputs may be confidential. Take a quick look before you share the guide.");
                Act(null, Loc.L("Jetzt ansehen", "Review now"), () => Run("review"), TipOf("review"), main: true);
                break;
            case NextSteps.Update:
                glyph = Theme.ISync;
                msg = Loc.F("In „{0}“ fehlen Ihre letzten Änderungen.", "“{0}” does not contain your latest changes yet.", ShortName(_staleExport ?? ""));
                Act(null, Loc.L("Aktualisieren", "Update"), () => Run("repeatExport"), Loc.F("Dieselbe Datei mit denselben Optionen neu erstellen ({0})", "Create the same file again with the same options ({0})", GestureOf("repeatExport")), main: true);
                break;
            case NextSteps.Share:
                glyph = Theme.ICheck;
                int cleaned = _view.All.Count(s => s.Hidden && s.CleanupReason != null);
                msg = Loc.N(h.Count, "1 Schritt aufgenommen", "{0} Schritte aufgenommen", "1 step recorded", "{0} steps recorded")
                    + (cleaned > 0 ? Loc.N(cleaned, ", 1 überflüssiger ausgeblendet", ", {0} überflüssige ausgeblendet", ", 1 unnecessary one hidden", ", {0} unnecessary ones hidden") : "") + ". " + Loc.L("Gleich weitergeben:", "Share right away:");
                foreach (var (id, name, info, _) in QuickFormats().Take(3)) { string f = id; Act(null, name, () => QuickExport(f), Loc.F("{0} erstellen – {1}", "Create {0} – {1}", name, info), main: true); }
                Act(Theme.ICopy, Loc.L("Kopieren", "Copy"), () => Run("copyGuide"), Loc.L("Ganze Anleitung kopieren und in E-Mail, Word oder Teams einfügen", "Copy the whole guide and paste it into e-mail, Word or Teams"));
                if (cleaned > 0) Act(Theme.IEye, Loc.L("Ausgeblendete ansehen", "Show hidden"), () => Run("cleanup"));
                break;
            case NextSteps.Cleanup:
                glyph = Theme.IInfo;
                msg = Loc.N(h.Count, "1 Schritt wirkt überflüssig, zum Beispiel ein doppelter Klick.", "{0} Schritte wirken überflüssig, zum Beispiel doppelte Klicks.", "1 step looks unnecessary, for example a repeated click.", "{0} steps look unnecessary, for example repeated clicks.");
                Act(null, Loc.L("Ansehen und ausblenden …", "Look and hide …"), () => Run("cleanup"), null, main: true);
                break;
            default:
                glyph = Theme.IDoc;
                msg = Loc.F("Lange Anleitung über mehrere Programme: Sollen {0} Kapitel sie gliedern?", "Long guide across several programs: should {0} chapters structure it?", h.Count);
                Act(null, Loc.L("Vorschläge ansehen …", "See suggestions …"), () => Run("suggestChapters"), null, main: true);
                break;
        }
        var icon = U.Icon(glyph, 16, h.Id == NextSteps.Review ? Theme.Warn : Theme.AccentText); icon.Margin = new Thickness(0, 0, 10, 0);
        var text = U.Text(msg, Theme.FsBody, margin: new Thickness(0, 0, 12, 0)); text.VerticalAlignment = VerticalAlignment.Center;
        var line = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(U.Row(icon, text));
        foreach (var b in acts) { b.Margin = new Thickness(0, 2, 6, 2); b.Padding = new Thickness(12, 4, 12, 4); b.MinHeight = 28; line.Children.Add(b); }
        var close = U.Ghost(Theme.IClose, null, () => DismissHint(h.Id), Loc.L("Vorschlag ausblenden (dauerhaft abschaltbar in den Einstellungen)", "Hide this suggestion (can be turned off in the settings)"));
        close.Margin = new Thickness(8, 0, 0, 0); close.Padding = new Thickness(8, 4, 8, 4); close.VerticalAlignment = VerticalAlignment.Center;
        var bar = U.LeftRight(line, close);
        return new Border { Background = h.Id == NextSteps.Review ? Theme.WarnSoft : Theme.AccentSoft, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(18, 5, 10, 5), Child = bar };
    }

    void DismissHint(string id)
    {
        AppState.Update(st => { var s = st.Session(SessionKey); (s.Dismissed ??= new()).Add(id); });
        UpdateHint();
    }
}
