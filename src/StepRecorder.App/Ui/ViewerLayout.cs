using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Aufbau des Editors: oben Kopfzeile und höchstens ein Vorschlag, links die Schritte, in der Mitte das Bild mit den
/// Zeichenwerkzeugen, rechts Text und Einstellungen des gewählten Schritts, unten die Statuszeile.
/// </summary>
sealed partial class ViewerWindow
{
    ZoomPanel _zoom = null!;
    Button _cropOff = null!;
    Button _undoBtn = null!, _redoBtn = null!;
    readonly TextBlock _stepPos = new() { FontSize = Theme.FsHint, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0), MinWidth = 54, TextAlignment = TextAlignment.Center };
    /// <summary>Umschalter „Vorher | Nachher“ – nur sichtbar, wenn es beide Bilder gibt.</summary>
    Border _baTrack = null!;
    /// <summary>Was statt des Bilds steht, wenn ein Schritt keines hat: ein Satz und der Knopf zum Hinzufügen.</summary>
    readonly StackPanel _noImage = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    Button _addImage = null!;
    TextBlock _addImageHint = null!;
    bool _closed;

    /// <summary>Spaltenbreiten der Schrittliste und der Details – breit und bei schmalen Fenstern.</summary>
    const double LeftWide = 340, LeftNarrow = 270, RightWide = 380, RightNarrow = 300;

    void BuildLayout()
    {
        var header = BuildHeader();
        var grid = new Grid();
        _leftCol = new ColumnDefinition { Width = new GridLength(LeftWide), MinWidth = 220 };
        _rightCol = new ColumnDefinition { Width = new GridLength(RightWide), MinWidth = 280 };
        grid.ColumnDefinitions.Add(_leftCol);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
        grid.ColumnDefinitions.Add(_rightCol);
        var panes = new[] { BuildListPane(), BuildStage(), BuildDetailPane() };
        for (int i = 0; i < panes.Length; i++) { Grid.SetColumn(panes[i], i * 2); grid.Children.Add(panes[i]); }
        foreach (int col in new[] { 1, 3 })
        {
            var line = new Border { Background = Theme.Line }; Grid.SetColumn(line, col); grid.Children.Add(line);
            var split = new GridSplitter { Width = 7, Margin = new Thickness(-3, 0, -3, 0), HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, Cursor = Cursors.SizeWE };
            split.DragCompleted += (_, _) => { _prefLeft = _leftCol.ActualWidth; _prefRight = _rightCol.ActualWidth; };
            Grid.SetColumn(split, col); Panel.SetZIndex(split, 10); grid.Children.Add(split);
        }

        var root = new DockPanel();
        void Top(UIElement e) { DockPanel.SetDock(e, Dock.Top); root.Children.Add(e); }
        // Titelleiste wie in Windows üblich: „Aufnahmetitel – Programmname“
        _titleBar = new Wpf.Ui.Controls.TitleBar { Title = Title, Icon = new Wpf.Ui.Controls.ImageIcon { Source = Theme.LogoImage(32), Width = 16, Height = 16 } };
        Top(_titleBar); Top(header);
        if (_view.Session.ReadOnly) Top(ReadOnlyBanner());
        Top(_hintHost);
        var status = BuildStatusBar();
        DockPanel.SetDock(status, Dock.Bottom); root.Children.Add(status);
        root.Children.Add(grid);
        Anim.Appear(grid, 0, 4, 200);
        Content = root;
        Closing += (_, _) => { EndTyping(); InlineCommit(); SaveUiState(); _undoTimer?.Stop(); SaveUndoNow(); };
        Closed += (_, _) => _closed = true;
        LoadUndo();
        UpdateUndo();
    }

    /// <summary>.steprec: nur lesen – „Zum Bearbeiten übernehmen“ macht daraus eine Aufnahme in der Bibliothek.</summary>
    FrameworkElement ReadOnlyBanner()
    {
        var unpack = U.Btn(Theme.IImport, Loc.L("Zum Bearbeiten übernehmen", "Add to library to edit"), async () => { if (await SessionImport.Unpack(this, _path) != null) Close(); }, null, "Ghost");
        var text = U.Text(Loc.L("Weitergegebene Datei (.steprec) – nur zum Lesen geöffnet.", "Shared file (.steprec) – opened read-only."), Theme.FsHint, fg: Theme.Warn);
        text.VerticalAlignment = VerticalAlignment.Center; text.Margin = new Thickness(8, 0, 0, 0);
        var row = new DockPanel();
        DockPanel.SetDock(unpack, Dock.Right); row.Children.Add(unpack);
        row.Children.Add(U.Row(U.Icon(Theme.ILock, 13, Theme.Warn), text));
        return new Border { Background = Theme.WarnSoft, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(16, 4, 12, 4), Child = row };
    }

    FrameworkElement BuildStatusBar()
    {
        var dock = new DockPanel();
        var quality = BuildQualityLink(); DockPanel.SetDock(quality, Dock.Right); dock.Children.Add(quality);
        _metaBlock.Margin = new Thickness(16, 0, 14, 0); _metaBlock.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(_metaBlock, Dock.Right); dock.Children.Add(_metaBlock);
        dock.Children.Add(_status);
        return new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 5, 12, 6), Child = dock };
    }

    // =====================================================================================
    // Bildbereich
    // =====================================================================================

    FrameworkElement BuildStage()
    {
        // ---------------- Zeile über dem Bild: was gezeigt wird und zu welchem Schritt ----------------
        var (baTrack, ba) = U.Segmented("ba", 0, (null, Loc.L("Vorher", "Before")), (null, Loc.L("Nachher", "After")));
        _beforeBtn = ba[0]; _afterBtn = ba[1];
        foreach (var rb in ba) rb.Checked += (_, _) => { if (_syncBA) return; _variantOverride = _afterBtn.IsChecked == true ? "after" : "before"; if (IsLoaded) ShowStep(); };
        baTrack.ToolTip = Loc.L("Bild vor oder nach der Aktion (W)", "Image before or after the action (W)");
        baTrack.VerticalAlignment = VerticalAlignment.Center;
        var mode = BuildCenterModeToggle(); mode.VerticalAlignment = VerticalAlignment.Center;
        var prev = CmdButton("prev", null); var next = CmdButton("next", null);
        prev.Margin = next.Margin = new Thickness(0);
        _stepPos.Foreground = Theme.Muted;
        Button? more = null;
        more = U.Ghost(Theme.IMore, null, () => OpenMenu(more!, StageMenu()), Loc.L("Mehr zum Bild: Ausschnitt, Mausmarken, Bild ersetzen, Speichern …", "More for the image: area, mouse marks, replace, save …"));
        more.Named(Loc.L("Mehr zum Bild", "More for the image")); more.Margin = new Thickness(8, 0, 0, 0);
        _imageOnly.Add(more);
        var viewRow = U.LeftRight(U.Row(mode, _baTrack = new Border { Child = U.Row(U.VSep(20), baTrack) }), U.Row(prev, _stepPos, next, more));
        viewRow.Margin = new Thickness(16, 8, 10, 8);
        _viewBorder = new Border { Background = Theme.Bg, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = viewRow };

        // ---------------- Bild mit Zoom ----------------
        _imgHost.Children.Add(_img);
        _imgHost.Children.Add(_overlay);
        RenderOptions.SetBitmapScalingMode(_img, BitmapScalingMode.HighQuality);
        _overlay.MouseLeftButtonDown += OverlayDown;
        _overlay.MouseMove += OverlayMove;
        _overlay.MouseLeftButtonUp += OverlayUp;
        _overlay.MouseRightButtonUp += OverlayMenu;
        var stage = new Grid();
        stage.Children.Add(new Border { Background = Theme.Surface, Effect = Theme.Shadow(36, 6, Theme.Dark ? 0.6 : 0.2) });
        stage.Children.Add(_imgHost);
        // Rand um das Bild: links Platz für die Werkzeugleiste, unten für Stil- und Zoomleiste
        double left = _view.Session.ReadOnly ? 28 : PaletteGap + PaletteWidth + 16;
        _zoom = new ZoomPanel(stage, () => new Size(_imgHost.Width is double w && !double.IsNaN(w) ? w : 0, _imgHost.Height is double h && !double.IsNaN(h) ? h : 0), new Thickness(left, 20, 28, 64));
        _zoom.ZoomChanged += () => { if (_selAnn != null) DrawSelection(); };

        // ---------------- Schritt ohne Bild ----------------
        var noText = U.Text(Loc.L("Für diesen Schritt gibt es kein Bild.", "There is no image for this step."), Theme.FsBody, fg: Theme.Muted); noText.TextAlignment = TextAlignment.Center;
        _addImage = U.Btn(Theme.ICamera, Loc.L("Bild hinzufügen", "Add image"), () => { if (Sel is { } s) ReplaceImageMenu(s, _addImage); }, Loc.L("Bildschirmfoto aufnehmen oder ein Bild aus Datei bzw. Zwischenablage nehmen", "Take a screenshot or use an image from a file or the clipboard"));
        _addImage.HorizontalAlignment = HorizontalAlignment.Center; _addImage.Margin = new Thickness(0, 14, 0, 0);
        _addImageHint = U.Hint(Loc.F("oder ein Bild hierher ziehen bzw. mit {0} einfügen", "or drag an image here, or paste one with {0}", Cmd("insertClip").Gesture), new Thickness(0, 10, 0, 0));
        _addImageHint.TextAlignment = TextAlignment.Center;
        _noImage.Children.Add(noText); _noImage.Children.Add(_addImage); _noImage.Children.Add(_addImageHint);

        // ---------------- Zoomleiste (unten rechts) ----------------
        _cropOff = U.Btn(Theme.ICrop, Loc.L("Zuschnitt entfernen", "Remove crop"), () => { if (Sel is { } cs) RemoveCrop(cs); }, Loc.L("Ganzes Bild wieder zeigen", "Show the whole image again"), "Ghost");
        _cropOff.Margin = new Thickness(0, 0, 4, 0); _cropOff.Visibility = Visibility.Collapsed;
        var full = U.Ghost(Theme.IFullScreen, null, OpenLightbox, Loc.L("Großansicht (F11 oder Doppelklick aufs Bild)", "Enlarged view (F11 or double-click the image)")); full.Margin = new Thickness(0);
        _zoomBarEl = new Border
        {
            Background = Theme.Raised, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RInset), Padding = new Thickness(4, 3, 4, 3), Effect = Theme.Shadow(18, 3),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 16, 12),
            Child = U.Row(_cropOff, _zoom.Toolbar(), U.VSep(20), full)
        };

        _paletteEl = BuildPalette();
        _styleBar = BuildStyleBar();
        var area = new Grid { Background = Theme.CanvasBg, ClipToBounds = true };
        foreach (var e in new UIElement[] { _zoom, _noImage, _paletteEl, _styleBar, _zoomBarEl, _coverHost }) area.Children.Add(e);
        EnsurePageView(area);
        // Zu wenig Platz neben der Zoomleiste: die Stilleiste rückt darüber, statt sich zu überlagern
        void Place() { bool stack = area.ActualWidth - _zoomBarEl.ActualWidth < 400; _styleBar.Margin = new Thickness(PaletteGap, 0, stack ? 16 : _zoomBarEl.ActualWidth + 28, stack ? _zoomBarEl.ActualHeight + 20 : 12); }
        area.SizeChanged += (_, _) => Place(); _zoomBarEl.SizeChanged += (_, _) => Place();

        var center = new DockPanel { Background = Theme.Bg };
        DockPanel.SetDock(_viewBorder, Dock.Top);
        center.Children.Add(_viewBorder); center.Children.Add(area);
        return center;
    }

    /// <summary>Bild samt Werkzeugen und Zoomleiste zeigen oder verstecken (Titelseite, Seitenansicht, Schritt ohne Bild).</summary>
    void StageParts(bool image, bool tools)
    {
        _zoom.Visibility = image ? Visibility.Visible : Visibility.Collapsed;
        _zoomBarEl.Visibility = image && tools ? Visibility.Visible : Visibility.Collapsed;
        _paletteEl.Visibility = image && tools && !_view.Session.ReadOnly ? Visibility.Visible : Visibility.Collapsed;
        UpdateStyleBar();
    }

    /// <summary>Menü „⋯“ über dem Bild und Rechtsklick ins Bild: nur, was bei diesem Bild gerade geht.</summary>
    List<object> StageMenu()
    {
        var s = Sel;
        bool ro = _view.Session.ReadOnly, img = _current != null;
        var items = new List<object> { DisplayMenu(), MarksMenu(), Sep() };
        if (!ro && s != null)
        {
            if (img) items.Add(Item("toolCrop"));
            if (_view.CropFor(s) != null) { items.Add(Item("cropRemove")); items.Add(Item("cropAll")); }
            items.Add(ReplaceSubMenu(s, true));
            if (s.ImageReplaced) items.Add(Item("restoreImage"));
            if (img && !s.Manual) items.Add(Item("markTarget"));
            if (_currentMeta != null && AnnotationsFor(_currentMeta.FrameId).Any()) items.Add(Item("clearDrawings"));
            if (img && MarkIsNewest()) items.Add(Item("pasteMark"));
            items.Add(Sep());
        }
        items.Add(Item("copyImage", enabled: img)); items.Add(Item("saveImage", enabled: img));
        if (s is { Manual: false }) items.Add(Item("saveClip"));
        items.Add(Sep()); items.Add(Item("lightbox", enabled: img));
        return items;
    }

    // =====================================================================================
    // Rest
    // =====================================================================================

    FrameworkElement BuildDetailPane() => new ScrollViewer { Content = _details, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = Theme.Surface };

    void UpdateUndo()
    {
        ScheduleUndoSave();
        if (_undoBtn == null) return;
        _undoBtn.IsEnabled = _undo.Count > 0; _redoBtn.IsEnabled = _redo.Count > 0;   // gedimmt über den Stil
    }

    void ShowShortcuts() => ShortcutsWindow.Show(this, Cmds);

    /// <summary>Nur für Entwickler-Schnappschüsse: technische Angaben und eigene Markierungen mit Auswahl vorführen.</summary>
    internal void DevDemo(Action save)
    {
        void Flush() { for (int i = 0; i < 6; i++) Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { }); }
        if (_list.Items.Count < 2) return;
        _list.SelectedIndex = 1;
        // formatierter Anleitungstext (Paket 21)
        if (Sel is { } rs)
        {
            // dazu Querverweis und Tabelle (Paket 23)
            string back = _view.GuideSteps().FirstOrDefault(x => x.Kind != "move") is { } f0 ? "[[ref:s" + f0.Anchor + "]]" : "";
            SaveText(rs.Anchor, rs.AuthorTitle ?? rs.Title, Loc.L("Geben Sie **notiz.txt** ein und bestätigen Sie mit [[Eingabe]] (wie in " + back + ").\n- Dateityp: `Textdateien`\n- Ordner: [[ui:Dokumente]]\n\n| Taste | Wirkung |\n|---|---|\n| [[Strg+S]] | Speichern |\n| [[Esc]] | Abbrechen |",
                "Type **notiz.txt** and confirm with [[Enter]] (as in " + back + ").\n- File type: `Text files`\n- Folder: [[ui:Documents]]\n\n| Key | Effect |\n|---|---|\n| [[Ctrl+S]] | Save |\n| [[Esc]] | Cancel |"), true);
            Flush();
        }
        // alle Abschnitte der Detailspalte aufgeklappt, von unten
        var foldsBefore = new Dictionary<string, bool>(_folds);
        foreach (var f in new[] { "place", "image", "tech" }) SetFold(f, true);
        if (Sel is { } open) ShowDetails(open);
        Flush();
        if (_details.Parent is ScrollViewer dv) { dv.ScrollToVerticalOffset(420); Flush(); save(); dv.ScrollToHome(); }
        foreach (var f in new[] { "place", "image", "tech" }) SetFold(f, foldsBefore.GetValueOrDefault(f));
        if (Sel is { } closed) ShowDetails(closed);
        Flush();
        if (_currentMeta != null)
        {
            var r = _currentMeta.SourceRect;
            if (!AnnotationsFor(_currentMeta.FrameId).Any())
            {
                AddAnnotation("rect", new JsonArray(r.X + r.Width / 5, r.Y + r.Height / 3, r.Width / 3, r.Height / 5), null);
                _color = "#4361EE"; AddAnnotation("badge", new JsonArray(r.X + r.Width / 5, r.Y + r.Height / 3), "1");
                _color = "#E5484D"; AddAnnotation("arrow", new JsonArray(r.X + r.Width * 3 / 4, r.Y + r.Height * 3 / 4, r.X + r.Width * 3 / 5, r.Y + r.Height * 11 / 20), null);
            }
            _selAnn = _currentMeta == null ? null : AnnotationsFor(_currentMeta.FrameId).FirstOrDefault(a => a.Str("type") == "rect")?.Str("id");
            DrawSelection();
        }
        Flush(); save();
        // Zoom 160 % und Zuschnitt vorführen
        _zoom.SetZoom(1.6); Flush(); save();
        if (_currentMeta != null && Sel is { } cs)
        {
            var r = _currentMeta.SourceRect;
            SetCrop(r.X + r.Width / 8, r.Y + r.Height / 8, r.Width / 2, r.Height / 2); Flush(); save();
            RemoveCrop(cs); Flush();
        }
        _zoom.FitNow();
        // Präsentationsansicht (Paket 38)
        { var pw = new PresentationWindow(_view, _view.GuideSteps().FirstOrDefault(x => x.Kind != "move")?.Anchor) { WindowState = WindowState.Normal, Width = 1280, Height = 800, Topmost = false }; pw.Show(); Flush(); pw.Close(); Flush(); }
        // Markenstil „Nummern“: Schrittnummer wie in der Anleitung an der Klickstelle (Paket 22)
        int keepIndex = _list.SelectedIndex;
        _list.SelectedIndex = 0; Flush();
        ApplyMarkPreset("numbers"); Flush(); save();
        ApplyMarkPreset("classic"); _list.SelectedIndex = keepIndex; Flush();
        // Bedienungsanleitung: Kapitel und Hinweiskasten am Schritt, dann das Dokument
        if (Sel is { } ds)
        {
            if (ds.ChapterTitle == null) ToggleChapter(ds.Anchor, true);
            if (Sel is { } ds2 && ds2.Comments.Count == 0)
                Change(e => { var arr = e["comments"] as JsonArray ?? new JsonArray(); arr.Add(new JsonObject { ["id"] = NextId(e, "comments", "uc"), ["anchor"] = ds2.Anchor, ["kind"] = "tip", ["text"] = _view.Language == "en" ? "Ctrl+1 is faster." : "Mit Strg+1 geht es schneller.", ["createdUtc"] = Json.UtcNow(), ["by"] = "user", ["origin"] = "viewer" }); e["comments"] = arr; }, refill: false);
            Flush();
            if (_details.Parent is ScrollViewer sv) { sv.ScrollToEnd(); Flush(); save(); sv.ScrollToHome(); }
        }
        ShowCover(); Flush(); DevWaitPreview(); save();
        if (_details.Parent is ScrollViewer sv2) { sv2.ScrollToEnd(); Flush(); save(); sv2.ScrollToHome(); }
        _list.SelectedIndex = 1; Flush();
        // Seitenansicht mit gewähltem Schritt
        SetPageMode(true); DevWaitPreview(); save(); SetPageMode(false); Flush();
        // eingefügter Textschritt, Mehrfachauswahl, Suchen und Ersetzen
        _list.SelectedIndex = 1; Flush();
        InsertTextStep(); Flush(); save();
        var added = _view.Manual.LastOrDefault();
        // Bild für den eben eingefügten Schritt, danach zwei weitere mitten in die Liste; dazu der Vorschlag „Aktualisieren“
        string temp = Directory.CreateTempSubdirectory("steprecorder-").FullName;
        var pics = Enumerable.Range(1, 3).Select(i => { string f = System.IO.Path.Combine(temp, i + ".png"); using var b = new System.Drawing.Bitmap(640, 320 + 40 * i); using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.FromArgb(40 * i, 110, 160)); b.SavePng(f); return f; }).ToArray();
        void Add(IEnumerable<string> files, (long, bool)? at) { AddImageFiles(files, at); for (int i = 0; i < 20; i++) { Flush(); Thread.Sleep(30); } }
        Add(pics.Take(1), null); save();
        Add(pics.Skip(1), (_view.GuideSteps()[1].Anchor, true));
        AppState.Update(st => { var x = st.Session(SessionKey); x.ExportFile = pics[0]; x.ExportState = "-"; x.Dismissed = new() { NextSteps.Review }; });
        CheckExport(); for (int i = 0; i < 10; i++) { Flush(); Thread.Sleep(30); }
        save();
        AppState.Update(st => { var x = st.Session(SessionKey); x.ExportFile = null; x.Dismissed = null; }); CheckExport();
        DeleteManual(_view.Manual.Where(m => m != added && m.Anchor != added?.Anchor).ToList());
        try { Directory.Delete(temp, true); } catch { }
        _list.SelectedItems.Clear();
        foreach (var it in _list.Items.OfType<ListBoxItem>().Take(3)) it.IsSelected = true;
        Flush(); save();
        if (added != null) DeleteManual(new List<ViewStep> { added });
        _list.SelectedItems.Clear(); _list.SelectedIndex = 1; Flush();
        ShowSearchReplace();
        OpenLightbox(); // wird vom Schnappschuss-Modus abgebildet und geschlossen
    }
}
