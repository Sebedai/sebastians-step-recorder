using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using StepRecorder.Data;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Navigation und Seiten des Startfensters: Neue Aufnahme · Aufnahmen · Einstellungen · Hilfe
/// (linke Spalte wie in den Windows-Einstellungen; unter 900 px nur Symbole).
/// </summary>
sealed partial class StartWindow
{
    const double NavWidth = 232, NavCompact = 60;
    string _page = "new";
    readonly Dictionary<string, RadioButton> _nav = new();
    readonly List<TextBlock> _navLabels = new();
    readonly ContentControl _pageHost = new() { Focusable = false };
    FrameworkElement _newPage = null!;
    Grid _navPanel = null!;

    FrameworkElement BuildNav()
    {
        var top = new StackPanel { Margin = new Thickness(8, 6, 8, 0) };
        var bottom = new StackPanel { Margin = new Thickness(8, 0, 8, 12) };
        void Item(string id, string glyph, string text, string tip, Panel host)
        {
            var icon = U.Icon(glyph, 16); icon.VerticalAlignment = VerticalAlignment.Center;
            var label = U.Text(text, Theme.FsBody, margin: new Thickness(14, 0, 0, 0)); label.VerticalAlignment = VerticalAlignment.Center;
            _navLabels.Add(label);
            var rb = new RadioButton { GroupName = "startnav", Style = Theme.Style("NavItem"), Content = U.Row(icon, label), ToolTip = tip, Margin = new Thickness(0, 0, 0, 4) };
            System.Windows.Automation.AutomationProperties.SetName(rb, text);
            rb.Checked += (_, _) => { if (_page != id) ShowPage(id); };
            _nav[id] = rb;
            host.Children.Add(rb);
        }
        Item("new", Theme.IRecord, Loc.L("Neue Aufnahme", "New recording"), Loc.L("Zweck und Bereich wählen – ein Klick startet die Aufnahme", "Choose purpose and area – one click starts recording"), top);
        Item("sessions", Theme.IHistory, Loc.L("Aufnahmen", "Recordings"), Loc.L("Alle Aufnahmen: suchen, öffnen, exportieren, umbenennen, löschen (Strg+L)", "All recordings: search, open, export, rename, delete (Ctrl+L)"), top);
        Item("settings", Theme.ISettings, Loc.L("Einstellungen", "Settings"), Loc.L("Darstellung, Sprache, Aufnahme, Tastenkürzel, Speicher und Schutz", "Appearance, language, recording, shortcuts, storage and protection"), bottom);
        Item("help", Theme.IHelp, Loc.L("Hilfe", "Help"), Loc.L("So funktioniert es, Tastenkürzel, KI-Zugriff, Version und Lizenz", "How it works, shortcuts, AI access, version and licence"), bottom);
        // oben die Seiten, unten Einstellungen und Hilfe – die Tab-Taste geht in dieser Reihenfolge
        _navPanel = U.Stack(top, bottom);
        _navPanel.Width = NavWidth;
        return _navPanel;
    }

    /// <summary>Schmale Fenster: Navigation nur mit Symbolen.</summary>
    void AdaptNav()
    {
        if (_navPanel == null) return;
        bool compact = ActualWidth < 900;
        _navPanel.Width = compact ? NavCompact : NavWidth;
        foreach (var l in _navLabels) l.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Seite öffnen (new | sessions | settings | help); „settings/keys“ öffnet gleich einen Bereich der Einstellungen.</summary>
    public void ShowPage(string page)
    {
        int tab = 0;
        if (page.IndexOf('/') is var slash and > 0) { tab = Math.Max(0, Array.IndexOf(SettingsPage.TabIds, page[(slash + 1)..])); page = page[..slash]; }
        if (!_nav.ContainsKey(page)) page = "new";
        _page = page;
        if (_nav[page].IsChecked != true) _nav[page].IsChecked = true;
        _pageHost.Content = page switch
        {
            "sessions" => new LibraryPage(() => ShowPage("new")),
            "settings" => BuildSettingsPage(tab),
            "help" => BuildHelpPage(),
            _ => _newPage,
        };
        if (page == "new") RefreshNewPage();
        if (_pageHost.Content is UIElement ue && page != "new") Anim.Appear(ue, 0, 4, 160);
    }

    /// <summary>Seite „Aufnahmen“ neu einlesen, falls sie offen ist (z. B. nach dem Schließen des Editors).</summary>
    public void RescanLibrary() { if (_page == "sessions" && _pageHost.Content is LibraryPage lp) lp.Rescan(); }

    // =====================================================================================
    // Einstellungen
    // =====================================================================================

    FrameworkElement BuildSettingsPage(int tab)
    {
        var page = SettingsPage.Build(this, tab, t => _pageHost.Content = BuildSettingsPage(t));
        // bei wenig Platz scrollen statt verkleinern – die Schrift bleibt gut lesbar
        return new ScrollViewer { Content = new Border { Child = page, Padding = new Thickness(32, 8, 32, 20) }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    }

    // =====================================================================================
    // Hilfe
    // =====================================================================================

    FrameworkElement BuildHelpPage()
    {
        var col = new StackPanel { Margin = new Thickness(32, 8, 32, 24), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        col.Children.Add(U.Heading(Loc.L("Hilfe", "Help"), Theme.FsHero, new Thickness(0, 0, 0, 4)));
        col.Children.Add(U.Hint(Loc.F("{0} zeichnet Arbeitsschritte auf und macht daraus Anleitungen, Support-Pakete und Unterlagen für KI – portabel, offline, ohne Installation.",
            "{0} records work steps and turns them into guides, support packages and material for AI – portable, offline, no installation.", AppInfo.DisplayName), new Thickness(0, 0, 0, 4)));

        // So funktioniert es: dieselben drei Schritte wie bei der Begrüßung
        col.Children.Add(U.SectionLabel(Loc.L("So funktioniert es", "How it works")));
        var s = AppSettings.Load();
        string stop = Loc.Keys(s.Hotkey("stop")), privacy = Loc.Keys(s.Hotkey("privacy"));
        var steps = new UniformGrid { Margin = new Thickness(-4, 0, -4, 0) };
        foreach (var (glyph, head, text) in new[]
        {
            (Theme.IRecord, Loc.L("Aufnehmen", "Record"), Loc.L("„Ganzer Bildschirm“, „Ein Programm“ oder „Ausschnitt“ anklicken und arbeiten wie immer. Jeder Klick wird ein Schritt mit Bild.",
                "Click “Full screen”, “One program” or “Area” and work as usual. Every click becomes a step with an image.") + (stop.Length > 0 ? Loc.F(" {0} beendet.", " {0} stops.", stop) : "")),
            (Theme.IEdit, Loc.L("Überarbeiten", "Edit"), Loc.L("Texte im Editor anklicken und ändern, Hinweise ergänzen, Überflüssiges ausblenden, Vertrauliches schwärzen.",
                "Click and change texts in the editor, add notes, hide what is not needed, redact what is confidential.")),
            (Theme.IExport, Loc.L("Weitergeben", "Share"), Loc.L("„Exportieren“ macht daraus PDF, Word, HTML, Video, ein Paket für den Support oder Unterlagen für eine KI.",
                "“Export” turns it into PDF, Word, HTML, a video, a package for support or material for an AI.")),
        })
        {
            var card = U.Card(U.Col(U.Icon(glyph, 20, Theme.AccentText).Set(i => { i.HorizontalAlignment = HorizontalAlignment.Left; i.Margin = new Thickness(0, 0, 0, 10); }), U.Text(head, Theme.FsBody, true, margin: new Thickness(0, 0, 0, 4)), U.Hint(text)), new Thickness(16, 16, 16, 16), new Thickness(4, 0, 4, 8));
            steps.Children.Add(card);
        }
        steps.Columns = 3; steps.SizeChanged += (_, e) => { if (e.WidthChanged) steps.Columns = e.NewSize.Width < 560 ? 1 : 3; };
        col.Children.Add(steps);

        // Drei Dinge, die man leicht übersieht
        col.Children.Add(U.SectionLabel(Loc.L("Gut zu wissen", "Good to know")));
        FrameworkElement Tip(string glyph, string text)
        {
            var icon = U.Icon(glyph, 15, Theme.Muted); icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 2, 12, 0);
            var line = new DockPanel { Margin = new Thickness(0, 5, 0, 5) }; DockPanel.SetDock(icon, Dock.Left);
            line.Children.Add(icon); line.Children.Add(U.Para(text)); return line;
        }
        var tips = U.Col(
            Tip(Theme.ILock, Loc.L("Passwortfelder werden maskiert. Vor anderem Vertraulichen hilft die Privattaste: Eingaben werden dann nur gezählt, nicht gespeichert.", "Password fields are masked. For anything else confidential, use the privacy key: input is then only counted, not stored.") + (privacy.Length > 0 ? $" ({privacy})" : "")),
            Tip(Theme.IEye, Loc.L("Leiste und Rahmen der Aufnahme sind auf den Bildern nie zu sehen.", "The recording bar and frame never appear in the images.")),
            Tip(Theme.ISearch, Loc.F("Im Editor findet {0} jede Funktion per Namen, F1 zeigt alle Tastenkürzel.", "In the editor, {0} finds any function by name, F1 shows all shortcuts.", Loc.Keys("Ctrl+Shift+P"))));
        col.Children.Add(U.Card(tips, new Thickness(16, 11, 16, 11)));

        // Tastenkürzel während der Aufnahme
        col.Children.Add(U.SectionLabel(Loc.L("Tastenkürzel der Aufnahme", "Recording shortcuts")));
        var keys = U.Btn(null, Loc.L("Ändern …", "Change …"), () => ShowPage("settings/keys"), null, "Link"); keys.Margin = new Thickness(-4, -4, 0, 0); keys.VerticalAlignment = VerticalAlignment.Top;
        col.Children.Add(new WrapPanel { Margin = new Thickness(0, 0, 0, 10), Children = { U.Hint(Loc.L("Sie gelten während der Aufnahme überall, auch wenn ein anderes Programm vorn ist.", "They work everywhere while recording, even when another program is in front.")), keys } });
        col.Children.Add(U.Card(Shortcuts.View(Shortcuts.Recording(), 1), new Thickness(18, 16, 0, 0)));

        // Für KI-Agenten
        col.Children.Add(U.SectionLabel(Loc.L("Für KI-Agenten", "For AI agents")));
        var aiBtn = U.Btn(Theme.IRobot, Loc.L("Mit KI verbinden …", "Connect to AI …"), () => AiConnect.Show(this), Loc.L("Fertige Einrichtung für Claude & Co. anzeigen", "Show the ready-made setup for Claude & co."));
        aiBtn.HorizontalAlignment = HorizontalAlignment.Left; aiBtn.Margin = new Thickness(-3, 10, 0, 0);
        col.Children.Add(U.Card(U.Col(U.Para(Loc.L("Aufnahmen lassen sich direkt an KI-Assistenten geben: als KI-Paket (Exportieren › KI-Paket) oder über den eingebauten MCP-Server.",
            "Recordings can be handed straight to AI assistants: as an AI package (Export › AI package) or via the built-in MCP server.")), aiBtn), new Thickness(16, 14, 16, 14)));

        // Über
        col.Children.Add(U.SectionLabel(Loc.L("Über", "About")));
        var texts = U.Btn(null, Loc.L("Lizenztexte", "Licence texts"), () => LicenseDialog.Show(this), null, "Link"); texts.Margin = new Thickness(-4, -5, 0, 0); texts.VerticalAlignment = VerticalAlignment.Top;
        var about = U.Col(
            U.Text(AppInfo.DisplayName, Theme.FsBody, true),
            U.Meta(Loc.F("Version {0} · offline · kostenlos, auch beruflich", "Version {0} · offline · free, also commercially", AppInfo.Version), new Thickness(0, 2, 0, 8)),
            U.Para(Loc.L("Lizenz: MIT + NO CLAUDE License (MITNC-1.0). Sie schließt Anthropic und verbundene Unternehmen aus, nicht die Werkzeuge, die Sie selbst mit dem Programm verwenden.",
                "Licence: MIT + NO CLAUDE License (MITNC-1.0). It excludes Anthropic and its affiliates, not the tools you choose to use with the program."), margin: new Thickness(0, 0, 0, 6)),
            new WrapPanel { Children = {
#if ANONYMOUS
                U.Para(Loc.L("Enthält Bestandteile unter MIT-Lizenz (.NET, WPF, WPF UI).", "Contains components under the MIT licence (.NET, WPF, WPF UI).")),
#else
                U.Para(Loc.L("© 2026 Sebedai. Enthält Bestandteile unter MIT-Lizenz (.NET, WPF, WPF UI).", "© 2026 Sebedai. Contains components under the MIT licence (.NET, WPF, WPF UI).")),
#endif
                texts } });
        var links = new WrapPanel { Margin = new Thickness(-3, 10, 0, 0) };
#if !ANONYMOUS
        links.Children.Add(U.Btn(Theme.ISearch, Loc.L("Nach Updates suchen", "Check for updates"), () => _ = UpdateCheck.CheckInteractiveAsync(), Loc.L("Einmalig nach einer neuen Version suchen – ohne Kennung, heruntergeladen wird nichts", "Check once for a new version – no identifier, nothing is downloaded")));
        links.Children.Add(U.Btn(Theme.IGlobe, Loc.L("Projektseite", "Project page"), UpdateCheck.OpenReleases, UpdateCheck.ReleasesPage));
#endif
        links.Children.Add(U.Btn(Theme.IWrench, Loc.L("Diagnose-Paket erstellen …", "Create diagnostics package …"), () => DiagnosticsDialog.Create(this), Loc.L("Für eine Fehlermeldung: Protokoll und Systemangaben, ohne Aufnahmen", "For a bug report: log and system information, without recordings")));
        links.Children.Add(U.Btn(Theme.IFolder, Loc.L("Protokollordner", "Log folder"), () => Shell.Reveal(AppLog.FilePath)));
        about.Children.Add(links);
        col.Children.Add(U.Card(about, new Thickness(16, 14, 16, 14)));

        return new ScrollViewer { Content = col, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    /// <summary>Nur für Entwickler-Schnappschüsse: alle Seiten nacheinander zeigen und abbilden.</summary>
    internal void DevPages(Action save)
    {
        void Flush() { for (int i = 0; i < 8; i++) Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => { }); }
        void Settle() { Flush(); System.Threading.Thread.Sleep(400); Flush(); save(); }
        _profiles[1].IsChecked = true; ToggleMore(); Settle(); ToggleMore(); _profiles[0].IsChecked = true;
        ShowPage("sessions"); Settle();
        if (_pageHost.Content is LibraryPage lib) lib.DevStates(Settle);
        for (int t = 0; t < SettingsPage.TabIds.Length; t++) { ShowPage("settings/" + SettingsPage.TabIds[t]); Flush(); save(); }
        foreach (var id in new[] { "recording", "advanced" }) { ShowPage("settings/" + id); Flush(); OpenFolds(_pageHost); Flush(); save(); }
        ShowPage("help"); Flush(); save();
        // schmales Fenster: nichts darf abgeschnitten sein
        double w = Width; Width = MinWidth;
        foreach (var id in new[] { "new", "sessions", "settings/general", "help" }) { ShowPage(id); Settle(); }
        Width = w; ShowPage("new"); Flush();
        RecordingPicker.Ask(this, Loc.L("Aufnahme anhängen", "Append recording"), Loc.L("Anhängen", "Append"), Loc.L("Ihre Schritte erscheinen in der fertigen Anleitung als eigenes Kapitel am Ende.", "Its steps appear as a separate chapter at the end of the finished guide."));
        static void OpenFolds(DependencyObject d)
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
                if (c is Button b && b.Style == Theme.Style("RowButton")) b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); else OpenFolds(c);
            }
        }
    }
}
