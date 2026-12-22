using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using StepRecorder.Data;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Zeichenwerkzeuge: links eine schmale Leiste mit den acht gebräuchlichen, alles Weitere unter „Mehr“. Farbe, Strichstärke und Stil
/// erscheinen erst, wenn ein Zeichenwerkzeug aktiv oder eine Zeichnung ausgewählt ist – sonst gehört der Platz dem Bild.
/// </summary>
sealed partial class ViewerWindow
{
    /// <summary>Breite der Werkzeugleiste und ihr Abstand zum Rand (bestimmen den linken Rand um das Bild).</summary>
    const double PaletteWidth = 46, PaletteGap = 12;

    static readonly string[] MainTools = { "select", "arrow", "rect", "highlight", "text", "badge", "redact", "crop" };
    static readonly string[] MoreTools = { "line", "freehand", "ellipse", "callout", "stamp", "magnifier", "spotlight", "pixelate", "blur" };

    readonly Dictionary<string, RadioButton> _toolBtns = new();
    readonly List<RadioButton> _strokeBtns = new();
    /// <summary>Platz für das zuletzt unter „Mehr“ gewählte Werkzeug – so bleibt das aktive Werkzeug immer sichtbar.</summary>
    RadioButton _extraTool = null!;
    Border _styleBar = null!;
    Panel _colorPart = null!, _widthPart = null!;
    Button _styleBtn = null!, _markDelete = null!;
    readonly TextBlock _toolHint = new() { FontSize = Theme.FsHint, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0), TextWrapping = TextWrapping.Wrap };

    /// <summary>Symbol eines Werkzeugs; gezeichnete Formen übernehmen die Textfarbe ihrer Umgebung (Knopf wie Menü).</summary>
    static FrameworkElement ToolIcon(string id)
    {
        FrameworkElement Follow(FrameworkElement e, DependencyProperty p) { e.SetBinding(p, new Binding { Path = new PropertyPath(System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = RelativeSource.Self }); return e; }
        return id switch
        {
            "badge" => Follow(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1.5), Child = new TextBlock { Text = "1", FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, Border.BorderBrushProperty),
            "ellipse" => Follow(new Ellipse { Width = 18, Height = 13, StrokeThickness = 1.6 }, Shape.StrokeProperty),
            "line" => Follow(new Line { X1 = 1, Y1 = 15, X2 = 17, Y2 = 3, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 18, Height = 18 }, Shape.StrokeProperty),
            // Weichzeichnen: gezeichneter Tropfen (kein Schriftzeichen – sieht unter Windows 10 und 11 gleich aus)
            "blur" => Follow(new System.Windows.Shapes.Path { Data = Geometry.Parse("M9,1.5 C9,1.5 3.5,7.8 3.5,11.5 A5.5,5.5 0 0 0 14.5,11.5 C14.5,7.8 9,1.5 9,1.5 Z"), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18 }, Shape.StrokeProperty),
            _ => U.Icon(id switch
            {
                "arrow" => Theme.IArrow, "freehand" => Theme.IInk, "rect" => Theme.IRect, "highlight" => Theme.IHighlight, "spotlight" => Theme.ISpot, "magnifier" => Theme.IMagnifier, "text" => Theme.IText,
                "callout" => Theme.IComment, "stamp" => Theme.ICheck, "redact" => Theme.IRedact, "pixelate" => Theme.IPixelate, "crop" => Theme.ICrop, _ => Theme.IPointer
            }, 16)
        };
    }

    /// <summary>Was das Werkzeug tut – Tooltip in Leiste und Menü.</summary>
    static string ToolTipOf(string id) => id switch
    {
        "select" => Loc.L("Auswählen (V) – Zeichnung anklicken, ziehen zum Verschieben, Entf löscht, Doppelklick ändert Text", "Select (V) – click a markup, drag to move, Del deletes, double-click edits text"),
        "arrow" => Loc.L("Pfeil (A)", "Arrow (A)"),
        "line" => Loc.L("Linie (Umschalt+A)", "Line (Shift+A)"),
        "freehand" => Loc.L("Freihand (F) – frei zeichnen; die Linie wird beim Loslassen geglättet", "Freehand (F) – draw freely; the line is smoothed on release"),
        "rect" => Loc.L("Rahmen (R)", "Rectangle (R)"),
        "ellipse" => Loc.L("Ellipse (E)", "Ellipse (E)"),
        "highlight" => Loc.L("Hervorheben (M)", "Highlight (M)"),
        "spotlight" => Loc.L("Spotlight (U) – Bereich bleibt hell, der Rest des Bildes wird abgedunkelt; die Strichstärke bestimmt, wie stark", "Spotlight (U) – the area stays bright, the rest of the image is dimmed; stroke width sets how much"),
        "magnifier" => Loc.L("Lupe (L) – Bereich aufziehen; die vergrößerte Linse lässt sich getrennt verschieben, der Griff an der Linse ändert den Zoom", "Magnifier (L) – drag an area; the enlarged lens can be moved separately, the handle on the lens changes the zoom"),
        "text" => Loc.L("Text (T) – ins Bild klicken und schreiben", "Text (T) – click into the image and type"),
        "badge" => Loc.L("Nummer (N) – jeder Klick setzt die nächste", "Number (N) – each click places the next one"),
        "callout" => Loc.L("Sprechblase (B) – Kasten aufziehen und schreiben; die Spitze lässt sich am Griff verschieben", "Speech bubble (B) – drag a box and type; move the tip with its handle"),
        "stamp" => Loc.L("Stempel (G) – Haken, Kreuz, Warnung, Info, Frage, Stern, Plus, Minus; Klick setzt ihn", "Stamp (G) – check, cross, warning, info, question, star, plus, minus; click places it"),
        "redact" => Loc.L("Schwärzen (X) – gilt ab diesem Bild für alle folgenden, auch im Export und KI-Paket", "Redact (X) – applies from this image onwards, also in the export and AI package"),
        "pixelate" => Loc.L("Verpixeln (P) – wie Schwärzen, aber unauffälliger; gilt ab diesem Bild für alle folgenden", "Pixelate (P) – like redact, but less conspicuous; applies from this image onwards"),
        "blur" => Loc.L("Weichzeichnen – wie Verpixeln, sieht unscharf aus; der Inhalt ist zerstört, gilt ab diesem Bild für alle folgenden", "Blur – like pixelate, looks blurred; the content is destroyed, applies from this image onwards"),
        _ => Loc.L("Zuschneiden (C) – Rechteck aufziehen; gilt für die Bilder dieses Schritts, auch im Export", "Crop (C) – drag a rectangle; applies to the images of this step, also in the export"),
    };

    static string ToolCommand(string tool) => Tools.FirstOrDefault(t => t.tool == tool).id ?? "toolCrop";

    /// <summary>Kurze Anleitung neben Werkzeugen, die keine Farbe brauchen.</summary>
    static string ToolUsage(string type) => type switch
    {
        "crop" => Loc.L("Rechteck aufziehen – gilt für alle Bilder dieses Schritts", "Drag a rectangle – applies to all images of this step"),
        "redact" or "pixelate" or "blur" => Loc.L("Rechteck aufziehen – gilt ab diesem Bild für alle folgenden", "Drag a rectangle – applies from this image onwards"),
        "spotlight" => Loc.L("Abdunklung", "Dimming"),
        _ => ""
    };

    Border BuildPalette()
    {
        var pal = new StackPanel();
        RadioButton Make(string id)
        {
            var b = new RadioButton { Content = ToolIcon(id), GroupName = "tool", IsChecked = id == "select", ToolTip = ToolTipOf(id), Style = Theme.Style("ToolToggle"), Margin = new Thickness(0, 1, 0, 1), MinHeight = 36, MinWidth = 36, Tag = id };
            b.Named(Trim(Cmd(ToolCommand(id)).Label), ToolTipOf(id));
            b.Checked += (_, _) => SelectTool((string)b.Tag);
            return b;
        }
        foreach (var id in MainTools)
        {
            if (id is "redact") pal.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(5) });
            pal.Children.Add(_toolBtns[id] = Make(id));
            if (id == "select") pal.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(5) });
        }
        _extraTool = Make(MoreTools[0]); _extraTool.IsChecked = false; _extraTool.Visibility = Visibility.Collapsed;
        pal.Children.Add(_extraTool);
        var more = U.Ghost(Theme.IMore, null, () => { }, Loc.L("Weitere Werkzeuge: Linie, Freihand, Ellipse, Sprechblase, Stempel, Lupe, Spotlight, Verpixeln, Weichzeichnen", "More tools: line, freehand, ellipse, speech bubble, stamp, magnifier, spotlight, pixelate, blur"));
        more.Named(Loc.L("Weitere Werkzeuge", "More tools"));
        more.Margin = new Thickness(0, 1, 0, 0); more.Padding = new Thickness(0); more.MinHeight = 32; more.HorizontalAlignment = HorizontalAlignment.Stretch;
        more.Click += (_, _) => OpenMenu(more, MoreToolItems(), PlacementMode.Right);
        pal.Children.Add(more);
        return new Border
        {
            Background = Theme.Raised, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RInset), Padding = new Thickness(4), Child = pal, Width = PaletteWidth,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(PaletteGap, 8, 0, 8), Effect = Theme.Shadow(18, 3)
        };
    }

    List<object> MoreToolItems() => MoreTools.Select(id =>
    {
        var mi = Item(ToolCommand(id));
        mi.Icon = ToolIcon(id); mi.ToolTip = ToolTipOf(id);
        return (object)mi;
    }).ToList();

    /// <summary>Leiste unten im Bildbereich: Farbe, Strichstärke, Stil und Löschen für das aktive Werkzeug oder die ausgewählte Zeichnung.</summary>
    Border BuildStyleBar()
    {
        _toolHint.Foreground = Theme.Fg2;
        var colors = new StackPanel { Orientation = Orientation.Horizontal };
        BuildColorRow(colors);
        colors.Children.Add(U.VSep(20));
        _colorPart = colors;
        var widths = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (w, fs, name) in StrokeSizes)
        {
            var line = new Rectangle { Width = 16, Height = Math.Max(1.5, w / 1.6), RadiusX = 1, RadiusY = 1 };
            line.SetBinding(Shape.FillProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1) });
            var rb = new RadioButton { Content = line, GroupName = "stroke", IsChecked = w == _stroke, ToolTip = Loc.F("Strichstärke und Textgröße: {0}", "Stroke width and text size: {0}", name), Style = Theme.Style("ToolToggle"), Margin = new Thickness(1), MinHeight = 28, MinWidth = 28, Padding = new Thickness(3), Tag = w };
            rb.Named(Loc.F("Strichstärke {0}", "Stroke width {0}", name));
            rb.Checked += (_, _) => { _stroke = w; _fontSize = fs; if (!_syncingColor) RestrokeSelected(w, fs); };
            _strokeBtns.Add(rb); widths.Children.Add(rb);
        }
        _widthPart = widths;
        _styleBtn = U.Ghost(null, "", () => { }, Loc.L("Linienart, Spitzen, Füllung, Hintergrund, Form und Zählweise von Nummern, Deckkraft – für die ausgewählte Zeichnung oder neue Zeichnungen; Stil auf alle übertragen", "Line style, heads, fill, background, shape and counting of numbers, opacity – for the selected drawing or new drawings; apply style to all"));
        _styleBtn.Content = U.Row(new TextBlock { Text = Loc.L("Stil", "Style"), VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = Theme.IDown, FontFamily = Theme.Icons, FontSize = 10, Margin = new Thickness(8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        _styleBtn.Named(Loc.L("Stil", "Style"));
        _styleBtn.Click += (_, _) => ShowStyleMenu(_styleBtn);
        _styleBtn.Margin = new Thickness(4, 0, 0, 0); _styleBtn.Padding = new Thickness(10, 5, 10, 5);
        _markDelete = U.Ghost(Theme.IDelete, null, DeleteSelectedOrAll, Loc.L("Ausgewählte Zeichnung löschen (Entf)", "Delete the selected drawing (Del)"));
        _markDelete.Margin = new Thickness(2, 0, 0, 0); _markDelete.Padding = new Thickness(8, 5, 8, 5);
        var row = new WrapPanel();
        foreach (var e in new UIElement[] { _toolHint, _colorPart, _widthPart, _styleBtn, _markDelete }) row.Children.Add(e);
        return new Border
        {
            Background = Theme.Raised, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RInset), Padding = new Thickness(5, 3, 5, 3), Effect = Theme.Shadow(18, 3), Child = row,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(PaletteGap, 0, 190, 12), Visibility = Visibility.Collapsed
        };
    }

    /// <summary>Blendet die Stilleiste passend zu Werkzeug oder Auswahl ein und aus.</summary>
    void UpdateStyleBar()
    {
        if (_styleBar == null) return;
        string? type = SelectedAnnotation()?.Str("type") ?? (_tool == "select" ? null : _tool);
        bool show = type != null && _current != null && !_cover && !PageViewShown && !_view.Session.ReadOnly;
        _styleBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) return;
        bool colors = type is not ("crop" or "redact" or "pixelate" or "blur" or "spotlight");
        _colorPart.Visibility = _styleBtn.Visibility = colors ? Visibility.Visible : Visibility.Collapsed;
        _widthPart.Visibility = colors || type == "spotlight" ? Visibility.Visible : Visibility.Collapsed;
        _markDelete.Visibility = _selAnn != null ? Visibility.Visible : Visibility.Collapsed;
        _toolHint.Text = ToolUsage(type!);
        _toolHint.Visibility = _toolHint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Werkzeug wechseln (Leiste, Menü, Tastenkürzel, Palette).</summary>
    void SelectTool(string id)
    {
        if (!_toolBtns.ContainsKey(id) && !MoreTools.Contains(id)) return;
        if (_view.Session.ReadOnly && id != "select") return;
        bool cropChanged = (_tool == "crop") != (id == "crop"), changed = _tool != id;
        _tool = id;
        if (MoreTools.Contains(id) && !Equals(_extraTool.Tag, id))
        {
            _extraTool.Tag = id; _extraTool.Content = ToolIcon(id); _extraTool.ToolTip = ToolTipOf(id);
            _extraTool.Named(Trim(Cmd(ToolCommand(id)).Label), ToolTipOf(id));
        }
        if (MoreTools.Contains(id)) _extraTool.Visibility = Visibility.Visible;
        (_toolBtns.TryGetValue(id, out var b) ? b : _extraTool).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        if (!changed) return;
        if (_pipette) SetPipette(false);
        ToolColorFor(id);
        _overlay.Cursor = id == "select" ? Cursors.Arrow : Cursors.Cross;
        if (id != "select" && _selAnn != null) { _selAnn = null; DrawSelection(); }
        if (cropChanged && IsLoaded && !_cover) ShowStep();
        UpdateStyleBar();
        if (id == "stamp") ChooseStamp(_extraTool);
    }

    // =====================================================================================
    // Text direkt ins Bild schreiben
    // =====================================================================================

    TextBox? _typing;

    /// <summary>
    /// Eingabefeld an Ort und Stelle statt eines Dialogs: Eingabe übernimmt, Umschalt+Eingabe beginnt eine neue Zeile, Esc verwirft.
    /// Ein Klick daneben übernimmt ebenfalls. Koordinaten und Größen in Overlay-Einheiten.
    /// </summary>
    void TypeOnImage(Rect at, string initial, double fontSize, Brush color, Action<string> done)
    {
        EndTyping();
        var box = new TextBox
        {
            Style = Theme.Style("ImageTextBox"), Text = initial, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = Math.Max(fontSize, Px(13)), Foreground = color, CaretBrush = color,
            Background = new SolidColorBrush(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF)), BorderBrush = Theme.Accent, BorderThickness = new Thickness(Px(1.5)), Padding = new Thickness(Px(5), Px(2), Px(5), Px(3)),
            MinWidth = Math.Max(at.Width, Px(120)), MinHeight = at.Height, MaxWidth = Math.Max(Px(120), _overlay.Width - at.X), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 500, Cursor = Cursors.IBeam
        };
        box.Named(Loc.L("Text der Zeichnung", "Text of the drawing"));
        bool finished = false;
        void Finish(bool take)
        {
            if (finished) return;
            finished = true; _typing = null;
            _overlay.Children.Remove(box);
            string t = box.Text.Trim();
            if (take && t.Length > 0 && t != initial) done(t); else ShowStep();
        }
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Finish(false); _list.Focus(); e.Handled = true; }
            else if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) { Finish(true); _list.Focus(); e.Handled = true; }
        };
        box.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(() => Finish(true));
        Canvas.SetLeft(box, at.X); Canvas.SetTop(box, at.Y);
        _overlay.Children.Add(box); _typing = box;
        _endTyping = () => Finish(true);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => { box.Focus(); box.SelectAll(); });
    }

    Action? _endTyping;

    /// <summary>Laufende Eingabe im Bild übernehmen (vor einem neuen Werkzeugklick).</summary>
    void EndTyping() { if (_typing != null) _endTyping?.Invoke(); }

    /// <summary>Text einer vorhandenen Zeichnung (Text oder Sprechblase) an Ort und Stelle ändern.</summary>
    void EditAnnotationText(JsonObject a)
    {
        var id = a.Str("id"); if (id == null || _currentMeta == null || Bounds(a) is not Rect b) return;
        var at = new Rect(ToOverlay(b.TopLeft), ToOverlay(b.BottomRight));
        TypeOnImage(at, a.Str("text") ?? "", (a.Obj("style")?.Dbl("fontSize", 18) ?? 18) * _currentMeta.Scale, MarkBrush(a.Obj("style")?.Str("color") ?? _color), t => Change(e => { if (AnnotationEdit(e, id) is { } x) x["text"] = t; }, refill: false));
    }

    /// <summary>Schriftfarbe im Eingabefeld: die Farbe der Zeichnung, bei sehr hellen Farben Schwarz (das Feld ist weiß).</summary>
    static Brush MarkBrush(string hex)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            return c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 200 ? Brushes.Black : new SolidColorBrush(c);
        }
        catch { return Brushes.Black; }
    }
}
