using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Seite „Aufnahmen“: alle Aufnahmen nach Datum gegliedert, mit Vorschaubild (über die Leseschicht, also geschwärzt). Ein Suchfeld
/// findet Titel sofort und danach Inhalte; was sich mit einer Aufnahme tun lässt, erscheint erst mit der Auswahl oder per Rechtsklick
/// (<see cref="RecordingActions"/>).
/// </summary>
sealed class LibraryPage : ContentControl
{
    /// <summary>Fenster, in dem die Seite steht (Besitzer für Dialoge).</summary>
    Window Win => Window.GetWindow(this) ?? Application.Current.MainWindow;

    /// <summary>Höchstens so viele Fundstellen je Aufnahme zeigen – der Rest steht im Editor.</summary>
    const int HitsPerRecording = 4;

    readonly string _root = AppPaths.DefaultSessionsFolder();
    readonly Action _newRecording;
    readonly ListBox _list = new() { SelectionMode = SelectionMode.Extended, BorderThickness = new Thickness(0) };
    readonly Wpf.Ui.Controls.TextBox _filter = new() { Icon = new Wpf.Ui.Controls.FontIcon { Glyph = Theme.ISearch, FontFamily = Theme.Icons, FontSize = 14 } };
    readonly ComboBox _sort = new() { MinWidth = 170, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _count = new() { FontSize = Theme.FsHint, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock _chosen = new() { FontSize = Theme.FsHint, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    readonly ContentControl _empty = new() { Focusable = false, Visibility = Visibility.Collapsed };
    Button _rename = null!;
    FrameworkElement _filterRow = null!, _actionRow = null!;
    List<SessionInfo> _all = new();
    bool _scanned;
    CancellationTokenSource? _scanCts, _searchCts, _workCts;
    readonly Dictionary<string, BitmapSource?> _thumbs = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, SessionDetails?> _details = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, (Image img, WrapPanel chips, TextBlock meta, SessionInfo info, ListBoxItem item)> _rows = new(StringComparer.OrdinalIgnoreCase);
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(350) };

    static readonly (string id, Func<string> label)[] Sorts =
    {
        ("date", () => Loc.L("Neueste zuerst", "Newest first")), ("dateAsc", () => Loc.L("Älteste zuerst", "Oldest first")),
        ("title", () => Loc.L("Titel", "Title")), ("duration", () => Loc.L("Dauer", "Duration")), ("steps", () => Loc.L("Schritte", "Steps"))
    };

    string SortId => Sorts[Math.Max(0, _sort.SelectedIndex)].id;

    List<SessionInfo> Selected => _list.SelectedItems.OfType<ListBoxItem>().Select(i => i.Tag switch { SessionInfo s => s, (SessionInfo s, SearchHit) => s, _ => null }).Where(s => s != null).Distinct().ToList()!;

    /// <param name="newRecording">Wechselt zur Seite „Neue Aufnahme“ (Knopf der leeren Bibliothek).</param>
    public LibraryPage(Action newRecording)
    {
        _newRecording = newRecording;
        Focusable = false;
        Build();
        Loaded += (_, _) => { Win.Activated += OnActivated; Rescan(); _filter.Focus(); };
        Unloaded += (_, _) => { if (Application.Current is { } app) foreach (Window w in app.Windows) w.Activated -= OnActivated; _debounce.Stop(); _scanCts?.Cancel(); _searchCts?.Cancel(); _workCts?.Cancel(); };
        PreviewKeyDown += OnKey;
        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
            foreach (var f in files)
            {
                if (File.Exists(f) && f.EndsWith(".steprec", StringComparison.OrdinalIgnoreCase)) _ = SessionImport.Unpack(Win, f, Rescan);
                else if (Session.LooksLikeSession(f)) UiApp.Instance.OpenViewer(f);
            }
        };
    }

    void Build()
    {
        // Kopf
        var head = U.Heading(Loc.L("Aufnahmen", "Recordings"), Theme.FsHero, new Thickness(0)); head.VerticalAlignment = VerticalAlignment.Center;
        var import = U.Btn(Theme.IImport, Loc.L("Importieren …", "Import …"), Import, Loc.L("Eine .steprec-Datei, die Sie bekommen haben, in die Bibliothek übernehmen – oder einfach hierher ziehen", "Add a .steprec file you received to the library – or just drop it here"), "Ghost");
        var folder = U.Btn(Theme.IFolder, null, () => { Directory.CreateDirectory(_root); Shell.Reveal(_root); }, Loc.F("Aufnahmeordner öffnen: {0}", "Open recordings folder: {0}", _root), "Ghost");
        var top = U.LeftRight(head, U.Row(import, folder)); top.Margin = new Thickness(32, 8, 28, 12);

        // Suche über die ganze Breite, daneben die Reihenfolge
        _filter.PlaceholderText = Loc.L("In Titeln und Inhalten suchen, z. B. ein Programm oder ein Knopf", "Search titles and contents, e.g. a program or a button");
        _filter.ClearButtonEnabled = true;
        _filter.ToolTip = Loc.L("Durchsucht Titel, Schritte, Fenster, Eingaben und Kommentare aller Aufnahmen (Strg+F). Geschwärztes und Ungeprüftes wird nie gefunden.",
                                "Searches titles, steps, windows, input and comments of all recordings (Ctrl+F). Redacted or unreviewed content is never found.");
        _filter.Named(Loc.L("Aufnahmen durchsuchen", "Search recordings"));
        _filter.TextChanged += (_, _) => Fill();
        _debounce.Tick += (_, _) => { _debounce.Stop(); SearchContents(SearchQuery.Parse(_filter.Text)); };
        foreach (var s in Sorts) _sort.Items.Add(s.label());
        _sort.Named(Loc.L("Reihenfolge", "Order"));
        _sort.SelectedIndex = Math.Max(0, Array.FindIndex(Sorts, s => s.id == AppState.Load().Library.Sort));
        _sort.SelectionChanged += (_, _) => { AppState.Update(st => st.Library.Sort = SortId); Fill(); };
        _sort.Margin = new Thickness(12, 0, 0, 0);
        var filterRow = new DockPanel { Margin = new Thickness(32, 0, 32, 8) };
        DockPanel.SetDock(_sort, Dock.Right); filterRow.Children.Add(_sort); filterRow.Children.Add(_filter);
        _filterRow = filterRow;

        // Zeile über der Liste: ohne Auswahl die Anzahl, mit Auswahl die Aktionen – gleiche Höhe, damit die Liste nicht springt
        Button A(string? glyph, string? text, Action a, string tip) { var b = U.Btn(glyph, text, a, tip, "Ghost"); b.Margin = new Thickness(0, 0, 2, 0); _actions.Children.Add(b); return b; }
        A(Theme.IOpen, Loc.L("Öffnen", "Open"), OpenSelected, Loc.F("Im Editor öffnen ({0} oder Doppelklick)", "Open in the editor ({0} or double-click)", Loc.Keys("Enter")));
        var export = U.Btn(null, null, () => { }, Loc.L("Ohne Umweg über den Editor als PDF, Word, HTML … speichern", "Save as PDF, Word, HTML … without opening the editor"), "Ghost");
        export.Content = U.MenuContent(Theme.IExport, Loc.L("Exportieren als", "Export as")); export.Margin = new Thickness(0, 0, 2, 0); export.Named(Loc.L("Exportieren als", "Export as"));
        export.Click += (_, _) => Popup(export, RecordingActions.ExportItems(Win, Selected, Rescan));
        _actions.Children.Add(export);
        _rename = A(Theme.IEdit, Loc.L("Umbenennen", "Rename"), RenameSelected, Loc.F("Titel ändern ({0})", "Change the title ({0})", Loc.Keys("F2")));
        A(Theme.IDelete, Loc.L("Löschen", "Delete"), DeleteSelected, Loc.F("In den Papierkorb verschieben ({0})", "Move to the recycle bin ({0})", Loc.Keys("Delete")));
        var more = A(Theme.IMore, null, () => { }, Loc.L("Weitere Aktionen (auch per Rechtsklick)", "More actions (also by right-click)"));
        more.Click += (_, _) => Popup(more, RecordingActions.Menu(Win, Selected, Rescan, keys: true));
        _actions.Children.Add(_chosen);
        _actionRow = new Grid { Height = 40, Margin = new Thickness(22, 0, 32, 4), Children = { _count, _actions } };
        _count.Margin = new Thickness(10, 0, 0, 0);

        _list.Background = Brushes.Transparent;
        _list.ItemContainerStyle = Theme.Style("StepItem");
        _list.Named(Loc.L("Aufnahmen", "Recordings"));
        _list.SelectionChanged += (_, _) => UpdateActions();
        _list.MouseDoubleClick += (_, e) => { if (ItemAt(e.OriginalSource) != null) OpenSelected(); };
        // Rechtsklick wählt die Aufnahme unter dem Zeiger, wenn sie nicht schon zur Auswahl gehört
        _list.PreviewMouseRightButtonDown += (_, e) => { if (ItemAt(e.OriginalSource) is { IsSelected: false, Tag: not null } i) { _list.UnselectAll(); i.IsSelected = true; i.Focus(); } };
        _list.ContextMenu = new ContextMenu();
        _list.ContextMenuOpening += (_, e) =>
        {
            var items = RecordingActions.Menu(Win, Selected, Rescan, keys: true);
            if (items.Count == 0) { e.Handled = true; return; }
            _list.ContextMenu.Items.Clear(); foreach (var i in items) _list.ContextMenu.Items.Add(i);
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);

        var root = new DockPanel();
        foreach (var part in new[] { top, _filterRow, _actionRow }) { DockPanel.SetDock(part, Dock.Top); root.Children.Add(part); }
        root.Children.Add(new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(12, 0, 12, 0), Child = new Grid { Children = { _list, _empty } } });
        Content = root;
        UpdateActions();
    }

    static void Popup(Button at, List<object> items)
    {
        var m = U.MenuScope(new ContextMenu { PlacementTarget = at, Placement = PlacementMode.Bottom });
        foreach (var i in items) m.Items.Add(i);
        if (m.Items.Count > 0) U.Open(m);
    }

    // =====================================================================================
    // Laden
    // =====================================================================================

    DateTime _lastScan;

    /// <summary>Zurück im Fenster: nachsehen, ob Aufnahmen dazugekommen oder verschwunden sind (höchstens alle paar Sekunden).</summary>
    void OnActivated(object? sender, EventArgs e) { if (DateTime.UtcNow - _lastScan > TimeSpan.FromSeconds(4)) Rescan(); }

    public void Rescan()
    {
        _scanCts?.Cancel();
        _lastScan = DateTime.UtcNow;
        var cts = _scanCts = new CancellationTokenSource();
        string root = _root;
        var recent = AppSettings.Load().RecentSessions.ToList();
        Task.Run(() => WithRecent(SessionCatalog.Scan(root, ct: cts.Token), recent), cts.Token).ContinueWith(t =>
        {
            if (cts.IsCancellationRequested || !IsLoaded) return;
            if (t.IsFaulted) { _count.Text = t.Exception?.InnerException?.Message ?? ""; return; }
            // nur neu aufbauen, wenn sich etwas geändert hat – sonst bleiben Auswahl und Bildlauf unberührt
            var before = _all.ToDictionary(s => s.Path, Mark, StringComparer.OrdinalIgnoreCase);
            bool same = _scanned && before.Count == t.Result.Count && t.Result.All(s => before.TryGetValue(s.Path, out var m) && m == Mark(s));
            foreach (var s in t.Result) if (!before.TryGetValue(s.Path, out var m) || m != Mark(s)) { _thumbs.Remove(s.Path); _details.Remove(s.Path); }
            _all = t.Result; _scanned = true;
            if (!same) Fill(); else foreach (var r in _rows.Values) FillChips(r.chips, r.info);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    static string Mark(SessionInfo s) => $"{s.Title}|{s.State}|{s.LastWriteUtc.Ticks}|{s.PrimarySteps}";
    static string Norm(string p) { try { return Path.GetFullPath(p).TrimEnd('\\', '/'); } catch { return p; } }

    /// <summary>Zuletzt geöffnete Aufnahmen aus anderen Ordnern dazunehmen – sonst fehlte hier, was „Zuletzt“ zeigt.</summary>
    internal static List<SessionInfo> WithRecent(List<SessionInfo> list, List<string> recent)
    {
        var known = list.Select(x => Norm(x.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var p in recent)
            if (Session.LooksLikeSession(p) && known.Add(Norm(p))) list.Add(SessionCatalog.Read(p));
        return list;
    }

    /// <summary>Liegt die Aufnahme außerhalb des Aufnahmeordners (nur über „zuletzt geöffnet“ bekannt)?</summary>
    bool Elsewhere(SessionInfo s) => !Norm(s.Path).StartsWith(Norm(_root) + "\\", StringComparison.OrdinalIgnoreCase);

    IEnumerable<SessionInfo> Sorted(IEnumerable<SessionInfo> list) => SortId switch
    {
        "dateAsc" => list.OrderBy(x => x.StartUtc),
        "title" => list.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase),
        "duration" => list.OrderByDescending(x => x.DurationUs),
        "steps" => list.OrderByDescending(x => x.ShownSteps),
        _ => list.OrderByDescending(x => x.StartUtc)
    };

    // =====================================================================================
    // Liste
    // =====================================================================================

    void Fill()
    {
        var keep = Selected.Select(s => s.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _debounce.Stop(); _searchCts?.Cancel();
        _list.Items.Clear(); _rows.Clear();
        var q = SearchQuery.Parse(_filter.Text);
        bool any = _all.Count > 0;
        _filterRow.Visibility = _actionRow.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        ShowEmpty(any ? null : EmptyLibrary());
        var shown = Sorted(_all.Where(s => q.Matches(s.Title + " " + Path.GetFileName(s.Path)))).ToList();
        // nach Datum sortiert und ohne Suche: Heute, Gestern, Diese Woche …
        bool grouped = q.IsEmpty && SortId is "date" or "dateAsc" && shown.Count > 5;
        string? group = null; var now = DateTime.Now;
        foreach (var s in shown)
        {
            if (grouped && DateGroups.Name(s.StartUtc > DateTime.MinValue ? s.StartUtc.ToLocalTime() : default, now) is var g && g != group) { AddHead(g); group = g; }
            var item = AddRow(s);
            if (keep.Contains(s.Path)) item.IsSelected = true;
        }
        _count.Text = q.IsEmpty ? Loc.N(_all.Count, "1 Aufnahme", "{0} Aufnahmen", "1 recording", "{0} recordings") : TitleHits(shown.Count);
        // Titel stehen sofort da; Inhalte folgen, sobald kurz nicht getippt wird
        if (!q.IsEmpty && _filter.Text.Trim().Length >= 2) { _count.Text += " · " + Loc.L("Inhalte werden durchsucht …", "searching contents …"); _debounce.Start(); }
        LoadExtras(shown);
        UpdateActions();
    }

    static string TitleHits(int n) => n == 0 ? Loc.L("Kein Titel passt", "No title matches") : Loc.N(n, "1 passender Titel", "{0} passende Titel", "1 matching title", "{0} matching titles");

    void AddHead(string text)
        => _list.Items.Add(new ListBoxItem { Content = U.Text(text, Theme.FsHint, true, Theme.Muted), IsEnabled = false, Focusable = false, Padding = new Thickness(14, _list.Items.Count == 0 ? 10 : 18, 14, 4) });

    ListBoxItem AddRow(SessionInfo s)
    {
        var item = new ListBoxItem { Tag = s, Padding = new Thickness(14, 8, 14, 8) };
        item.Content = Row(s, item);
        System.Windows.Automation.AutomationProperties.SetName(item, s.Title);
        _list.Items.Add(item);
        return item;
    }

    FrameworkElement Row(SessionInfo s, ListBoxItem item)
    {
        var img = new Image { Stretch = Stretch.UniformToFill, Width = 96, Height = 60 };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        if (_thumbs.TryGetValue(s.Path, out var t)) img.Source = t;
        var box = new Border { Width = 98, Height = 62, CornerRadius = new CornerRadius(4), Background = Theme.Surface2, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), ClipToBounds = true, Margin = new Thickness(0, 0, 14, 0),
            Child = new Grid { Children = { U.Icon(s.Archive ? Theme.ILock : Theme.IDoc, 16, Theme.Muted), img } } };
        var chips = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 0, 0) };
        FillChips(chips, s);
        var title = new TextBlock { Text = s.Title, FontWeight = FontWeights.SemiBold, FontSize = Theme.FsBody, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Theme.Fg };
        var meta = new TextBlock { Text = MetaText(s), FontSize = Theme.FsCaption, Foreground = Theme.Muted, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        var col = U.Col(title, meta);
        col.VerticalAlignment = VerticalAlignment.Center;
        var g = new DockPanel { ToolTip = s.Path };
        DockPanel.SetDock(box, Dock.Left); DockPanel.SetDock(chips, Dock.Right);
        g.Children.Add(box); g.Children.Add(chips); g.Children.Add(col);
        _rows[s.Path] = (img, chips, meta, s, item);
        return g;
    }

    /// <summary>Zweite Zeile: wann, wie viele Schritte, wie lang, womit – und wo, wenn die Aufnahme nicht im Aufnahmeordner liegt (Pfad im Tooltip).</summary>
    string MetaText(SessionInfo s)
    {
        var meta = RecordingActions.Facts(s);
        if (StepRecorder.Capture.RecordingModes.Name(s.ProfileId) is { } mode) meta.Add(mode);
        if (Elsewhere(s)) meta.Add(Loc.F("im Ordner „{0}“", "in folder “{0}”", Path.GetFileName(Path.GetDirectoryName(s.Path.TrimEnd('\\', '/')) ?? s.Path)));
        return string.Join(" · ", meta);
    }

    /// <summary>Nur, was Aufmerksamkeit braucht: läuft noch, nicht lesbar, Durchsicht offen, gerade geöffnet.</summary>
    void FillChips(WrapPanel chips, SessionInfo s)
    {
        chips.Children.Clear();
        void Add(FrameworkElement c) { c.Margin = new Thickness(4, 2, 0, 2); chips.Children.Add(c); }
        if (s.Recording) Add(U.Chip(Loc.L("Aufnahme läuft", "Recording"), Theme.DangerSoft, Theme.Danger, Theme.IRecord));
        else if (s.State == "recovered") Add(U.Chip(Loc.L("nicht regulär beendet", "not stopped normally"), Theme.WarnSoft, Theme.Warn, Theme.IWarn));
        if (s.State == "unreadable") Add(U.Chip(Loc.L("nicht lesbar", "unreadable"), Theme.DangerSoft, Theme.Danger, Theme.IError));
        if (s.Archive) Add(U.Chip(Loc.L("nur lesen", "read-only"), Theme.Surface2, Theme.Muted, Theme.ILock));
        if (_details.TryGetValue(s.Path, out var d) && d is { Unreviewed: > 0 })
        {
            var c = U.Chip(Loc.N(d.Unreviewed, "1 Eingabe ansehen", "{0} Eingaben ansehen", "review 1 input", "review {0} inputs"), Theme.WarnSoft, Theme.Warn, Theme.IChecklist);
            c.Margin = new Thickness(0);
            // sagt, was zu tun ist – und tut es auf Klick
            var b = new Button { Style = Theme.Style("RowButton"), Content = c, Padding = new Thickness(0), MinHeight = 0, ToolTip = Loc.L("Auffällige Eingaben, zum Beispiel ein mögliches Passwort: vor dem Weitergeben kurz durchsehen", "Conspicuous input, such as a possible password: take a quick look before sharing") };
            b.Named(((c.Child as StackPanel)?.Children.OfType<TextBlock>().LastOrDefault())?.Text);
            b.Click += (_, _) => UiApp.Instance.OpenViewer(s.Path).ReviewThen(() => { });
            Add(b);
        }
        if (UiApp.Instance.IsOpenInViewer(s.Path)) Add(U.Chip(Loc.L("geöffnet", "open"), Theme.AccentSoft, Theme.AccentText, Theme.IEdit));
    }

    void ShowEmpty(FrameworkElement? content)
    {
        _empty.Content = content;
        _empty.Visibility = content != null ? Visibility.Visible : Visibility.Collapsed;
        _list.Visibility = content != null ? Visibility.Collapsed : Visibility.Visible;
    }

    FrameworkElement EmptyLibrary()
    {
        var icon = U.IconBadge(Theme.IRecord, 56, Theme.AccentSoft, Theme.AccentText); icon.HorizontalAlignment = HorizontalAlignment.Center;
        var head = U.Heading(Loc.L("Noch keine Aufnahmen", "No recordings yet"), Theme.FsTitle, new Thickness(0, 16, 0, 6)); head.TextAlignment = TextAlignment.Center;
        var text = U.Para(Loc.L("Jede Aufnahme wird automatisch auf diesem Computer gespeichert und erscheint dann hier.", "Every recording is saved on this computer automatically and then appears here."), fg: Theme.Muted, margin: new Thickness(0, 0, 0, 18));
        text.TextAlignment = TextAlignment.Center;
        var buttons = U.Row(U.Primary(Loc.L("Erste Aufnahme starten", "Start your first recording"), _newRecording, Theme.IRecord), U.Btn(Theme.IImport, Loc.L("Importieren …", "Import …"), Import, Loc.L("Eine .steprec-Datei übernehmen, die Sie bekommen haben", "Add a .steprec file you received")));
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        return new StackPanel { MaxWidth = 440, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 60), Children = { icon, head, text, buttons } };
    }

    /// <summary>Vorschaubilder und Durchsicht-Stand nacheinander im Hintergrund (sichtbare Reihenfolge).</summary>
    void LoadExtras(List<SessionInfo> shown)
    {
        _workCts?.Cancel();
        var cts = _workCts = new CancellationTokenSource();
        var todo = shown.Where(s => !s.Recording && s.State != "unreadable" && (!_thumbs.ContainsKey(s.Path) || !_details.ContainsKey(s.Path))).ToList();
        if (todo.Count == 0) return;
        var ui = TaskScheduler.FromCurrentSynchronizationContext();
        Task.Run(() =>
        {
            foreach (var s in todo)
            {
                if (cts.IsCancellationRequested) return;
                var src = Thumbs.Load(s.Path);
                var det = SessionCatalog.Details(s.Path);
                Task.Factory.StartNew(() =>
                {
                    if (cts.IsCancellationRequested) return;
                    _thumbs[s.Path] = src; _details[s.Path] = det;
                    if (_rows.TryGetValue(s.Path, out var row))
                    {
                        if (src != null) { row.img.Source = src; Anim.Refresh(row.img, 0, 260); }
                        if (det != null) { row.info.GuideSteps = det.GuideSteps; row.meta.Text = MetaText(row.info); }
                        FillChips(row.chips, row.info);
                    }
                }, CancellationToken.None, TaskCreationOptions.None, ui);
            }
        }, cts.Token);
    }

    // =====================================================================================
    // Suche in Inhalten
    // =====================================================================================

    /// <summary>
    /// Fundstellen in den Inhalten ergänzen: bei Aufnahmen, die schon wegen ihres Titels da stehen, direkt darunter, sonst mit einer
    /// eigenen Zeile am Ende. Treffer erscheinen laufend; jede weitere Eingabe bricht die Suche ab.
    /// </summary>
    void SearchContents(SearchQuery q)
    {
        if (q.IsEmpty) return;
        _searchCts?.Cancel();
        var cts = _searchCts = new CancellationTokenSource();
        var sessions = Sorted(_all).ToList();
        var byPath = sessions.GroupBy(s => s.Path).ToDictionary(g => g.Key, g => g.First());
        int titles = _rows.Count, hits = 0;
        var last = _rows.ToDictionary(r => r.Key, r => r.Value.item, StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var ui = TaskScheduler.FromCurrentSynchronizationContext();
        string lang = AppSettings.Load().Language;

        void Insert(string path, ListBoxItem item)
        {
            int at = _list.Items.IndexOf(last[path]);
            _list.Items.Insert(at < 0 ? _list.Items.Count : at + 1, item);
            last[path] = item;
        }
        void Hit(SearchHit hit)
        {
            if (cts.IsCancellationRequested) return;
            var info = byPath[hit.SessionPath];
            if (!last.ContainsKey(hit.SessionPath)) last[hit.SessionPath] = AddRow(info);
            int n = found[hit.SessionPath] = found.GetValueOrDefault(hit.SessionPath) + 1;
            hits++;
            _count.Text = Summary();
            if (n > HitsPerRecording + 1) { if (last[hit.SessionPath].Content is TextBlock more) more.Text = MoreHits(n); return; }
            if (n == HitsPerRecording + 1)
            {
                Insert(hit.SessionPath, new ListBoxItem { Content = new TextBlock { Text = MoreHits(n), FontSize = Theme.FsHint, Foreground = Theme.Muted }, Tag = (info, hit), Padding = new Thickness(126, 3, 14, 8) });
                return;
            }
            var tb = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = Theme.FsHint, Foreground = Theme.Fg2 };
            tb.Inlines.Add(new Run((hit.Entry.GuideNumber is { Length: > 0 } step ? Loc.F("Schritt {0}", "Step {0}", step) : ViewerWindow.ShortTime(Fmt.Time(hit.Entry.T, "de"))) + "   ") { Foreground = Theme.AccentText });
            AddSnippet(tb, hit.Snippet);
            var item = new ListBoxItem { Content = tb, Tag = (info, hit), Padding = new Thickness(126, 3, 14, 3), ToolTip = Loc.F("{0} – Doppelklick öffnet diese Stelle", "{0} – double-click opens this place", FieldName(hit.Entry.Field)) };
            Insert(hit.SessionPath, item);
        }
        static string MoreHits(int n) => Loc.F("… und {0} weitere – im Editor mit Strg+F", "… and {0} more – in the editor with Ctrl+F", n - HitsPerRecording);
        string Summary() => string.Join(" · ", new[]
        {
            titles > 0 ? TitleHits(titles) : null,
            hits > 0 ? Loc.F("{0} in den Inhalten von {1}", "{0} in the contents of {1}", Loc.N(hits, "1 Stelle", "{0} Stellen", "1 place", "{0} places"), Loc.N(found.Count, "1 Aufnahme", "{0} Aufnahmen", "1 recording", "{0} recordings")) : null
        }.OfType<string>());

        Task.Run(() => SessionSearch.SearchAll(sessions, q, hit => Task.Factory.StartNew(() => Hit(hit), CancellationToken.None, TaskCreationOptions.None, ui), lang, ct: cts.Token), cts.Token).ContinueWith(t =>
        {
            if (cts.IsCancellationRequested) return;
            if (t.IsFaulted) { _count.Text = t.Exception?.InnerException?.Message ?? ""; return; }
            _count.Text = Summary();
            if (titles == 0 && hits == 0) ShowEmpty(NothingFound());
            LoadExtras(_rows.Values.Select(r => r.info).ToList());
        }, ui);
    }

    FrameworkElement NothingFound()
    {
        var head = U.Heading(Loc.F("Nichts gefunden zu „{0}“", "Nothing found for “{0}”", _filter.Text.Trim()), Theme.FsSub, new Thickness(0, 0, 0, 6)); head.TextAlignment = TextAlignment.Center;
        var hint = U.Hint(Loc.L("Geschwärztes und Eingaben, die Sie noch nicht durchgesehen haben, werden nie gefunden.", "Redacted content and input you have not reviewed yet is never found.")); hint.TextAlignment = TextAlignment.Center;
        var clear = U.Btn(null, Loc.L("Suche löschen", "Clear search"), () => { _filter.Clear(); _filter.Focus(); }, null, "Link"); clear.HorizontalAlignment = HorizontalAlignment.Center; clear.Margin = new Thickness(0, 10, 0, 0);
        return new StackPanel { MaxWidth = 440, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 60), Children = { head, hint, clear } };
    }

    static void AddSnippet(TextBlock tb, string snippet)
    {
        int a = snippet.IndexOf('«'), b = snippet.IndexOf('»');
        if (a < 0 || b < a) { tb.Inlines.Add(new Run(snippet)); return; }
        tb.Inlines.Add(new Run(snippet[..a]));
        tb.Inlines.Add(new Run(snippet[(a + 1)..b]) { FontWeight = FontWeights.SemiBold, Foreground = Theme.Fg, Background = Theme.AccentSoft });
        tb.Inlines.Add(new Run(snippet[(b + 1)..]));
    }

    static string FieldName(string f) => f switch
    {
        "elements" => Loc.L("Bedienelement", "Element"), "windows" => Loc.L("Fenstertitel", "Window title"), "typed" => Loc.L("Eingabe", "Input"), "windowText" => Loc.L("Text im Fenster", "Text in the window"),
        "comments" => Loc.L("Kommentar", "Comment"), "markers" => Loc.L("Marker", "Marker"), _ => Loc.L("Schritttext", "Step text")
    };

    // =====================================================================================
    // Aktionen
    // =====================================================================================

    void UpdateActions()
    {
        var sel = Selected;
        _actions.Visibility = sel.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _count.Visibility = sel.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        _rename.Visibility = sel.Count == 1 && !sel[0].Archive && !sel[0].Recording ? Visibility.Visible : Visibility.Collapsed;
        _chosen.Text = sel.Count > 1 ? Loc.F("{0} ausgewählt", "{0} selected", sel.Count) : "";
    }

    static ListBoxItem? ItemAt(object src)
    {
        var d = src as DependencyObject;
        while (d != null && d is not ListBoxItem) d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as ListBoxItem;
    }

    void OpenSelected()
    {
        foreach (var item in _list.SelectedItems.OfType<ListBoxItem>().Take(5).ToList())
            switch (item.Tag)
            {
                case (SessionInfo s, SearchHit h): UiApp.Instance.OpenViewer(s.Path, h.Entry.Anchor, _filter.Text.Trim()); break;
                case SessionInfo s when s.State != "unreadable": UiApp.Instance.OpenViewer(s.Path); break;
            }
    }

    /// <summary>Nur für Entwickler-Schnappschüsse: Auswahl, Rechtsklick-Menü, Suche mit und ohne Treffer.</summary>
    internal void DevStates(Action save)
    {
        var rows = _list.Items.OfType<ListBoxItem>().Where(i => i.Tag is SessionInfo).ToList();
        if (rows.Count == 0) return;
        rows[0].IsSelected = true; save();
        foreach (var r in rows.Skip(1).Take(2)) r.IsSelected = true; save();
        _list.UnselectAll();
        foreach (var text in new[] { "Kontakt", "Urlaub", "xyzzy" }) { _filter.Text = text; System.Threading.Thread.Sleep(400); save(); System.Threading.Thread.Sleep(500); save(); }
        _filter.Clear();
    }

    void RenameSelected() { if (Selected is [var s]) RecordingActions.Rename(Win, s, Rescan); }
    void DeleteSelected() => RecordingActions.Delete(Win, Selected, Rescan);

    void Import()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.L("Aufnahme-Archiv (*.steprec)|*.steprec", "Recording archive (*.steprec)|*.steprec") };
        if (dlg.ShowDialog(Win) == true) _ = SessionImport.Unpack(Win, dlg.FileName, Rescan);
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        var m = Keyboard.Modifiers;
        bool inText = Keyboard.FocusedElement is TextBox, inList = Keyboard.FocusedElement is ListBoxItem or ListBox;
        switch (e.Key)
        {
            case Key.F when m is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift): _filter.Focus(); _filter.SelectAll(); break;
            case Key.F5: _scanned = false; Rescan(); break;
            case Key.Escape when _filter.Text.Length > 0: _filter.Clear(); break;
            case Key.Escape when _list.SelectedItems.Count > 0: _list.UnselectAll(); break;
            case Key.Enter when inList: OpenSelected(); break;
            // aus dem Suchfeld: genau eine Aufnahme übrig – gleich öffnen
            case Key.Enter when inText && _rows.Count == 1: _rows.Values.First().item.IsSelected = true; OpenSelected(); break;
            case Key.F2 when !inText: RenameSelected(); break;
            case Key.Delete when !inText: DeleteSelected(); break;
            case Key.Down when inText && _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.IsEnabled) is { } first: first.IsSelected = true; first.Focus(); break;
            default: return;
        }
        e.Handled = true;
    }
}
