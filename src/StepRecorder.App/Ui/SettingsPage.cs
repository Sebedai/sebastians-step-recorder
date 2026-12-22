using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using StepRecorder.Data;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Seite „Einstellungen“ im Startfenster. Jede Änderung gilt sofort – es gibt kein „Speichern“. Was den Schutz abschwächt, fragt
/// vorher nach. Seltenes (Zweck „Eigene“, Erinnerungen, Quellen für Entwickler) steht eingeklappt.
/// </summary>
static class SettingsPage
{
    public static readonly string[] TabIds = { "general", "recording", "guides", "keys", "protection", "advanced" };

    static string Title => Loc.L("Einstellungen", "Settings");

    /// <summary>Baut die Seite. <paramref name="rebuild"/> baut sie mit dem genannten Bereich neu auf (nach Import oder Zurücksetzen).</summary>
    public static FrameworkElement Build(Window owner, int tab, Action<int> rebuild)
    {
        var s = AppSettings.Load();
        int current = Math.Clamp(tab, 0, TabIds.Length - 1);
        var page = new StackPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Stretch };
        // Solange die Einstellungen offen sind, ist das eigene Sofort-Kürzel abgemeldet (sonst gälte es bei der Prüfung als „belegt“)
        bool paused = false;
        page.Loaded += (_, _) => { if (!paused && UiApp.Instance.Recording == null) { paused = true; UiApp.Instance.UnregisterGlobalHotkeys(); } };
        // Beim Beenden und beim Neustart gibt es die Anwendung hier schon nicht mehr
        page.Unloaded += (_, _) => { if (paused && Application.Current is UiApp { Recording: null } app) app.RegisterGlobalHotkeys(); paused = false; };

        var parts = new Func<FrameworkElement>[] { () => General(s), () => Recording(s), () => Guides(owner, s), () => Keys(s), () => Protection(owner, s, () => rebuild(current)), () => Advanced(owner, s, () => rebuild(current)) };
        var (track, tabs) = U.Segmented("settab", current, (Theme.ISettings, Loc.L("Allgemein", "General")), (Theme.IRecord, Loc.L("Aufnahme", "Recording")), (Theme.IDoc, Loc.L("Anleitungen", "Guides")),
            (Theme.IKeyboard, Loc.L("Tastenkürzel", "Shortcuts")), (Theme.IShield, Loc.L("Schutz und Speicher", "Protection and storage")), (Theme.IWrench, Loc.L("Erweitert", "Advanced")));
        track.Margin = new Thickness(-12, 0, 0, 16);
        // jeder Bereich entsteht beim ersten Ansehen
        var host = new ContentControl { Focusable = false };
        var built = new FrameworkElement?[parts.Length];
        void Show(int i) { current = i; host.Content = built[i] ??= parts[i](); }
        for (int t = 0; t < tabs.Length; t++) { int k = t; tabs[t].Checked += (_, _) => Show(k); }
        Show(current);

        page.Children.Add(U.Heading(Title, Theme.FsHero, new Thickness(0, 0, 0, 2)));
        page.Children.Add(U.Hint(Loc.L("Änderungen gelten sofort.", "Changes apply immediately."), new Thickness(0, 0, 0, 10)));
        if (s.LoadNotice != null) page.Children.Add(new Border { Background = Theme.WarnSoft, CornerRadius = new CornerRadius(Theme.RInset), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 12), Child = U.Text(s.LoadNotice, fg: Theme.Warn) });
        page.Children.Add(track); page.Children.Add(host);
        return page;
    }

    // =====================================================================================
    // Bereiche
    // =====================================================================================

    static FrameworkElement General(AppSettings s)
    {
        // Darstellung und Sprache wirken erst nach einem Neustart – den gibt es gleich hier
        string theme0 = s.Theme, ui0 = s.UiLanguage;
        var restart = U.Btn(Theme.IRedo, Loc.L("Jetzt neu starten", "Restart now"), () => UiApp.Instance.Restart("settings"));
        var bar = SettingsUi.Row(Loc.L("Gilt nach einem Neustart des Programms", "Applies after restarting the program"), null, restart);
        var barHost = new Border { Child = bar, Background = Theme.AccentSoft, Visibility = Visibility.Collapsed };
        void Changed() { var n = AppSettings.Load(); barHost.Visibility = n.Theme != theme0 || n.UiLanguage != ui0 ? Visibility.Visible : Visibility.Collapsed; }

        var theme = SettingsUi.Choice(s.Theme, v => { SettingsUi.Apply(x => x.Theme = v); Changed(); return true; }, ("dark", Loc.L("Dunkel", "Dark")), ("light", Loc.L("Hell", "Light")), ("system", Loc.L("Wie Windows", "Like Windows")));
        var ui = SettingsUi.Choice(s.UiLanguage, v => { SettingsUi.Apply(x => x.UiLanguage = v); Changed(); return true; }, ("system", Loc.L("Wie Windows", "Like Windows")), ("de", "Deutsch"), ("en", "English"));

        FrameworkElement? updates = null;
        if (UpdateCheck.Available)
        {
            var now = U.Btn(null, Loc.L("Jetzt suchen", "Check now"), () => _ = UpdateCheck.CheckInteractiveAsync(), Loc.L("Einmalig nach einer neuen Version suchen", "Check once for a new version"), "Link");
            var on = SettingsUi.Switch(s.CheckUpdates, (x, v) => x.CheckUpdates = v).Named(Loc.L("Beim Start nach neuen Versionen suchen", "Check for new versions at startup"));
            now.VerticalAlignment = on.VerticalAlignment = VerticalAlignment.Center; now.Margin = new Thickness(0, 0, 12, 0);
            updates = SettingsUi.Row(Loc.L("Beim Start nach neuen Versionen suchen", "Check for new versions at startup"),
                Loc.L("Fragt nur die öffentliche Release-Seite ab, ohne Kennung oder persönliche Daten. Heruntergeladen wird nichts.", "Only queries the public release page, without any identifier or personal data. Nothing is downloaded."), U.Row(now, on));
        }
        string key = Loc.Keys(s.Hotkey("instantPause"));
        return U.Col(
            SettingsUi.Group(SettingsUi.Row(Loc.L("Darstellung", "Appearance"), null, theme), SettingsUi.Row(Loc.L("Sprache des Programms", "Program language"), null, ui), barHost),
            SettingsUi.Group(
                SettingsUi.Row(Loc.L("Vorschläge im Editor", "Suggestions in the editor"), Loc.L("Zeigt über der Aufnahme höchstens einen passenden nächsten Schritt, zum Beispiel „Gleich weitergeben“.", "Shows at most one fitting next step above the recording, for example “Share right away”."),
                    SettingsUi.Switch(s.EditorHints, (x, v) => x.EditorHints = v)),
                SettingsUi.Row(Loc.L("Im Infobereich bereit bleiben", "Stay ready in the notification area"),
                    (key.Length > 0 ? Loc.F("„Sofort aufnehmen“ ({0}) geht dann auch ohne offenes Fenster. ", "“Record now” ({0}) then works without an open window. ", key) : "") + Loc.L("Kein Autostart; im Leerlauf wird nichts erfasst.", "No autostart; nothing is captured while idle."),
                    SettingsUi.Switch(s.StayInTray, (x, v) => x.StayInTray = v)),
                updates));
    }

    static FrameworkElement Recording(AppSettings s)
    {
        var draft = CustomModeChoice.Draft.From(s);
        return U.Col(
            SettingsUi.Group(
                SettingsUi.Row(Loc.L("Countdown vor dem Start", "Countdown before start"), Loc.L("Bei ausgeblendeter Leiste mindestens 3 Sekunden.", "At least 3 seconds with a hidden bar."),
                    SettingsUi.Choice(s.Countdown >= 5 ? 5 : s.Countdown >= 3 ? 3 : 0, (x, v) => x.Countdown = v, (0, Loc.L("aus – sofort starten", "off – start right away")), (3, Loc.L("3 Sekunden", "3 seconds")), (5, Loc.L("5 Sekunden", "5 seconds")))),
                SettingsUi.Row(Loc.L("Signaltöne", "Sound cues"), Loc.L("Bei Start, Stopp, Pause, Markern und Erinnerungen.", "On start, stop, pause, markers and reminders."),
                    SettingsUi.Choice(s.SoundCues, (x, v) => x.SoundCues = v, ("hidden", Loc.L("nur bei ausgeblendeter Leiste", "only with a hidden bar")), ("always", Loc.L("immer", "always")), ("never", Loc.L("nie", "never")))),
                SettingsUi.Row(Loc.L("Überflüssige Schritte ausblenden", "Hide unnecessary steps"),
                    Loc.L("Doppelte Klicks und Fensterwechsel hin und zurück verschwinden beim ersten Öffnen. Gelöscht wird nichts – zurückholen über Prüfen › Aufräumen.", "Repeated clicks and switching windows back and forth disappear when first opened. Nothing is deleted – bring them back via Check › Clean up."),
                    SettingsUi.Switch(s.AutoCleanup, (x, v) => x.AutoCleanup = v)),
                SettingsUi.Row(Loc.L("Beim Schließen fragen: behalten oder verwerfen?", "Ask on closing: keep or discard?"), Loc.L("Nur bei neuen Aufnahmen. Verworfene kommen in den Papierkorb.", "Only for new recordings. Discarded ones go to the recycle bin."),
                    SettingsUi.Switch(s.AskKeepOnClose, (x, v) => x.AskKeepOnClose = v))),
            SettingsUi.Fold(Theme.IChecklist, Loc.L("Zweck „Eigene“", "Purpose “Custom”"), Loc.L("Was aufgezeichnet wird und was nach dem Stopp passiert. Die anderen Zwecke haben einen festen Umfang.", "What is recorded and what happens after stopping. The other purposes have a fixed scope."),
                () => SettingsUi.Wide(CustomModeChoice.Build(draft, () => SettingsUi.Apply(draft.ApplyTo)))),
            SettingsUi.Fold(Theme.IClock, Loc.L("Erinnerungen und ausgeblendete Leiste", "Reminders and hidden bar"), Loc.L("Für lange Aufnahmen und für Umgebungen wie Windows Server.", "For long recordings and for environments such as Windows Server."), () => U.Col(
                SettingsUi.Row(Loc.L("Erinnern, wenn nichts mehr passiert", "Remind when nothing happens any more"), Loc.L("Die Aufnahme läuft trotzdem weiter.", "The recording continues anyway."),
                    SettingsUi.Choice(s.IdleReminderMinutes, (x, v) => x.IdleReminderMinutes = v, (0, Loc.L("aus", "off")), (5, Loc.L("nach 5 Minuten", "after 5 minutes")), (10, Loc.L("nach 10 Minuten", "after 10 minutes")), (30, Loc.L("nach 30 Minuten", "after 30 minutes")))),
                SettingsUi.Row(Loc.L("Erinnern, dass die Privattaste noch an ist", "Remind that the privacy key is still on"), null,
                    SettingsUi.Choice(s.PrivacyReminderSeconds, (x, v) => x.PrivacyReminderSeconds = v, (30, Loc.L("nach 30 Sekunden", "after 30 seconds")), (60, Loc.L("nach 1 Minute", "after 1 minute")), (120, Loc.L("nach 2 Minuten", "after 2 minutes")))),
                SettingsUi.Row(Loc.L("Leiste ohne Nachfrage ausblenden", "Hide the bar without asking"),
                    Loc.L("Falls Windows nicht garantieren kann, dass die Leiste in den Bildern fehlt, zum Beispiel unter Windows Server 2019. Gesteuert wird dann über Tastenkürzel und das Symbol im Infobereich.", "If Windows cannot guarantee that the bar is missing from the images, for example on Windows Server 2019. You then use shortcuts and the notification area icon."),
                    SettingsUi.Switch(s.InvisibleFallback == "hidden", (x, v) => x.InvisibleFallback = v ? "hidden" : "ask")))));
    }

    static FrameworkElement Guides(Window owner, AppSettings s)
    {
        static string Count(int n) => n == 0 ? Loc.L("Wiederkehrende Hinweise, im Editor mit Strg+Umschalt+B eingefügt.", "Recurring notes, inserted in the editor with Ctrl+Shift+B.") : Loc.N(n, "1 Textbaustein, im Editor mit Strg+Umschalt+B eingefügt.", "{0} Textbausteine, im Editor mit Strg+Umschalt+B eingefügt.", "1 text snippet, inserted in the editor with Ctrl+Shift+B.", "{0} text snippets, inserted in the editor with Ctrl+Shift+B.");
        var host = new ContentControl { Focusable = false };
        void Snippets() => host.Content = SettingsUi.Row(Loc.L("Textbausteine", "Text snippets"), Count(AppSettings.Load().TextSnippets.Count), U.Btn(Theme.ISnippet, Loc.L("Verwalten …", "Manage …"), () => { if (SnippetUi.Manage(owner)) Snippets(); }));
        Snippets();
        return U.Col(
            SettingsUi.Group(
                SettingsUi.Row(Loc.L("Sprache der Anleitungen", "Language of the guides"), Loc.L("Für neue Aufnahmen; im Editor je Aufnahme umschaltbar.", "For new recordings; can be switched per recording in the editor."),
                    SettingsUi.Choice(s.Language, (x, v) => x.Language = v, ("de", "Deutsch"), ("en", "English"))),
                SettingsUi.Row(Loc.L("Anrede in deutschen Anleitungen", "Form of address in German guides"), null,
                    SettingsUi.Choice(s.Address, (x, v) => x.Address = v, ("formal", Loc.L("Sie: „Klicken Sie auf …“", "Sie (formal)")), ("informal", Loc.L("du: „Klicke auf …“", "du (informal)")))),
                host),
            SettingsUi.Group(SettingsUi.Wide(U.Col(
                U.Text(Loc.L("Begriffe ersetzen", "Replace terms")),
                U.Hint(Loc.L("Aus technischen Namen werden in allen automatischen Texten die Begriffe, die bei Ihnen üblich sind.", "Technical names become the terms you use, in all automatic texts."), new Thickness(0, 2, 0, 12)),
                new TermList(s.Glossary, t => SettingsUi.Apply(x => x.Glossary = t))))));
    }

    static FrameworkElement Keys(AppSettings s)
    {
        var editor = new HotkeyEditor(s.EffectiveHotkeys());
        editor.Changed += () => { if (editor.Issues.Count == 0) SettingsUi.Apply(x => x.Hotkeys = new Dictionary<string, string>(editor.Map)); };
        return U.Col(
            U.Hint(Loc.L("Gelten während der Aufnahme überall, auch wenn ein anderes Programm vorn ist. „Sofort aufnehmen“ und „Sofort-Bildschirmfoto“ gelten auch ohne Aufnahme. Zum Ändern eine Taste anklicken und die neue Kombination drücken.",
                "Apply everywhere while recording, even when another program is in front. “Record now” and “Instant screenshot” also work without a recording. To change one, click it and press the new combination."), new Thickness(0, 0, 0, 12)),
            SettingsUi.Group(SettingsUi.Wide(editor)));
    }

    static FrameworkElement Protection(Window owner, AppSettings s, Action rebuild)
    {
        var level = SettingsUi.Choice(s.PrivacyLevel == "strict" ? "strict" : "balanced", v =>
        {
            if (v == "balanced" && !SettingsUi.ConfirmWeaker(Loc.L("Schutzstufe von „Streng“ auf „Schutznetz“ senken?", "Lower the protection level from “strict” to “safety net”?"))) return false;
            SettingsUi.Apply(x => x.PrivacyLevel = v); return true;
        }, ("balanced", Loc.L("Schutznetz: Passwortfelder maskieren", "Safety net: mask password fields")), ("strict", Loc.L("Streng: auch Unbekanntes, Terminal, Fernzugriff", "Strict: also unknown fields, terminals, remote")));

        // Ausgeschlossene Programme: laufende Programme zum Anklicken, damit niemand Prozessnamen kennen muss
        EntryList? excluded = null;
        Button? pick = null;
        pick = U.Btn(null, null, () =>
        {
            var m = U.MenuScope(new ContextMenu { PlacementTarget = pick, Placement = PlacementMode.Bottom });
            foreach (var n in RunningPrograms(excluded!.Items)) { string p = n; m.Items.Add(U.Mi(Path.GetFileNameWithoutExtension(p), null, () => excluded!.Add(p))); }
            if (m.Items.Count == 0) m.Items.Add(new MenuItem { Header = Loc.L("Kein weiteres Programm geöffnet", "No other program open"), IsEnabled = false });
            U.Open(m);
        }, Loc.L("Eines der gerade geöffneten Programme wählen", "Choose one of the programs currently open"));
        pick.Content = U.MenuContent(Theme.IApp, Loc.L("Geöffnetes Programm", "Open program"));
        pick.Named(Loc.L("Geöffnetes Programm ausschließen", "Exclude an open program"));
        excluded = new EntryList(s.Excluded, Loc.L("Ausgeschlossene Programme", "Excluded programs"), Loc.L("Name der EXE, z. B. KeePass.exe", "Name of the EXE, e.g. KeePass.exe"), Loc.L("Kein Programm ausgeschlossen.", "No program excluded."),
            t => t.Length > 0 && Path.GetExtension(t).Length == 0 ? t + ".exe" : t, _ => true,
            e => SettingsUi.ConfirmWeaker(Loc.F("Eingaben in „{0}“ werden künftig aufgezeichnet.", "Input in “{0}” will be recorded from now on.", e)),
            list => SettingsUi.Apply(x => x.Excluded = list), pick);

        // Aufnahmeordner
        string root = AppPaths.DefaultSessionsFolder();
        var change = U.Btn(Theme.IFolder, Loc.L("Ändern …", "Change …"), () =>
        {
            var d = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = Directory.Exists(root) ? root : null, Title = Loc.L("Aufnahmeordner wählen", "Choose recordings folder") };
            if (d.ShowDialog(owner) != true) return;
            SettingsUi.Apply(x => x.SessionsFolder = d.FolderName); rebuild();
        });
        var buttons = U.Row(change); change.Margin = new Thickness(0);
        if (!string.IsNullOrWhiteSpace(s.SessionsFolder))
        {
            var std = U.Btn(null, Loc.L("Standard", "Default"), () => { SettingsUi.Apply(x => x.SessionsFolder = null); rebuild(); }, Loc.L("Wieder den Standardordner verwenden", "Use the default folder again"), "Link");
            std.Margin = new Thickness(0, 0, 8, 0); std.VerticalAlignment = VerticalAlignment.Center; buttons.Children.Insert(0, std);
        }
        FrameworkElement? synced = null;
        if (AppPaths.LooksSynced(root))
        {
            var t = U.Text(Loc.L("Der Ordner wird synchronisiert – Aufnahmen können dadurch Unbeteiligten zugänglich werden.", "This folder is synced – recordings may become accessible to others."), Theme.FsHint, fg: Theme.Warn);
            t.Margin = new Thickness(18, 10, 18, 12); synced = t;
        }
        return U.Col(
            SettingsUi.Group(SettingsUi.Row(Loc.L("Schutzstufe bei Eingaben", "Protection level for input"), Loc.L("Maskiertes steht nie im Klartext in der Aufnahme.", "Masked input is never stored in plain text."), level)),
            SettingsUi.Group(SettingsUi.Wide(U.Col(U.Text(Loc.L("Ausgeschlossene Programme", "Excluded programs")),
                U.Hint(Loc.L("Von diesen Programmen wird nichts aufgezeichnet; in den Bildern sind sie geschwärzt.", "Nothing is recorded from these programs; they are blacked out in the images."), new Thickness(0, 2, 0, 12)), excluded))),
            SettingsUi.Group(SettingsUi.Row(Loc.L("Aufnahmeordner", "Recordings folder"), root + "\n" + Loc.L("Vorhandene Aufnahmen bleiben, wo sie sind.", "Existing recordings stay where they are."), buttons), synced));
    }

    static FrameworkElement Advanced(Window owner, AppSettings s, Action rebuild)
    {
        bool Source(string what) => SettingsUi.ConfirmWeaker(Loc.F("Künftig wird zusätzlich aufgezeichnet: {0}.\n\nDie Leiste zeigt das bei jeder Aufnahme; vor der Weitergabe ist eine Durchsicht nötig.", "From now on this is also recorded: {0}.\n\nThe bar shows this for every recording; a review is required before sharing.", what));
        FrameworkElement Developer()
        {
            EntryList? logs = null;
            var pick = U.Btn(Theme.IFolder, Loc.L("Datei wählen …", "Choose file …"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = Loc.L("Protokolldatei wählen", "Choose log file"), CheckFileExists = true };
                if (d.ShowDialog(owner) == true) logs!.Add(d.FileName);
            });
            logs = new EntryList(s.LogFiles, Loc.L("Protokolldateien", "Log files"), Loc.L("z. B. %LOCALAPPDATA%\\MeineApp\\logs\\*.log", "e.g. %LOCALAPPDATA%\\MyApp\\logs\\*.log"), Loc.L("Keine Protokolldatei.", "No log file."), t => t,
                e => Source(Loc.F("Protokolldatei {0}", "log file {0}", Path.GetFileName(e))), _ => true, list => SettingsUi.Apply(x => x.LogFiles = list), pick);
            return U.Col(
                SettingsUi.Wide(U.Hint(Loc.L("Hält fest, was das getestete Programm tat. Jede Quelle ist ab Werk aus, wird bei jedem Start in der Leiste gemeldet, ist in „Streng“ abgeschaltet und muss vor der Weitergabe durchgesehen werden.",
                    "Records what the program under test did. Every source is off by default, is reported in the bar at every start, is switched off in “strict” and must be reviewed before sharing."))),
                SettingsUi.Row(Loc.L("Fehlertexte der Ereignisanzeige", "Error texts from the event log"), Loc.L("Zum Beispiel Stacktraces von .NET-Programmen.", "For example stack traces of .NET programs."),
                    SettingsUi.Switch(s.EventLogText, on => { if (on && !Source(Loc.L("Fehlertexte der Ereignisanzeige", "event log error texts"))) return false; SettingsUi.Apply(x => x.EventLogText = on); return true; })),
                SettingsUi.Row(Loc.L("Inhalt der Zwischenablage", "Clipboard content"), Loc.L("Nur Text, gekürzt; nie aus ausgeschlossenen Programmen und Passwortmanagern.", "Text only, truncated; never from excluded programs and password managers."),
                    SettingsUi.Switch(s.ClipboardContent, on => { if (on && !Source(Loc.L("Inhalt der Zwischenablage", "clipboard content"))) return false; SettingsUi.Apply(x => x.ClipboardContent = on); return true; })),
                SettingsUi.Wide(U.Col(U.Text(Loc.L("Protokolldateien mitlesen", "Read log files along")),
                    U.Hint(Loc.L("Nur Zeilen, die während der Aufnahme dazukommen; nur lokale Festplatten, höchstens 5 Dateien. * und ? sind im Dateinamen erlaubt. Für eine einzelne Aufnahme: record --log Datei.",
                        "Only lines added while recording; local disks only, at most 5 files. * and ? are allowed in the file name. For a single recording: record --log file."), new Thickness(0, 2, 0, 12)), logs)));
        }

        var export = U.Btn(Theme.IExport, Loc.L("Exportieren …", "Export …"), () => SettingsExchangeDialogs.Export(owner), Loc.L("Einstellungen, Tastenkürzel, Vorlagen, Textbausteine und Ausschlussliste als Datei speichern", "Save settings, shortcuts, templates, snippets and the exclusion list as a file"));
        var import = U.Btn(Theme.IImport, Loc.L("Importieren …", "Import …"), () => { if (SettingsExchangeDialogs.Import(owner)) rebuild(); });
        export.Margin = new Thickness(0); import.Margin = new Thickness(8, 0, 0, 0);
        FrameworkElement? undo = !SettingsExchange.CanUndo(AppPaths.SettingsFile) ? null : SettingsUi.Row(Loc.L("Letzten Import zurücknehmen", "Undo last import"), Loc.L("Stellt den Stand vor dem letzten Import oder Zurücksetzen wieder her.", "Restores the state before the last import or reset."),
            U.Btn(Theme.IUndo, Loc.L("Wiederherstellen …", "Restore …"), () =>
            {
                if (Msg.Show(Loc.L("Einstellungen vor dem letzten Import oder Zurücksetzen wiederherstellen?", "Restore the settings from before the last import or reset?"), Title, MessageBoxButton.YesNo, MessageBoxImage.Question, yes: Loc.L("Wiederherstellen", "Restore"), no: Loc.L("Abbrechen", "Cancel")) != MessageBoxResult.Yes) return;
                if (SettingsExchange.UndoLastImport(AppPaths.SettingsFile)) rebuild();
            }));
        return U.Col(
            SettingsUi.Fold(Theme.IWrench, Loc.L("Für Entwickler: mehr mitlesen", "For developers: read more along"), Loc.L("Ereignisanzeige, Zwischenablage und Protokolldateien des getesteten Programms.", "Event log, clipboard and log files of the program under test."), Developer,
                open: s.EventLogText || s.ClipboardContent || s.LogFiles.Count > 0),
            SettingsUi.Group(
                SettingsUi.Row(Loc.L("Einstellungen mitnehmen", "Take your settings along"), Loc.L("Als Datei speichern und auf einem anderen Computer einlesen – ohne persönliche Angaben.", "Save as a file and load it on another computer – without personal details."), U.Row(export, import)),
                undo,
                SettingsUi.Row(Loc.L("Auf Auslieferungszustand zurücksetzen", "Reset to factory settings"), Loc.L("Aufnahmen, Aufnahmeordner und „Zuletzt“ bleiben erhalten.", "Recordings, recordings folder and “Recent” are kept."),
                    U.Btn(Loc.L("Zurücksetzen …", "Reset …"), () => { if (SettingsExchangeDialogs.Reset(owner)) rebuild(); }))),
            SettingsUi.Group(
                SettingsUi.Row(Loc.L("Kommandozeile", "Command line"), Loc.L("Legt „steprec.cmd“ neben das Programm: Skripte warten damit auf das Ende und bekommen den Exit-Code.", "Puts “steprec.cmd” next to the program: scripts then wait for the end and get the exit code."),
                    U.Btn(Theme.IKeyboard, Loc.L("Kurzbefehl anlegen", "Create shortcut"), CreateShim)),
                SettingsUi.Row(Loc.L("Diagnose-Paket", "Diagnostics package"), Loc.L("Protokoll und Systemangaben für eine Fehlermeldung, ohne Aufnahmen und getippte Texte.", "Log and system information for a bug report, without recordings and typed text."),
                    U.Btn(Theme.IWrench, Loc.L("Erstellen …", "Create …"), () => DiagnosticsDialog.Create(owner)))),
            U.Hint(AppPaths.Portable ? Loc.F("Portabler Modus – die Einstellungen liegen neben dem Programm: {0}", "Portable mode – the settings are stored next to the program: {0}", AppPaths.DataDir) : Loc.F("Die Einstellungen liegen in {0}", "The settings are stored in {0}", AppPaths.DataDir), new Thickness(2, 4, 0, 0)));
    }

    static void CreateShim()
    {
        try
        {
            string exe = Environment.ProcessPath ?? AppInfo.ExeName;
            string p = ConsoleShim.Write(Path.GetDirectoryName(exe)!, Path.GetFileName(exe));
            Msg.Show(Loc.F("Angelegt: {0}\n\nIn Eingabeaufforderung und PowerShell wartet „steprec …“ auf das Ende und gibt den Exit-Code weiter, z. B.:\nsteprec export latest --format md", "Created: {0}\n\nIn Command Prompt and PowerShell, \"steprec …\" waits for the end and passes on the exit code, e.g.:\nsteprec export latest --format md", p), Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { Msg.Show(Loc.L("Nicht angelegt\n\n", "Not created\n\n") + ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    /// <summary>Programme mit sichtbarem Fenster, alphabetisch, ohne dieses Programm und ohne schon ausgeschlossene.</summary>
    static List<string> RunningPrograms(IEnumerable<string> except)
    {
        var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var p in Process.GetProcesses())
            using (p)
                try { if (p.MainWindowHandle != 0 && p.Id != Environment.ProcessId) names.Add(p.ProcessName + ".exe"); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }   // beendet oder geschützt
        names.ExceptWith(except);
        return names.ToList();
    }
}
