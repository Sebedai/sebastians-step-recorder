using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StepRecorder.Capture;
using StepRecorder.Data;
using StepRecorder.Native;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Seite „Neue Aufnahme“: Zweck (bleibt wie beim letzten Mal), drei große Knöpfe, von denen jeder sofort startet, und die letzten
/// Aufnahmen. Was selten gebraucht wird – Bildschirm, Countdown, Ziel und Titel, Umfang der Aufzeichnung –, steht unter „Mehr Optionen“;
/// bei Support-Fällen und Fehlern rückt „Worum geht es?“ nach oben, weil es dort fast immer hilft.
/// </summary>
sealed partial class StartWindow
{
    static readonly string[] Ids = RecordingModes.All.Select(m => m.Id).ToArray();
    static readonly (string glyph, string name, string text)[] Modes =
    {
        (Theme.IDoc, Loc.L("Anleitung", "Guide"), Loc.L("Nur, was Menschen zum Nachmachen brauchen. Danach öffnet sich der Editor.", "Only what people need to follow along. The editor opens afterwards.")),
        (Theme.IWrench, Loc.L("Support-Fall", "Support case"), Loc.L("Alle Eingaben, damit der Helpdesk den Fehler nachvollziehen kann. Danach entsteht ein ZIP zum Weitergeben.", "All input, so the help desk can retrace the problem. Afterwards you get a ZIP to pass on.")),
        (Theme.IRobot, Loc.L("KI-Spur", "AI trace"), Loc.L("So genau wie möglich, für KI-Assistenten und AutoHotkey. Danach folgt der Export als KI-Paket.", "As precise as possible, for AI assistants and AutoHotkey. The export as an AI package follows.")),
        (Theme.IError, Loc.L("Fehler nachstellen", "Reproduce bug"), Loc.L("Mit Abstürzen, Fehlertexten und Programmstand. Danach öffnet sich der Editor direkt am Fehler.", "With crashes, error texts and program version. The editor then opens right at the error.")),
        (Theme.ISettings, Loc.L("Eigene", "Custom"), Loc.L("Sie legen selbst fest, was aufgezeichnet wird.", "You decide what is recorded.")),
    };

    RadioButton[] _profiles = null!;
    readonly ComboBox _monitor = new(), _countdown = new();
    readonly TextBox _goal = Wide(Loc.L("z. B. Neuen Kontakt im Adressbuch anlegen", "e.g. Create a new contact in the address book")), _expected = Wide(Loc.L("z. B. Der Kontakt erscheint in der Liste", "e.g. The contact appears in the list")),
        _reference = Wide(Loc.L("z. B. Ticketnummer", "e.g. Ticket number")), _title = Wide(Loc.L("sonst automatisch aus der Aufnahme", "otherwise taken from the recording automatically"));
    readonly Grid _goalTop = TwoColumns(), _goalMore = TwoColumns();
    FrameworkElement[] _goalFields = null!;
    readonly TextBlock _modeText = new() { TextWrapping = TextWrapping.Wrap, FontSize = Theme.FsHint, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _meter = new() { Orientation = Orientation.Horizontal };
    readonly WrapPanel _chips = new();
    readonly UniformGrid _recent = new() { Margin = new Thickness(-6, 0, -6, 0) };
    readonly TextBlock _protection = new() { FontSize = Theme.FsCaption, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center };
    Button _recLink = null!, _allLink = null!, _lastRegionLink = null!, _moreBtn = null!;
    TextBlock _recentLabel = null!;
    Border _more = null!;

    int ProfileIndex => Math.Max(0, Array.FindIndex(_profiles, r => r.IsChecked == true));
    bool IsCustom => Ids[ProfileIndex] == "custom";

    static TextBox Wide(string placeholder) => new Wpf.Ui.Controls.TextBox { PlaceholderText = placeholder, ClearButtonEnabled = false, MaxLength = 2000 };

    static Grid TwoColumns()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return g;
    }

    FrameworkElement BuildNewPage()
    {
        var s = AppSettings.Load();

        // ---------- Zweck: eine schmale Zeile, darunter in einem Satz, was sie bewirkt ----------
        var (track, items) = U.Segmented("purpose", Math.Max(0, Array.IndexOf(Ids, s.LastProfile)), Modes.Select(m => ((string?)m.glyph, m.name)).ToArray());
        _profiles = items;
        for (int i = 0; i < items.Length; i++) { items[i].ToolTip = Modes[i].text; items[i].Checked += (_, _) => UpdateProfile(); }
        _recLink = U.Btn(null, Loc.L("Anpassen …", "Customize …"), CustomizeFromPreset, null, "Link");
        _recLink.Margin = new Thickness(4, 0, 0, 0); _recLink.VerticalAlignment = VerticalAlignment.Center;
        var line = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), Children = { _modeText, _recLink } };

        // Worum geht es? – oben nur bei Support-Fall, KI-Spur und Fehler, sonst unter „Mehr Optionen“
        _goalFields = new FrameworkElement[]
        {
            U.Field(Loc.L("Worum geht es?", "What is it about?"), _goal, margin: new Thickness(0, 0, 0, 12)), U.Field(Loc.L("Bezug", "Reference"), _reference, margin: new Thickness(0, 0, 0, 12)),
            U.Field(Loc.L("Erwartetes Ergebnis", "Expected result"), _expected, margin: new Thickness(0, 0, 0, 12)), U.Field(Loc.L("Titel der Aufnahme", "Recording title"), _title, margin: new Thickness(0, 0, 0, 12)),
        };
        _title.MaxLength = 200; _goalTop.Margin = new Thickness(0, 16, 0, 0);

        // ---------- Start: drei Knöpfe, jeder startet sofort ----------
        var full = StartTile(Theme.IMonitor, Loc.L("Ganzer Bildschirm", "Full screen"), Loc.L("Alles, was Sie zeigen", "Everything you show"), Loc.F("Aufnahme sofort starten ({0})", "Start recording right away ({0})", Loc.Keys("Enter")), true, () => Begin(ScopeMode.Screen));
        var app = StartTile(Theme.IApp, Loc.L("Ein Programm", "One program"), Loc.L("Danach das Fenster anklicken", "Then click its window"), Loc.L("Nur ein Programm aufnehmen, auch wenn andere Fenster davor liegen", "Record one program only, even if other windows are in front"), false, () => Begin(ScopeMode.App));
        var region = StartTile(Theme.ICrop, Loc.L("Ausschnitt", "Area"), Loc.L("Danach ein Rechteck aufziehen", "Then drag a rectangle"), Loc.L("Einen festen Ausschnitt des Bildschirms aufnehmen", "Record a fixed area of the screen"), false, () => Begin(ScopeMode.Region));
        var tiles = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 12, -6, 0), Children = { full, app, region } };

        // ---------- Mehr Optionen ----------
        _moreBtn = U.Btn(Theme.IDown, Loc.L("Mehr Optionen", "More options"), ToggleMore, Loc.L("Bildschirm, Countdown, Titel und Umfang der Aufzeichnung", "Screen, countdown, title and what is recorded"), "Ghost");
        _moreBtn.Margin = new Thickness(-8, 6, 0, 0);
        _lastRegionLink = U.Btn(Theme.ICrop, " ", BeginLastRegion, Loc.L("Den zuletzt gewählten Ausschnitt anpassen und aufnehmen – gestartet wird erst mit Eingabe", "Adjust and record the last selected area – recording starts only when you press Enter"), "Ghost");
        _lastRegionLink.Margin = new Thickness(0, 6, 0, 0);
        // ein einzelnes Bild braucht keine Aufnahme
        var shot = U.Btn(Theme.ICamera, Loc.L("Nur ein Bildschirmfoto", "Just a screenshot"), UiApp.Instance.QuickScreenshot,
            Loc.L("Einen Bereich fotografieren und im Editor beschriften, schwärzen und kopieren", "Capture an area, then annotate, redact and copy it in the editor") + (RecordingController.Key("screenshot") is { Length: > 0 } k ? Loc.F(" – jederzeit auch mit {0}", " – any time with {0}", k) : ""), "Ghost");
        shot.Margin = new Thickness(0, 6, 0, 0);
        _more = U.Card(BuildMore(s), new Thickness(20, 16, 20, 8), new Thickness(0, 6, 0, 0));
        _more.Visibility = Visibility.Collapsed;

        // ---------- Zuletzt ----------
        _allLink = U.Btn(null, Loc.L("Alle Aufnahmen", "All recordings"), () => ShowPage("sessions"), Loc.L("Alle Aufnahmen: suchen, exportieren, umbenennen, löschen (Strg+L)", "All recordings: search, export, rename, delete (Ctrl+L)"), "Link");
        _allLink.Margin = new Thickness(0, 0, -8, 0); _allLink.VerticalAlignment = VerticalAlignment.Bottom;
        _recentLabel = U.SectionLabel("", new Thickness(0)); _recentLabel.VerticalAlignment = VerticalAlignment.Center;
        var recentHead = U.LeftRight(_recentLabel, _allLink); recentHead.Margin = new Thickness(0, 28, 0, 8);

        var root = new StackPanel { Margin = new Thickness(32, 8, 32, 20), MaxWidth = 1040 };
        root.Children.Add(U.Heading(Loc.L("Neue Aufnahme", "New recording"), Theme.FsHero, new Thickness(0, 0, 0, 14)));
        root.Children.Add(track); root.Children.Add(line); root.Children.Add(_goalTop);
        root.Children.Add(tiles); root.Children.Add(new WrapPanel { Children = { _moreBtn, shot, _lastRegionLink } }); root.Children.Add(_more);
        root.Children.Add(recentHead); root.Children.Add(_recent); root.Children.Add(BuildFoot());

        // Schrift bleibt immer in voller Größe: reicht die Höhe nicht, scrollt die Seite; bei wenig Breite stehen die Knöpfe untereinander
        var scroll = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        scroll.SizeChanged += (_, e) =>
        {
            double w = e.NewSize.Width - root.Margin.Left - root.Margin.Right;
            tiles.Columns = w < 560 ? 1 : 3; _recent.Columns = w < 560 ? 2 : 4;
        };
        tiles.Columns = 3; _recent.Columns = 4;
        Anim.Appear(root, 0, 4, 220);
        return scroll;
    }

    /// <summary>Großer Startknopf: Symbol, Name und was nach dem Klick passiert.</summary>
    static Button StartTile(string glyph, string title, string text, string tip, bool primary, Action click)
    {
        var icon = U.Icon(glyph, 26); icon.HorizontalAlignment = HorizontalAlignment.Left;
        var sub = U.Text(text, Theme.FsHint, margin: new Thickness(0, 2, 0, 0)); sub.Opacity = 0.85;
        var b = U.Make(primary ? "Primary" : null);
        b.Content = U.Col(icon, U.Text(title, Theme.FsSub, true, margin: new Thickness(0, 14, 0, 0)), sub);
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left;
        b.VerticalAlignment = VerticalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Center;
        b.Margin = new Thickness(6, 0, 6, 8); b.Padding = new Thickness(20, 18, 20, 18);
        if (b is Wpf.Ui.Controls.Button w) w.CornerRadius = new CornerRadius(Theme.RCard);
        b.ToolTip = tip; b.Named(title, tip);
        b.Click += (_, _) => { try { click(); } catch (Exception ex) { UiApp.ShowError(ex); } };
        return b;
    }

    FrameworkElement BuildMore(AppSettings s)
    {
        _monitor.Items.Add(Loc.L("Der, auf dem gerade gearbeitet wird", "The one you are working on")); _monitor.Items.Add(Loc.L("Alle", "All"));
        var monitors = ScreenGrabber.GetMonitors();
        foreach (var m in monitors)
            _monitor.Items.Add(m.Primary
                ? Loc.F("Bildschirm {0} · {1} × {2} · Hauptbildschirm", "Screen {0} · {1} × {2} · primary", m.Index + 1, m.Bounds.Width, m.Bounds.Height)
                : Loc.F("Bildschirm {0} · {1} × {2}", "Screen {0} · {1} × {2}", m.Index + 1, m.Bounds.Width, m.Bounds.Height));
        _monitor.SelectedIndex = 0;
        foreach (var t in new[] { Loc.L("aus – sofort starten", "off – start right away"), Loc.L("3 Sekunden", "3 seconds"), Loc.L("5 Sekunden", "5 seconds") }) _countdown.Items.Add(t);
        _countdown.SelectedIndex = s.Countdown >= 5 ? 2 : s.Countdown >= 3 ? 1 : 0;
        _countdown.SelectionChanged += (_, _) => { var x = AppSettings.Load(); int v = _countdown.SelectedIndex switch { 1 => 3, 2 => 5, _ => 0 }; if (x.Countdown != v) { x.Countdown = v; x.Save(); } };

        var basics = TwoColumns();
        void Put(FrameworkElement e, int col) { Grid.SetColumn(e, col); basics.Children.Add(e); }
        Put(U.Field(Loc.L("Countdown vor dem Start", "Countdown before start"), _countdown, margin: new Thickness(0, 0, 0, 12)), 0);
        // ein einziger Bildschirm: nichts zu wählen
        if (monitors.Count > 1) Put(U.Field(Loc.L("Bildschirm bei „Ganzer Bildschirm“", "Screen for “Full screen”"), _monitor, margin: new Thickness(0, 0, 0, 12)), 2);

        _meter.ToolTip = Loc.L("Detailgrad: wie genau aufgezeichnet wird", "Level of detail: how precisely input is recorded");
        _chips.ToolTip = DetailPresets.BaseRule() + Loc.L(" Passwortfelder werden immer maskiert.", " Password fields are always masked.");
        var detail = U.Field(Loc.L("Das wird aufgezeichnet", "This is recorded"), U.Col(_meter, _chips), margin: new Thickness(0, 0, 0, 8));
        return U.Col(basics, _goalMore, detail);
    }

    void ToggleMore()
    {
        bool open = _more.Visibility != Visibility.Visible;
        _more.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        U.Relabel(_moreBtn, open ? Theme.IUp : Theme.IDown, open ? Loc.L("Weniger Optionen", "Fewer options") : Loc.L("Mehr Optionen", "More options"));
    }

    /// <summary>Fuß: Schutz, Taste zum Beenden, belegte Kürzel und bei Bedarf eine neue Version.</summary>
    FrameworkElement BuildFoot()
    {
        var foot = new DockPanel { Margin = new Thickness(0, 20, 0, 0) };
        var update = U.Btn(Theme.IGlobe, Loc.L("Neue Version verfügbar", "New version available"), UpdateCheck.OpenReleases, Loc.L("Release-Seite öffnen", "Open release page"), "Link");
        update.Visibility = Visibility.Collapsed; update.Margin = new Thickness(0, -4, -8, -4);
        DockPanel.SetDock(update, Dock.Right); foot.Children.Add(update);
        if (UpdateCheck.Available && AppSettings.Load().CheckUpdates)
            Loaded += async (_, _) =>
            {
                var r = await UpdateCheck.CheckAsync();
                if (r.Newer) { U.Relabel(update, Theme.IGlobe, Loc.F("Version {0} verfügbar", "Version {0} available", r.Latest)); update.Visibility = Visibility.Visible; }
            };
        var shield = U.Icon(Theme.IShield, 14, Theme.Muted); shield.Margin = new Thickness(0, 0, 8, 0);
        var left = new WrapPanel { Children = { U.Row(shield, _protection) } };
        if (UiApp.Instance.HotkeyFailures.Count > 0)
        {
            var taken = U.Btn(Theme.IWarn, Loc.F("Tastenkürzel belegt: {0}", "Shortcuts taken: {0}", string.Join(", ", UiApp.Instance.HotkeyFailures)), () => ShowPage("settings/keys"), Loc.L("Ein anderes Programm benutzt diese Tasten – hier andere wählen", "Another program uses these keys – choose different ones here"), "Link");
            taken.Margin = new Thickness(8, -4, 0, -4); taken.Foreground = Theme.Warn;
            left.Children.Add(taken);
        }
        foot.Children.Add(left);
        return foot;
    }

    // =====================================================================================
    // Zustand der Seite
    // =====================================================================================

    /// <summary>Alles, was von Einstellungen, Zweck und vorhandenen Aufnahmen abhängt.</summary>
    void RefreshNewPage() { UpdateProfile(); FillRecent(); UpdateLastRegionLink(); }

    /// <summary>Satz, Verweis und Umfang zum gewählten Zweck.</summary>
    void UpdateProfile()
    {
        if (_profiles == null || _recLink == null) return;
        int i = ProfileIndex;
        _modeText.Text = Modes[i].text;
        _recLink.Content = IsCustom ? Loc.L("Einstellen …", "Set up …") : Loc.L("Anpassen …", "Customize …");
        _recLink.ToolTip = IsCustom ? Loc.L("Eingabearten, Zusatzbilder, Programmkontext und „nach dem Stopp“ festlegen", "Set input types, extra images, program context and “after stopping”")
            : Loc.L("Diesen Umfang als „Eigene“ übernehmen und ändern", "Take this as “Custom” and change it");
        if (IsCustom)
        {
            var st = AppSettings.Load();
            var off = RecordingOptions.Channels.Where(c => !st.Records(c.key)).Select(c => c.key).ToList();
            Meter(_meter, DetailPresets.BarsFor(off, st.ChangeFrames, st.CustomAppContext), Loc.L("Eigene", "Custom"));
            DetailChips(_chips, off, st.ChangeFrames, st.CustomAppContext);
        }
        else
        {
            var p = DetailPresets.For(Ids[i])!;
            Meter(_meter, p.Bars, DetailPresets.LevelName(p.Level));
            DetailChips(_chips, p.Off, p.ChangeFrames, p.AppContext);
        }
        ArrangeGoal(RecordingModes.All[i].ShowGoalFields && !IsCustom);
        string stop = RecordingController.Key("stop");
        _protection.Text = (AppSettings.Load().PrivacyLevel == "strict" ? Loc.L("Schutz: streng", "Protection: strict") : Loc.L("Passwortfelder werden maskiert", "Password fields are masked"))
            + (stop.Length > 0 ? Loc.F(" · {0} beendet jede Aufnahme", " · {0} stops any recording", stop) : "");
    }

    /// <summary>Angaben zur Aufnahme: „Worum geht es?“ und „Bezug“ oben, wenn sie zum Zweck gehören, sonst alle vier unter „Mehr Optionen“.</summary>
    void ArrangeGoal(bool top)
    {
        foreach (var f in _goalFields) (f.Parent as Grid)?.Children.Remove(f);
        void Put(Grid g, int field, int row, int col) { var f = _goalFields[field]; Grid.SetRow(f, row); Grid.SetColumn(f, col); g.Children.Add(f); }
        if (top) { Put(_goalTop, 0, 0, 0); Put(_goalTop, 1, 0, 2); Put(_goalMore, 2, 0, 0); Put(_goalMore, 3, 0, 2); }
        else { Put(_goalMore, 0, 0, 0); Put(_goalMore, 3, 0, 2); Put(_goalMore, 2, 1, 0); Put(_goalMore, 1, 1, 2); }
        _goalTop.Visibility = top ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>„Anpassen …“ bei einem festen Zweck: Umfang in „Eigene“ übernehmen; bei „Eigene“: Einstellungen öffnen.</summary>
    void CustomizeFromPreset()
    {
        if (IsCustom) { ShowCustomDialog(); return; }
        var p = DetailPresets.For(Ids[ProfileIndex])!;
        var x = AppSettings.Load();
        x.Record = RecordingOptions.Channels.ToDictionary(c => c.key, c => !p.Off.Contains(c.key));
        x.ChangeFrames = p.ChangeFrames; x.CustomAppContext = p.AppContext;
        x.CustomAfterStop = RecordingModes.All[ProfileIndex].AfterStop is "viewerError" ? "viewer" : RecordingModes.All[ProfileIndex].AfterStop;
        x.Save();
        _profiles[Array.IndexOf(Ids, "custom")].IsChecked = true;
        ShowCustomDialog();
    }

    /// <summary>Die letzten vier Aufnahmen als Bilder (Rechtsklick: weitere Aktionen); ohne Aufnahmen „So geht es“.</summary>
    void FillRecent()
    {
        _recent.Children.Clear();
        var list = AppSettings.Load().RecentSessions.Where(Session.LooksLikeSession).Take(4).ToList();
        _allLink.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _recentLabel.Text = list.Count > 0 ? Loc.L("Zuletzt", "Recent") : Loc.L("So geht es", "How it works");
        if (list.Count == 0)
        {
            string stop = RecordingController.Key("stop");
            int n = 0;
            foreach (var (head, text) in new[]
            {
                (Loc.L("Starten", "Start"), Loc.L("Ein Klick auf „Ganzer Bildschirm“ genügt.", "One click on “Full screen” is enough.")),
                (Loc.L("Vorführen", "Demonstrate"), Loc.L("Arbeiten Sie wie immer. Jeder Klick wird ein Schritt mit Bild.", "Work as usual. Every click becomes a step with an image.")),
                (Loc.L("Beenden", "Stop"), stop.Length > 0 ? Loc.F("Über die Leiste oder mit {0}.", "Via the bar or with {0}.", stop) : Loc.L("Über die Leiste am Bildschirmrand.", "Via the bar at the edge of the screen.")),
                (Loc.L("Weitergeben", "Share"), Loc.L("Als PDF, Word, HTML oder per Kopieren in eine E-Mail.", "As PDF, Word, HTML or copied into an e-mail.")),
            })
            {
                var card = U.Card(U.Col(U.Text($"{++n}", Theme.FsSub, true, Theme.AccentText), U.Text(head, Theme.FsBody, true, margin: new Thickness(0, 6, 0, 2)), U.Hint(text)), new Thickness(16, 14, 16, 16), new Thickness(6, 0, 6, 8));
                _recent.Children.Add(card);
            }
            return;
        }
        foreach (var p in list) _recent.Children.Add(RecentTile(p));
        // Raster bleibt vierspaltig, auch wenn es weniger sind
        while (_recent.Children.Count < 4) _recent.Children.Add(new Border());
    }

    FrameworkElement RecentTile(string path)
    {
        var info = SessionCatalog.Read(path);
        string Meta() => string.Join(" · ", RecordingActions.Facts(info, duration: false));
        var meta = U.Meta(Meta(), new Thickness(2, 2, 2, 0));
        var picture = new Border { Height = 112, CornerRadius = new CornerRadius(Theme.RSmall), Background = Theme.Surface2, Child = U.Icon(info.Archive ? Theme.ILock : Theme.IDoc, 22, Theme.Muted) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        Thumbs.LoadAsync(path, 320, src => { picture.Background = new ImageBrush(src) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }; picture.Child = null; Anim.Refresh(picture, 0, 320); });
        var title = new TextBlock { Text = info.Title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 8, 2, 0) };
        var b = new Button { Style = Theme.Style("RowButton"), Content = U.Col(picture, title, meta), ToolTip = info.Title + "\n" + path, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(6, 6, 6, 8) };
        b.Named(info.Title, meta.Text);
        // Schrittzahl der Anleitung (ohne Pausen und Ausgeblendetes) nachreichen, wenn sie noch niemand gezählt hat
        if (info.GuideSteps == null && !info.Archive && !info.Recording && info.State != "unreadable")
            Task.Run(() => SessionCatalog.Details(path)).ContinueWith(t => { if (t.Result is { } d) { info.GuideSteps = d.GuideSteps; meta.Text = Meta(); b.Named(info.Title, meta.Text); } }, CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.FromCurrentSynchronizationContext());
        b.Click += (_, _) => UiApp.Instance.OpenViewer(path);
        b.ContextMenu = new ContextMenu();
        b.ContextMenuOpening += (_, _) => { b.ContextMenu.Items.Clear(); foreach (var i in RecordingActions.Menu(this, new[] { info }, () => RefreshNewPage())) b.ContextMenu.Items.Add(i); U.MenuScope(b.ContextMenu); };
        return b;
    }

    // =====================================================================================
    // Bausteine
    // =====================================================================================

    /// <summary>Detailgrad als vier Balken plus Bezeichnung.</summary>
    static void Meter(StackPanel target, int bars, string label)
    {
        target.Children.Clear();
        for (int i = 0; i < 4; i++)
            target.Children.Add(new Border { Width = 16, Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, Background = i < bars ? Theme.Accent : Theme.Line });
        target.Children.Add(U.Text(label, Theme.FsHint, true, Theme.Fg, new Thickness(8, 0, 0, 1)));
    }

    /// <summary>Was wird aufgezeichnet – schlichte Angaben mit Haken (Einzelheiten im Tooltip).</summary>
    static void DetailChips(WrapPanel target, ICollection<string> off, string changeFrames, bool appContext)
    {
        target.Children.Clear();
        bool On(params string[] keys) => keys.Any(k => !off.Contains(k));
        void C(string text, bool on, string tip)
        {
            var c = on ? U.Chip(text, Brushes.Transparent, Theme.Fg2, Theme.ICheck) : U.Chip(text, Brushes.Transparent, Theme.Muted);
            c.Margin = new Thickness(0, 2, 16, 2); c.ToolTip = tip;
            target.Children.Add(c);
        }
        C(Loc.L("Klicks", "Clicks"), On("clicks", "wheel"), Loc.L("Mausklicks mit Bild und angeklicktem Element, Scrollen", "Mouse clicks with image and clicked element, scrolling"));
        C(On("typing", "hotkeys", "keys") ? Loc.L("Tastatur", "Keyboard") : Loc.L("ohne Tastatur", "no keyboard"), On("typing", "hotkeys", "keys"), Loc.L("Getippter Text, Tastenkombinationen und Einzeltasten (Passwortfelder immer maskiert)", "Typed text, key combinations and single keys (password fields always masked)"));
        C(On("moves") ? Loc.L("Mauswege", "Mouse paths") : Loc.L("ohne Mauswege", "no mouse paths"), On("moves"), Loc.L("Mausbewegungen und Verweilen über Elementen – nützlich für KI und Fehlersuche", "Mouse movements and hovering over elements – useful for AI and troubleshooting"));
        C(Loc.L("Zusatzbilder: ", "Extra images: ") + char.ToLower(DetailPresets.ChangeFramesName(changeFrames)[0]) + DetailPresets.ChangeFramesName(changeFrames)[1..], true, DetailPresets.ChangeFramesRule(changeFrames) + "\n" + DetailPresets.BaseRule());
        C(appContext ? Loc.L("Programmkontext erweitert", "Extended program context") : Loc.L("Programmkontext Basis", "Basic program context"), true, appContext
            ? Loc.L("Zusätzlich Menüpfade, Listen, Explorer-Ordner, Browser-Adresse, Office-Dokument, Statusleiste – für AutoHotkey und KI", "Also menu paths, lists, Explorer folder, browser address, Office document, status bar – for AutoHotkey and AI")
            : Loc.L("Fenster und angeklicktes Element – reicht für Anleitungen", "Window and clicked element – enough for guides"));
    }

    /// <summary>Inhalt „Eigener Detailgrad“: jede Änderung wird sofort gespeichert.</summary>
    FrameworkElement BuildCustomContent()
    {
        var d = CustomModeChoice.Draft.From(AppSettings.Load());
        // frisch laden: nur die vier Angaben übernehmen, alles andere bleibt, wie es gespeichert ist
        void Save() { SettingsUi.Apply(d.ApplyTo); UpdateProfile(); }
        return U.Col(U.Hint(Loc.L("Wird gespeichert und gilt für den Zweck „Eigene“. Ausgeschaltetes wird gar nicht erst aufgezeichnet.", "Saved and applied to the purpose “Custom”. Anything switched off is not recorded at all."), new Thickness(0, 0, 0, 14)),
                     CustomModeChoice.Build(d, Save));
    }

    void ShowCustomDialog()
    {
        var w = new DialogWindow { Title = Loc.L("Eigener Detailgrad", "Custom level of detail"), Width = Math.Min(820, Theme.ActiveWorkArea().Width - 40), SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        Theme.Prepare(w, Theme.Surface);
        U.Dialog(w, Loc.L("Eigener Detailgrad", "Custom level of detail"), BuildCustomContent(), U.Primary(Loc.L("Fertig", "Done"), () => w.Close()));
        w.ShowDialog();
        UpdateProfile();
    }

    // =====================================================================================
    // Starten
    // =====================================================================================

    RecordingOptions BuildOptions(ScopeMode scope)
    {
        var o = UiApp.OptionsFromSettings(scope);
        UiApp.ApplyProfile(o, Ids[ProfileIndex]);
        o.Scope = scope;
        o.Monitors = _monitor.SelectedIndex switch { 0 => "active", 1 => "all", var i => "M" + (i - 1) };
        o.GoalDescription = _goal.Text; o.GoalExpected = _expected.Text; o.GoalReference = _reference.Text;
        o.Title = _title.Text.Trim();
        var s = AppSettings.Load(); s.LastProfile = o.ProfileId; s.Save();
        return o;
    }

    /// <summary>„Letzter Ausschnitt · B × H“ – nur, wenn der gemerkte Bereich auf den heutigen Monitoren noch passt.</summary>
    void UpdateLastRegionLink()
    {
        var (r, fit) = RegionMemory.Resolve(AppState.Load().LastRegion, ScreenGrabber.GetMonitors());
        _lastRegionLink.Visibility = r == null ? Visibility.Collapsed : Visibility.Visible;
        if (r is { } rr) U.Relabel(_lastRegionLink, Theme.ICrop, Loc.F("Letzter Ausschnitt · {0} × {1}", "Last area · {0} × {1}", rr.Width, rr.Height) + (fit == RegionFit.Clamped ? Loc.L(" (angepasst)", " (adjusted)") : ""));
    }

    void BeginLastRegion()
    {
        var (r, _) = RegionMemory.Resolve(AppState.Load().LastRegion, ScreenGrabber.GetMonitors());
        Begin(ScopeMode.Region, r);
    }

    void Begin(ScopeMode scope, System.Drawing.Rectangle? preset = null)
    {
        var o = BuildOptions(scope);
        if (scope == ScopeMode.App)
        {
            Hide();
            var pick = WindowPicker.Pick();
            if (pick == null) { Show(); return; }
            o.AppProcess = pick.Value.process; o.AppPid = (int)pick.Value.pid; o.AppWindow = 0;
        }
        else if (scope == ScopeMode.Region)
        {
            Hide();
            var r = RegionPicker.Pick(preset);
            if (r == null) { Show(); return; }
            o.Region = r;
        }
        foreach (var t in new[] { _goal, _expected, _reference, _title }) t.Clear();
        UiApp.Instance.StartRecording(o);
    }

    public void ShowSupport()
    {
        var r = Msg.Show(Loc.F("Problem aufnehmen\n\n1. Aufnahme starten und das Problem vorführen.\n2. Fehlerstelle mit {0} markieren, mit {1} beenden.\n3. Eingaben durchsehen und das ZIP erstellen.\n\nDas Programm versendet nichts – Sie geben das ZIP selbst weiter. Aufnahme jetzt starten?",
                "Record a problem\n\n1. Start recording and demonstrate the problem.\n2. Mark the error with {0}, stop with {1}.\n3. Review the input and create the ZIP.\n\nThe program sends nothing – you pass the ZIP on yourself. Start recording now?", RecordingController.Key("markerError"), RecordingController.Key("stop")),
            Loc.L("Support-Paket", "Support package"), MessageBoxButton.OKCancel, MessageBoxImage.Information);
        if (r != MessageBoxResult.OK) return;
        _profiles[1].IsChecked = true;
        Begin(ScopeMode.Screen);
    }
}
