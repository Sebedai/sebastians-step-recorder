using System.Text.Json.Nodes;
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
/// Schrittliste: Nummer wie in der fertigen Anleitung, Vorschaubild und Überschrift; was dort nicht steht, hat keine Nummer, und
/// Pausen der Aufnahme sind nur eine schmale Trennzeile. Zusätze stehen nur dort, wo sie etwas zu sagen haben; Ausblenden und das
/// Menü des Schritts erscheinen beim Zeigen. Ziehen sortiert um – auch mehrere ausgewählte Schritte zusammen.
/// </summary>
sealed partial class ViewerWindow
{
    /// <summary>Vorschaubild einer Zeile; in schmalen Fenstern kleiner, damit die Überschriften nicht mitten im Wort umbrechen.</summary>
    double ThumbW => Slim ? 72 : 88;
    double ThumbH => Slim ? 45 : 55;
    /// <summary>Breite, in der es gerechnet wird (für hohe Bildschirmauflösung doppelt).</summary>
    const int ThumbRender = 192;

    // Vorschaubilder (werden im Leerlauf nacheinander erzeugt)
    readonly Dictionary<string, BitmapSource?> _thumbs = new();
    readonly Dictionary<string, Image> _thumbTargets = new();
    readonly Queue<ViewStep> _thumbQueue = new();
    bool _thumbBusy;

    // Umsortieren per Ziehen
    sealed record StepDrag(ViewerWindow Owner, long[] Anchors);
    Point? _listDragFrom;
    ListBoxItem? _listDragItem, _pressedSelected;
    readonly Border _dropLine = new() { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Theme.Accent, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    (long anchor, bool after)? _dropAt;

    /// <summary>Breite der Nummernspalte – passend zur längsten Nummer („12“, „3.10“), damit die Bilder untereinander stehen.</summary>
    double _numberW = 22;
    /// <summary>Nummern, die die Liste gerade zeigt; ändern sie sich, ohne dass die Liste neu entsteht, werden die Zeilen nachgezogen.</summary>
    string _shownNumbers = "";

    string GuideNumbers() => string.Join(",", _view.All.Concat(_view.Manual).Select(s => _view.GuideNumber(s)));

    /// <summary>Während mehrere Einträge an- und abgewählt werden: erst am Ende einmal anzeigen.</summary>
    bool _selecting;

    FrameworkElement BuildListPane()
    {
        _list.SelectionMode = SelectionMode.Extended;
        _list.ItemContainerStyle = Theme.Style("StepItem");
        _list.Named(Loc.L("Schritte", "Steps"));
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Pixel);
        _list.SelectionChanged += (_, _) => { if (!_selecting) StepSelected(); };
        _list.MouseDoubleClick += (_, e) =>
        {
            if (ItemAt(e.OriginalSource) == null || OnButton(e.OriginalSource)) return;
            if (e.OriginalSource is Image) OpenLightbox(); else FocusInlineTitle();
        };
        _list.PreviewMouseRightButtonDown += (_, e) => { if (ItemAt(e.OriginalSource) is { IsSelected: false } it) SelectOnly(it); };
        _list.MouseRightButtonUp += (_, e) => { if (ItemAt(e.OriginalSource) != null) { StepMenu(); e.Handled = true; } };
        _list.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key != Key.Apps && !(key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) return;
            StepMenu(_list.SelectedItem as FrameworkElement ?? _list); e.Handled = true;
        };
        InstallStepDrag();

        var insert = U.Btn(Theme.IAdd, Loc.L("Einfügen", "Insert"), () => { }, Loc.L("Eigenen Schritt nach dem ausgewählten einfügen: Text, Bild oder Bildschirmfoto", "Insert your own step after the selected one: text, image or screenshot"), "Ghost");
        insert.Click += (_, _) => OpenMenu(insert, InsertItems(), PlacementMode.Top);
        insert.Margin = new Thickness(8, 0, 0, 0); insert.IsEnabled = !_view.Session.ReadOnly;
        var foot = new DockPanel { Margin = new Thickness(18, 4, 10, 8) };
        DockPanel.SetDock(insert, Dock.Right); foot.Children.Add(insert); foot.Children.Add(_listCount);

        var host = new Grid();
        host.Children.Add(_list); host.Children.Add(_listEmpty); host.Children.Add(_dropLine);
        var pane = new DockPanel { Background = Theme.Surface };
        var top = U.Col(BuildListTop(), BuildCoverEntry());
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
        pane.Children.Add(top); pane.Children.Add(foot); pane.Children.Add(host);
        return pane;
    }

    /// <summary>Auswahl geändert: Titelseite verlassen, Bild und Details des Schritts zeigen.</summary>
    void StepSelected()
    {
        if (_list.SelectedItems.Count > 0) LeaveCover();
        // frisch eingefügte Schritte mahnt die Liste erst an, wenn man sie verlassen hat
        if (_fresh.Count > 0 && (Sel is not { } now || !_fresh.Contains(now.Anchor))) { var left = _fresh.ToList(); _fresh.Clear(); left.ForEach(RefreshRow); }
        _selAnn = null; _variantOverride = null;
        ShowStep();
    }

    /// <summary>Genau diese Einträge auswählen – mit einer einzigen Aktualisierung.</summary>
    void SelectOnly(params ListBoxItem[] items)
    {
        _selecting = true;
        try { _list.UnselectAll(); foreach (var i in items) _list.SelectedItems.Add(i); }
        finally { _selecting = false; }
        StepSelected();
    }

    // =====================================================================================
    // Füllen
    // =====================================================================================

    void Fill(string? keepId = null)
    {
        string? was = Sel?.Id;
        var keep = keepId != null ? new HashSet<string> { keepId } : _list.SelectedItems.OfType<ListBoxItem>().Select(i => i.Tag).OfType<ViewStep>().Select(s => s.Id).ToHashSet();
        bool focused = _list.IsKeyboardFocusWithin;
        var scroll = FindChild<ScrollViewer>(_list);
        double offset = scroll?.VerticalOffset ?? 0;
        var query = SearchQuery.Parse(_search.Text);
        var warnings = StepWarnings();
        _selecting = true;
        try
        {
            _list.Items.Clear();
            _thumbTargets.Clear(); _thumbQueue.Clear();
            // Reihenfolge der Anleitung (umsortierte Schritte stehen dort, wo sie im Export erscheinen); ausgeblendete bleiben sichtbar
            var rows = WithInactive(_view.Effective(guide: false, importance: _withTrace ? "all" : "secondary", includeManual: true, ordered: true)).Where(s => StepSearch.Matches(s, query) && PassesFilter(s)).ToList();
            FitNumbers(rows);
            foreach (var s in rows) _list.Items.Add(Row(s, warnings));
            if (!_cover)
            {
                var items = _list.Items.OfType<ListBoxItem>().ToList();
                var again = items.Where(i => keep.Contains(((ViewStep)i.Tag).Id)).ToList();
                if (again.Count == 0 && (items.FirstOrDefault(i => ((ViewStep)i.Tag).Importance == "primary") ?? items.FirstOrDefault()) is { } first) again.Add(first);
                foreach (var i in again) _list.SelectedItems.Add(i);
            }
        }
        finally { _selecting = false; }
        if (Sel?.Id != was) { _variantOverride = null; _selAnn = null; }

        // Wie lang die Anleitung ist, steht unten im Fenster; hier zählt nur, was Suche oder Filter übrig lassen
        _listCount.Text = query.IsEmpty && !_onlyBookmarks && !_onlySlow && !_onlyUnreviewed ? "" : Loc.N(_list.Items.Count, "1 Treffer", "{0} Treffer", "1 match", "{0} matches");
        _shownNumbers = GuideNumbers();
        UpdateFilterChips(); UpdateListEmpty(query);
        if (_cover) ApplyCoverMode(); else ShowStep();
        UpdateStatus();
        UpdateQualityLink();
        UpdateHint();
        PumpThumbs();
        // Liste bleibt, wo sie war, der gewählte Schritt aber sichtbar; die Pfeiltasten gehen von ihm aus weiter
        var sel = _list.SelectedItem as ListBoxItem;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_closed) return;
            scroll?.ScrollToVerticalOffset(offset);
            if (sel != null) _list.ScrollIntoView(sel);
            if (focused && _list.SelectedItem is ListBoxItem it) it.Focus();
        });
    }

    Dictionary<long, QualityFinding> StepWarnings() => Findings().Where(f => f.Severity == "warning" && f.Anchor != null).GroupBy(f => f.Anchor!.Value).ToDictionary(g => g.Key, g => g.First());

    /// <summary>
    /// Speichern erzeugt alle Schritte neu. Bleiben die Zeilen stehen (Bild ersetzt, Text gespeichert), zeigen sie danach trotzdem auf
    /// den aktuellen Stand – sonst sähe man das neue Bild erst nach dem nächsten Aufbau der Liste.
    /// </summary>
    void SyncRows()
    {
        var now = new Dictionary<string, ViewStep>();
        foreach (var s in _view.AllWithInactive.Concat(_view.Manual)) now.TryAdd(s.Id, s);
        foreach (var it in _list.Items.OfType<ListBoxItem>()) if (it.Tag is ViewStep s && now.TryGetValue(s.Id, out var fresh)) it.Tag = fresh;
    }

    /// <summary>Nur eine Zeile neu zeichnen – Auswahl, Fokus und Bildlauf bleiben unberührt (Text beim Schreiben gespeichert).</summary>
    void RefreshRow(long anchor)
    {
        var item = _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag is ViewStep x && x.Anchor == anchor);
        var s = _view.All.Concat(_view.Manual).FirstOrDefault(x => x.Anchor == anchor);
        if (item != null && s != null) FillRow(item, s, StepWarnings());
    }

    /// <summary>Alle Zeilen neu zeichnen, ohne die Liste neu aufzubauen: Auswahl, Fokus, Details und Bildlauf bleiben (andere Nummern).</summary>
    void RefreshRows()
    {
        var items = _list.Items.OfType<ListBoxItem>().Where(i => i.Tag is ViewStep).ToList();
        var warnings = StepWarnings();
        _thumbTargets.Clear(); _thumbQueue.Clear();
        FitNumbers(items.Select(i => (ViewStep)i.Tag));
        foreach (var i in items) FillRow(i, (ViewStep)i.Tag, warnings);
        _shownNumbers = GuideNumbers();
        UpdateExtent();
        PumpThumbs();
    }

    void FitNumbers(IEnumerable<ViewStep> steps) => _numberW = Math.Max(22, 6.6 * steps.Select(s => (_view.GuideNumber(s) ?? "").Length).DefaultIfEmpty(0).Max());

    ListBoxItem Row(ViewStep s, Dictionary<long, QualityFinding> warnings)
    {
        var item = new ListBoxItem();
        FillRow(item, s, warnings);
        item.MouseEnter += (_, _) => ShowRowTools(item, true);
        item.MouseLeave += (_, _) => ShowRowTools(item, false);
        return item;
    }

    void FillRow(ListBoxItem item, ViewStep s, Dictionary<long, QualityFinding> warnings)
    {
        bool primary = s.Importance == "primary", gap = s.Kind == "gap", pause = SessionView.IsBreak(s);
        var merge = s.Manual ? null : _view.MergeOf(s.Anchor);
        bool dim = s.Hidden || s.Discarded || s.State != "active" || merge is { lead: false };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Kapitel als Zwischenüberschrift über dem ersten Schritt
        if (s.ChapterTitle != null)
        {
            var chapter = U.Text(s.ChapterTitle + (s.ChapterHidden ? "  ·  " + Loc.L("ausgeblendet", "hidden") : ""), s.ChapterLevel == 2 ? Theme.FsHint : Theme.FsBody, true, s.ChapterHidden ? Theme.Muted : Theme.Fg2, new Thickness(s.ChapterLevel == 2 ? 12 : 0, 2, 0, 8));
            chapter.TextWrapping = TextWrapping.NoWrap; chapter.TextTrimming = TextTrimming.CharacterEllipsis;
            chapter.ToolTip = Loc.F("Kapitelbeginn: {0}", "Chapter start: {0}", s.ChapterTitle);
            Grid.SetColumnSpan(chapter, 2); g.Children.Add(chapter);
        }

        if (pause) { var line = BreakLine(s); if (dim) line.Opacity = 0.6; Grid.SetRow(line, 1); Grid.SetColumnSpan(line, 2); g.Children.Add(line); }
        else StepCells(g, s, merge, warnings, primary, gap, dim);

        // Platz für die Knöpfe, die beim Zeigen erscheinen (muss das letzte Kind bleiben)
        var tools = new Border { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = pause ? VerticalAlignment.Center : VerticalAlignment.Bottom, Background = Theme.Raised, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RSmall), Margin = pause ? new Thickness(0, 0, -4, 0) : new Thickness(0, 0, -4, -4), Visibility = Visibility.Collapsed };
        Grid.SetRow(tools, 1); Grid.SetColumn(tools, 1); g.Children.Add(tools);

        item.Content = g; item.Tag = s;
        if (pause) item.Padding = new Thickness(10, 1, 10, 1); else item.ClearValue(Control.PaddingProperty);
        item.ToolTip = RowTip(s);
        item.Named(pause ? BreakText(s) : _view.StepName(s) + ": " + (s.AuthorTitle ?? s.Title) + (s.Hidden && !primary ? Loc.L(" (ausgeblendet)", " (hidden)") : "") + (s.Bookmarked ? Loc.L(" (Lesezeichen)", " (bookmarked)") : ""));
        if (item.IsMouseOver) ShowRowTools(item, true);
    }

    /// <summary>„Pause · 3 Min.“, „Privatmodus · 40 Sek.“, „Lücke: Absturz“.</summary>
    string BreakText(ViewStep s) => _view.StepName(s) + (s.TTo - s.TFrom >= 1_000_000 ? "  ·  " + Loc.Span(s.TTo - s.TFrom) : "");

    /// <summary>
    /// Unterbrechung der Aufnahme: nur eine schmale Trennzeile. Sie steht nicht in der Anleitung, zeigt aber, wo etwas fehlen könnte –
    /// auffällig nur, wenn die Unterbrechung nicht gewollt war.
    /// </summary>
    FrameworkElement BreakLine(ViewStep s)
    {
        var fg = SessionView.IsIntendedBreak(s) ? Theme.Muted : Theme.Warn;
        var g = new Grid { Height = 28 };
        g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
        foreach (int col in new[] { 0, 2 })
        {
            var rule = new Border { Height = 1, Background = Theme.Line, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(rule, col); g.Children.Add(rule);
        }
        var icon = U.Icon(KindIcon(s), 11, fg); icon.Margin = new Thickness(0, 1, 7, 0); icon.VerticalAlignment = VerticalAlignment.Center;
        var text = U.Text(BreakText(s), Theme.FsCaption, fg: fg); text.VerticalAlignment = VerticalAlignment.Center; text.TextWrapping = TextWrapping.NoWrap;
        var label = U.Row(icon, text); label.Margin = new Thickness(12, 0, 12, 0);
        Grid.SetColumn(label, 1); g.Children.Add(label);
        return g;
    }

    /// <summary>Nummer und Vorschaubild links, Überschrift mit Zusätzen rechts.</summary>
    void StepCells(Grid g, ViewStep s, (string id, bool lead, int count, int leadNumber, List<int> numbers)? merge, Dictionary<long, QualityFinding> warnings, bool primary, bool gap, bool dim)
    {
        var number = new TextBlock { Text = _view.GuideNumber(s) ?? "", FontSize = Theme.FsCaption, FontWeight = FontWeights.SemiBold, Foreground = Theme.Fg2, MinWidth = _numberW, Margin = new Thickness(0, 2, 6, 0) };
        FrameworkElement picture;
        if (gap) picture = new Border { Width = ThumbW + 2, Child = U.IconBadge(Theme.IWarn, 40, Theme.WarnSoft, Theme.Warn, 16) };
        else
        {
            var img = new Image { Stretch = Stretch.UniformToFill, Width = ThumbW, Height = ThumbH, Clip = new RectangleGeometry(new Rect(0, 0, ThumbW, ThumbH), Theme.RSmall - 1, Theme.RSmall - 1) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            var placeholder = U.Icon(KindIcon(s), 16, Theme.Muted); placeholder.IsHitTestVisible = false;
            var box = new Grid();
            box.Children.Add(new Border { Width = ThumbW + 2, Height = ThumbH + 2, CornerRadius = new CornerRadius(Theme.RSmall), Background = Theme.Surface2, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Child = img });
            box.Children.Add(placeholder);
            _thumbTargets[s.Id] = img;
            if (_thumbs.TryGetValue(s.Id, out var t)) img.Source = t; else _thumbQueue.Enqueue(s);
            placeholder.Visibility = img.Source != null ? Visibility.Collapsed : Visibility.Visible;
            picture = box;
        }
        if (dim) picture.Opacity = 0.45;
        var lead = U.Row(number, picture);
        lead.VerticalAlignment = VerticalAlignment.Top; lead.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetRow(lead, 1); g.Children.Add(lead);

        var head = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal, Foreground = dim ? Theme.Muted : s.Importance == "trace" ? Theme.Fg2 : Theme.Fg, FontStyle = gap ? FontStyles.Italic : FontStyles.Normal, MaxHeight = 3 * 19 + 1, LineHeight = 19, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextTrimming = TextTrimming.CharacterEllipsis };
        if (s.Bookmarked) head.Inlines.Add(new Run(Theme.IStarFill + " ") { FontFamily = Theme.Icons, FontSize = Theme.FsCaption, Foreground = Theme.Warn, BaselineAlignment = BaselineAlignment.Center });
        head.Inlines.Add(new Run(s.AuthorTitle ?? s.Title));
        var col = U.Col(head); col.VerticalAlignment = VerticalAlignment.Center;
        var chips = RowChips(s, merge, warnings);
        if (chips.Children.Count > 0) col.Children.Add(chips);
        Grid.SetRow(col, 1); Grid.SetColumn(col, 1); g.Children.Add(col);
    }

    /// <summary>Zusätze einer Zeile: nur was Aufmerksamkeit braucht oder den Schritt besonders macht. Alles andere steht im Tooltip.</summary>
    WrapPanel RowChips(ViewStep s, (string id, bool lead, int count, int leadNumber, List<int> numbers)? merge, Dictionary<long, QualityFinding> warnings)
    {
        var chips = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
        void Add(string text, bool warn, string? glyph, string? tip = null) { var c = U.Chip(text, warn ? Theme.WarnSoft : Theme.Surface2, warn ? Theme.Warn : Theme.Muted, glyph); c.ToolTip = tip; chips.Children.Add(c); }
        if (merge is { lead: true } ml) Add(Loc.F("{0} zusammengefasst", "{0} merged", ml.count), false, Theme.ICompare);
        else if (merge is { lead: false }) Add(_view.StepName(s), false, Theme.ICompare);
        if (s.Unreviewed) Add(Loc.L("ungeprüft", "unreviewed"), true, Theme.IWarn, Loc.L("Diese Eingabe könnte vertraulich sein", "This input may be confidential"));
        else if (warnings.TryGetValue(s.Anchor, out var f) && !_fresh.Contains(s.Anchor)) Add(Loc.L("prüfen", "check"), true, Theme.IWarn, f.Text(Loc.Lang));
        if (IsSlow(s)) Add(Timing.Ms(Timing.WaitMsOf(s.Json) ?? 0, Loc.Lang == "de"), true, Theme.IStopwatch, Timing.Of(s.Json) is { } t ? Loc.L("Reaktion der Anwendung: ", "Application response: ") + Timing.Text(t, Loc.Lang) : null);
        if (s.Hidden) Add(s.CleanupReason != null ? Loc.L("aufgeräumt", "cleaned up") : Loc.L("ausgeblendet", "hidden"), false, Theme.IHide, s.CleanupReason);
        if (s.Discarded) chips.Children.Add(U.Chip(Loc.L("verworfen", "discarded"), Theme.DangerSoft, Theme.Danger));
        SectionChips(s, chips);
        if (NotesOf(s).Count is int n and > 0) Add(n.ToString(), false, Theme.IComment, Loc.N(n, "1 Hinweis", "{0} Hinweise", "1 note", "{0} notes"));
        return chips;
    }

    /// <summary>Tooltip einer Zeile: ganze Überschrift, Art, Zeitpunkt und Reaktionszeit.</summary>
    static string RowTip(ViewStep s)
    {
        if (SessionView.IsBreak(s)) return Steps.TextTemplates.CauseText(s.Json.Obj("input")?.Str("cause") ?? "", Loc.Lang) + "\n" + Loc.L("Steht nicht in der Anleitung.", "Not part of the guide.");
        var parts = new List<string> { KindLabel(s.Kind) };
        if (!s.Manual) parts.Add(ShortTime(Fmt.Time(s.TFrom, "de")));
        if (!s.Manual && s.Importance != "primary") parts.Add(ImportanceLabel(s.Importance));
        if (!s.Redacted && !s.Manual && Timing.WaitMsOf(s.Json) is long ms and >= 500) parts.Add(Loc.F("Anwendung brauchte {0}", "application needed {0}", Timing.Ms(ms, Loc.Lang == "de")));
        return (s.AuthorTitle ?? s.Title) + "\n" + string.Join("  ·  ", parts);
    }

    /// <summary>„00:00:02,975“ → „0:02,9“, „01:12:05,1“ bleibt mit Stunden.</summary>
    internal static string ShortTime(string t)
    {
        var m = System.Text.RegularExpressions.Regex.Match(t, @"^(\d+):(\d\d):(\d\d)(?:[,.](\d))?");
        if (!m.Success) return t;
        int h = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
        string frac = m.Groups[4].Success ? "," + m.Groups[4].Value : "";
        return (h > 0 ? $"{h}:{min:00}" : min.ToString()) + ":" + m.Groups[3].Value + frac;
    }

    /// <summary>Knöpfe „Aus-/Einblenden“ und „⋯“ der Zeile unter dem Mauszeiger.</summary>
    void ShowRowTools(ListBoxItem item, bool on)
    {
        if (item.Content is not Grid g || g.Children.Count == 0 || g.Children[^1] is not Border host || item.Tag is not ViewStep s) return;
        if (!on) { host.Visibility = Visibility.Collapsed; host.Child = null; return; }
        Button B(string glyph, Action click, string tip)
        {
            var b = U.Ghost(glyph, null, click, tip);
            b.Margin = new Thickness(0); b.Padding = new Thickness(7, 4, 7, 4); b.MinHeight = 26; b.Focusable = false;
            return b;
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (!_view.Session.ReadOnly && s.State == "active" && !SessionView.IsBreak(s))
            row.Children.Add(B(s.Hidden ? Theme.IEye : Theme.IHide, () => Change(e => StepEdit(e, s.Anchor)["hidden"] = !s.Hidden), s.Hidden ? Loc.L("Wieder einblenden", "Show again") : Loc.L("Ausblenden – der Schritt fehlt dann in der Anleitung, lässt sich aber jederzeit zurückholen", "Hide – the step is then left out of the guide but can be brought back at any time")));
        Button? more = null;
        more = B(Theme.IMore, () => { if (!item.IsSelected) SelectOnly(item); StepMenu(more); }, Loc.L("Mehr zu diesem Schritt", "More for this step"));
        row.Children.Add(more);
        host.Child = row; host.Visibility = Visibility.Visible;
    }

    /// <summary>Listeneintrag unter einem Ereignisursprung (auch für Text-Runs, die keine Visuals sind).</summary>
    static ListBoxItem? ItemAt(object src) => Up<ListBoxItem>(src);

    static bool OnButton(object src) => Up<ButtonBase>(src) != null;

    static T? Up<T>(object src) where T : DependencyObject
    {
        var d = src as DependencyObject;
        while (d != null && d is not T)
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    static T? FindChild<T>(DependencyObject d) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is T t || FindChild<T>(c) is { } deep && (t = deep) != null) return t;
        }
        return null;
    }

    // =====================================================================================
    // Umsortieren
    // =====================================================================================

    void InstallStepDrag()
    {
        _list.AllowDrop = true;
        _list.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _pressedSelected = null;
            _listDragItem = OnButton(e.OriginalSource) ? null : ItemAt(e.OriginalSource); _listDragFrom = e.GetPosition(_list);
            // Mehrere ausgewählt und einer davon gedrückt: Auswahl behalten, damit sich alle zusammen ziehen lassen; erst das Loslassen wählt den einen
            if (_listDragItem is { IsSelected: true } it && _list.SelectedItems.Count > 1 && Keyboard.Modifiers == ModifierKeys.None && e.ClickCount == 1) { _pressedSelected = it; it.Focus(); e.Handled = true; }
        };
        _list.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _listDragFrom = null; _listDragItem = null;
            if (_pressedSelected is { } it) { _pressedSelected = null; SelectOnly(it); }
        };
        _list.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _listDragFrom == null || _listDragItem is not { Tag: ViewStep s }) return;
            var d = e.GetPosition(_list) - _listDragFrom.Value;
            if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
            _listDragFrom = null; _listDragItem = null; _pressedSelected = null;
            if (_view.Session.ReadOnly) return;
            var chosen = SelSteps.Select(x => x.Anchor).ToArray();
            try { DragDrop.DoDragDrop(_list, new DataObject(typeof(StepDrag), new StepDrag(this, chosen.Contains(s.Anchor) ? chosen : new[] { s.Anchor })), DragDropEffects.Move); }
            finally { HideDropLine(); }
        };
        _list.DragOver += (_, e) =>
        {
            bool mine = e.Data.GetData(typeof(StepDrag)) is StepDrag drag && drag.Owner == this;
            if (!mine && !BringsImages(e)) return;   // alles andere entscheidet das Fenster
            e.Handled = true;
            e.Effects = mine ? DragDropEffects.Move : DragDropEffects.Copy;
            double y = e.GetPosition(_list).Y;
            if (FindChild<ScrollViewer>(_list) is { } sv) { if (y < 32) sv.LineUp(); else if (y > _list.ActualHeight - 32) sv.LineDown(); }
            ShowDropLine(ItemAt(e.OriginalSource), e);
        };
        _list.DragLeave += (_, e) => { var p = e.GetPosition(_list); if (p.X <= 0 || p.Y <= 0 || p.X >= _list.ActualWidth || p.Y >= _list.ActualHeight) HideDropLine(); };
        _list.Drop += (_, e) =>
        {
            var at = _dropAt; HideDropLine();
            if (e.Data.GetData(typeof(StepDrag)) is StepDrag drag && drag.Owner == this) { if (at is { } to) MoveSteps(drag.Anchors, to.anchor, to.after); }
            else if (BringsImages(e)) TakeImages(e, at);
            else return;
            e.Handled = true;
        };
    }

    /// <summary>Linie an der Stelle, an der die gezogenen Schritte landen (unter dem letzten Eintrag: am Ende).</summary>
    void ShowDropLine(ListBoxItem? over, DragEventArgs e)
    {
        bool after;
        if (over == null) { over = _list.Items.OfType<ListBoxItem>().LastOrDefault(); after = true; }
        else after = e.GetPosition(over).Y > over.ActualHeight / 2;
        if (over is not { Tag: ViewStep s } || !over.IsVisible) { HideDropLine(); return; }
        double y = over.TranslatePoint(new Point(0, after ? over.ActualHeight : 0), _list).Y;
        _dropLine.Margin = new Thickness(14, Math.Clamp(y - 1.5, 0, Math.Max(0, _list.ActualHeight - 3)), 14, 0);
        _dropLine.Visibility = Visibility.Visible;
        _dropAt = (s.Anchor, after);
    }

    void HideDropLine() { _dropLine.Visibility = Visibility.Collapsed; _dropAt = null; }

    /// <summary>Schritte vor oder hinter einen anderen rücken; ihre Reihenfolge untereinander bleibt.</summary>
    void MoveSteps(IReadOnlyCollection<long> moving, long target, bool after)
    {
        // dieselbe Folge wie in der Liste (samt ausgeblendeten Schritten, die so ihren Platz behalten)
        var order = _view.Effective(importance: "all", includeManual: true, ordered: true).Select(x => x.Anchor).ToList();
        if (NextSteps.Reordered(order, moving, target, after) is not { } next) return;
        Change(e => e["order"] = new JsonArray(next.Select(x => (JsonNode)x).ToArray()));
        _status.Text = Loc.N(moving.Count, "Schritt verschoben", "{0} Schritte verschoben", "Step moved", "{0} steps moved") + Loc.F(" – rückgängig mit {0}", " – undo with {0}", Cmd("undo").Gesture);
    }

    /// <summary>Auswahl um einen sichtbaren Listenplatz verschieben (unsichtbare Spur-Schritte dazwischen zählen nicht).</summary>
    void Move(int dir)
    {
        var at = _list.SelectedItems.OfType<ListBoxItem>().Select(i => _list.Items.IndexOf(i)).OrderBy(i => i).ToList();
        if (at.Count == 0) return;
        int j = dir < 0 ? at[0] - 1 : at[^1] + 1;
        if (j < 0 || j >= _list.Items.Count || ((ListBoxItem)_list.Items[j]).Tag is not ViewStep dst) return;
        MoveSteps(SelSteps.Select(s => s.Anchor).ToList(), dst.Anchor, after: dir > 0);
    }

    // =====================================================================================
    // Vorschaubilder
    // =====================================================================================

    void PumpThumbs()
    {
        if (_thumbBusy || _thumbQueue.Count == 0 || _closed) return;
        _thumbBusy = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            _thumbBusy = false;
            if (_closed || _thumbQueue.Count == 0) return;
            var s = _thumbQueue.Dequeue();
            if (!_thumbs.ContainsKey(s.Id))
            {
                BitmapSource? t = null;
                // was eingereiht wurde, kann inzwischen überholt sein
                try { t = RenderThumb(_view.AllWithInactive.Concat(_view.Manual).FirstOrDefault(x => x.Id == s.Id) ?? s); } catch (Exception ex) { UiApp.Log("thumb: " + ex.Message); }
                _thumbs[s.Id] = t;
            }
            if (_thumbTargets.TryGetValue(s.Id, out var img) && _thumbs[s.Id] is { } src)
            {
                img.Source = src;
                Anim.Refresh(img, 0, 320);
                if (img.Parent is Border { Parent: Grid box } && box.Children.Count > 1) box.Children[1].Visibility = Visibility.Collapsed;
            }
            PumpThumbs();
        });
    }

    BitmapSource? RenderThumb(ViewStep s)
    {
        string variant = DefaultVariant(s);
        using var img = StepImages.Render(_view, s, variant, "original", annotate: true, viewMode: "screen", authorAnnotations: true, stepLabel: StepLabel(s)) ?? (variant == "after" ? StepImages.Render(_view, s, "before", "original", authorAnnotations: true) : null);
        if (img == null) return null;
        int w = ThumbRender, h = Math.Max(1, (int)Math.Round(img.Bitmap.Height * (double)ThumbRender / Math.Max(1, img.Bitmap.Width)));
        using var small = new System.Drawing.Bitmap(w, h);
        using (var g = System.Drawing.Graphics.FromImage(small))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(img.Bitmap, 0, 0, w, h);
        }
        return U.ToSource(small);
    }

    /// <summary>Vorschaubild eines Schritts neu erzeugen (nach Markierungen).</summary>
    void InvalidateThumb(ViewStep? s)
    {
        if (s == null) return;
        _thumbs.Remove(s.Id);
        if (_thumbTargets.ContainsKey(s.Id)) { _thumbQueue.Enqueue(s); PumpThumbs(); }
    }

    /// <summary>Alle Vorschaubilder neu erzeugen (nach Schwärzungen oder Rückgängig).</summary>
    void InvalidateAllThumbs()
    {
        _thumbs.Clear();
        _thumbQueue.Clear();
        foreach (var it in _list.Items.OfType<ListBoxItem>()) if (it.Tag is ViewStep vs && _thumbTargets.ContainsKey(vs.Id)) _thumbQueue.Enqueue(vs);
        PumpThumbs();
    }
}
