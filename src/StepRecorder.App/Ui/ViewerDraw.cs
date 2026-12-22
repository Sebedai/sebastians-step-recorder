using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Zeichnen auf dem Bild: aufziehen, auswählen, verschieben, Größe ändern, zuschneiden, Großansicht. Was eben gezeichnet wurde, ist
/// ausgewählt – es lässt sich gleich verschieben oder umfärben, ohne erst das Werkzeug zu wechseln.
/// </summary>
sealed partial class ViewerWindow
{
    // Zwölf Farben (13, Paket 22); die ersten sechs sind die bisherigen
    static readonly (string hex, string name)[] Palette =
    {
        ("#E5484D", Loc.L("Rot", "Red")), ("#F5A524", Loc.L("Orange", "Orange")), ("#1F9D55", Loc.L("Grün", "Green")),
        ("#4361EE", Loc.L("Blau", "Blue")), ("#1B1C21", Loc.L("Schwarz", "Black")), ("#FFFFFF", Loc.L("Weiß", "White")),
        ("#FFEB3B", Loc.L("Gelb", "Yellow")), ("#12A594", Loc.L("Türkis", "Teal")), ("#8E4EC6", Loc.L("Violett", "Violet")),
        ("#D6409F", Loc.L("Pink", "Pink")), ("#8D6E63", Loc.L("Braun", "Brown")), ("#6B7280", Loc.L("Grau", "Gray")),
    };
    static readonly (int width, int fontSize, string name)[] StrokeSizes = { (2, 14, Loc.L("dünn", "thin")), (4, 18, Loc.L("mittel", "medium")), (7, 26, Loc.L("dick", "thick")) };
    readonly List<RadioButton> _colorBtns = new();
    int _stroke = 4, _fontSize = 18;
    string _color = "#E5484D";
    bool _syncingColor;

    string? _selAnn;
    int _handle = -1;               // gezogener Anfasser der Auswahl (-1 = keiner)
    readonly List<Shape> _handleShapes = new();
    Point? _moveFrom;
    Rect _selBase;
    Rectangle? _selRect;
    int _movePart = 1;
    JsonNode? _handleGeom;
    List<System.Drawing.PointF>? _freePts;

    static double D(JsonNode? n) => n is JsonValue v ? (v.TryGetValue<double>(out var d) ? d : v.TryGetValue<int>(out var i) ? i : v.TryGetValue<long>(out var l) ? l : 0) : 0;

    static System.Drawing.PointF PF(Point p) => new((float)p.X, (float)p.Y);

    /// <summary>Umriss einer Markierung in Bildkoordinaten (Geometrie aus dem Core, wie im Export).</summary>
    static Rect? Bounds(JsonObject a) => AnnotationGeometry.Bounds(a) is { } r ? new Rect(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height)) : null;

    /// <summary>Markierung unter dem Punkt samt Teil (1 Markierung, 2 Linse, 3 Quelle der Lupe). Spotlights zuletzt, weil sie große Flächen decken.</summary>
    (JsonObject? ann, int part) HitAnnotation(Point p)
    {
        if (_currentMeta == null) return (null, 0);
        float tol = (float)(8 / Math.Max(0.05, _currentMeta.Scale));
        var anns = AnnotationsFor(_currentMeta.FrameId).Reverse().ToList();
        foreach (var a in anns.Where(x => x.Str("type") != "spotlight").Concat(anns.Where(x => x.Str("type") == "spotlight")))
            if (AnnotationGeometry.Hit(a, PF(p), tol) is int part and > 0) return (a, part);
        return (null, 0);
    }

    Point ToOverlay(Point img) => _currentMeta == null ? img : new Point((img.X - _currentMeta.SourceRect.X) * _currentMeta.Scale, (img.Y - _currentMeta.SourceRect.Y) * _currentMeta.Scale);

    /// <summary>Bildschirmpunkte → Overlay-Einheiten (damit Rahmen und Anfasser bei jedem Zoom gleich groß wirken).</summary>
    double Px(double screenPx) => screenPx / Math.Max(0.02, _zoom?.Zoom ?? 1);

    static List<Point> HandlesOf(JsonObject a) => AnnotationGeometry.Handles(a).Select(p => new Point(p.X, p.Y)).ToList();

    /// <summary>Auswahlrahmen mit Griffen zeichnen; die Stilleiste richtet sich danach.</summary>
    void DrawSelection() { DrawFrame(); UpdateStyleBar(); }

    void DrawFrame()
    {
        if (_selRect != null) { _overlay.Children.Remove(_selRect); _selRect = null; }
        foreach (var hs in _handleShapes) _overlay.Children.Remove(hs);
        _handleShapes.Clear();
        if (_selAnn == null || _currentMeta == null) return;
        var a = AnnotationsFor(_currentMeta.FrameId).FirstOrDefault(x => x.Str("id") == _selAnn);
        if (a == null || Bounds(a) is not Rect b) { _selAnn = null; return; }
        double pad = Px(5) / Math.Max(0.05, _currentMeta.Scale);
        b.Inflate(pad, pad);
        var tl = ToOverlay(b.TopLeft); var br = ToOverlay(b.BottomRight);
        var ac = Theme.AccentColor;
        _selRect = new Rectangle
        {
            Stroke = Theme.Accent, StrokeThickness = Px(1.5), StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(22, ac.R, ac.G, ac.B)),
            Width = Math.Max(4, br.X - tl.X), Height = Math.Max(4, br.Y - tl.Y), IsHitTestVisible = false
        };
        _selBase = new Rect(tl, br);
        Canvas.SetLeft(_selRect, tl.X); Canvas.SetTop(_selRect, tl.Y);
        _overlay.Children.Add(_selRect);
        double hsz = Px(10);
        var handles = HandlesOf(a);
        for (int i = 0; i < handles.Count; i++)
        {
            var o = ToOverlay(handles[i]);
            bool zoomHandle = a.Str("type") == "magnifier" && i == 4;
            Shape sq = zoomHandle
                ? new Ellipse { Width = hsz * 1.2, Height = hsz * 1.2, Fill = Theme.Accent, Stroke = Brushes.White, StrokeThickness = Px(1.5), IsHitTestVisible = false, ToolTip = Loc.L("Zoom ändern", "Change zoom") }
                : new Rectangle { Width = hsz, Height = hsz, Fill = Brushes.White, Stroke = Theme.Accent, StrokeThickness = Px(1.5), RadiusX = Px(2), RadiusY = Px(2), IsHitTestVisible = false };
            Canvas.SetLeft(sq, o.X - sq.Width / 2); Canvas.SetTop(sq, o.Y - sq.Height / 2);
            _overlay.Children.Add(sq); _handleShapes.Add(sq);
        }
    }

    void SyncColorTo(JsonObject a)
    {
        _syncingColor = true;
        string? shown = a.Str("type") == "highlight" ? a.Obj("style")?.Str("hue") ?? HighlightYellow : a.Str("type") == "spotlight" ? null : a.Obj("style")?.Str("color");
        if (shown != null) { ShowColor(shown); _color = shown; }
        int w = a.Str("type") == "spotlight" ? DimToWidth(a.Obj("style")?.Dbl("dim", 0.55) ?? 0.55) : (int)(a.Obj("style")?.Dbl("width", 4) ?? 4);
        _strokeBtns.OrderBy(b => Math.Abs((int)b.Tag - w)).FirstOrDefault()?.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true);
        _syncingColor = false;
    }

    /// <summary>Strichstärke steuert beim Spotlight die Abdunklung: dünn 0,4 · mittel 0,55 · dick 0,7.</summary>
    static double WidthToDim(int w) => w <= 2 ? 0.4 : w >= 7 ? 0.7 : 0.55;
    static int DimToWidth(double d) => d <= 0.45 ? 2 : d >= 0.65 ? 7 : 4;

    /// <summary>Griff der ausgewählten Zeichnung unter dem Bildpunkt (-1 = keiner).</summary>
    int HandleAt(JsonObject a, Point p)
    {
        double tol = Px(9) / Math.Max(0.05, _currentMeta!.Scale);
        var hs = HandlesOf(a);
        for (int i = 0; i < hs.Count; i++) if ((hs[i] - p).Length <= tol) return i;
        return -1;
    }

    /// <summary>
    /// Trifft der Punkt die ausgewählte Zeichnung so, dass Ziehen sie verschiebt? Auch bei aktivem Zeichenwerkzeug – außer dort, wo man
    /// leicht über ihr weiterzeichnet (Freihand, Hervorheben) oder Flächen unkenntlich macht.
    /// </summary>
    int GrabPart(JsonObject a, Point p) => _tool is "freehand" or "highlight" or "redact" or "pixelate" or "blur" or "crop" ? 0 : AnnotationGeometry.Hit(a, PF(p), (float)(8 / Math.Max(0.05, _currentMeta!.Scale)));

    /// <summary>Mauszeiger, der zeigt, was ein Klick hier tut.</summary>
    Cursor CursorAt(Point p)
    {
        if (_view.Session.ReadOnly) return Cursors.Arrow;
        if (SelectedAnnotation() is { } sel)
        {
            int h = HandleAt(sel, p);
            if (h >= 0) return sel.Str("type") is "arrow" or "line" || h > 3 ? Cursors.Hand : h % 2 == 0 ? Cursors.SizeNWSE : Cursors.SizeNESW;
            if (GrabPart(sel, p) > 0) return Cursors.SizeAll;
        }
        if (_tool == "select") return HitAnnotation(p).ann != null ? Cursors.SizeAll : Cursors.Arrow;
        return _tool == "text" ? Cursors.IBeam : Cursors.Cross;
    }

    void OverlayDown(object sender, MouseButtonEventArgs e)
    {
        if (_currentMeta == null) return;
        // ein Klick neben das Eingabefeld übernimmt den Text – und beginnt nicht gleich den nächsten
        if (_typing != null) { EndTyping(); e.Handled = true; return; }
        var pos = e.GetPosition(_overlay);
        if (PipetteAt(pos)) return;
        if (_view.Session.ReadOnly) { if (e.ClickCount == 2) OpenLightbox(); return; }
        var p = ToImage(pos);
        void Grab(int part) { _movePart = part; _moveFrom = p; _overlay.CaptureMouse(); }
        // Die Auswahl bleibt greifbar, auch wenn ein Zeichenwerkzeug aktiv ist
        if (SelectedAnnotation() is { } sel)
        {
            if (HandleAt(sel, p) is var h and >= 0) { _handle = h; _handleGeom = sel["geom"]?.DeepClone(); _overlay.CaptureMouse(); return; }
            if (_tool != "select" && GrabPart(sel, p) is var grab and > 0)
            {
                if (sel.Str("type") is "text" or "callout" && (e.ClickCount == 2 || _tool == "text")) { EditAnnotationText(sel); return; }
                Grab(grab);
                return;
            }
        }
        if (_tool == "select")
        {
            var (hit, part) = HitAnnotation(p);
            _selAnn = hit?.Str("id");
            DrawSelection();
            if (hit == null) { if (e.ClickCount == 2) OpenLightbox(); return; }
            SyncColorTo(hit);
            if (e.ClickCount == 2 && hit.Str("type") is "text" or "callout") { EditAnnotationText(hit); return; }
            if (e.ClickCount == 2 && hit.Str("type") == "badge") { ToggleBadgeAuto(hit); return; }
            Grab(part);
            return;
        }
        _dragStart = pos;
        if (_tool == "stamp")
        {
            AddAnnotation("stamp", new JsonArray((int)p.X, (int)p.Y, Math.Max(32, _fontSize * 2.4)), _stamp);
            _dragStart = null;
            return;
        }
        if (_tool == "badge")
        {
            // Nummern zählen automatisch (auto); der Text wird beim Speichern neu vergeben (Annotations.Renumber)
            AddAnnotation("badge", new JsonArray((int)p.X, (int)p.Y), "1");
            _dragStart = null;
            return;
        }
        if (_tool == "text")
        {
            _dragStart = null;
            // vorhandenen Text anklicken ändert ihn, sonst entsteht an der Stelle ein neuer
            if (HitAnnotation(p).ann is { } old && old.Str("type") is "text" or "callout") { _selAnn = old.Str("id"); SyncColorTo(old); DrawSelection(); EditAnnotationText(old); return; }
            if (Sel is not { } step) return;
            string frame = _currentMeta.FrameId;
            e.Handled = true;   // sonst nimmt der Klick dem neuen Feld den Fokus wieder weg
            TypeOnImage(new Rect(pos, new Size(0, 0)), "", _fontSize * _currentMeta.Scale, MarkBrush(_color), t => AddAnnotation("text", new JsonArray((int)p.X, (int)p.Y), t, at: (step, frame)));
            return;
        }
        var stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_color));
        if (_tool == "freehand") _freePts = new() { PF(p) };
        if (_selAnn != null) { _selAnn = null; DrawSelection(); }
        _rubber = _tool switch
        {
            "arrow" or "line" => new Line { Stroke = stroke, StrokeThickness = _stroke },
            "freehand" => new Polyline { Stroke = stroke, StrokeThickness = _stroke, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Points = new PointCollection { pos } },
            "ellipse" => new Ellipse { Stroke = stroke, StrokeThickness = _stroke },
            "redact" => new Rectangle { Fill = Brushes.Black, Stroke = Brushes.Black, StrokeThickness = 1 },
            "pixelate" or "blur" => new Rectangle { Fill = new DrawingBrush { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, Px(12), Px(12)), ViewportUnits = BrushMappingMode.Absolute, Drawing = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(150, 120, 125, 135)), null, new RectangleGeometry(new Rect(0, 0, 1, 1))) }, Stroke = Brushes.Gray, StrokeThickness = Px(1) },
            "crop" => new Rectangle { Stroke = Theme.Accent, StrokeThickness = Px(2), StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)) },
            "highlight" => new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(90, ((SolidColorBrush)stroke).Color.R, ((SolidColorBrush)stroke).Color.G, ((SolidColorBrush)stroke).Color.B)) },
            "spotlight" => new Rectangle { Stroke = Brushes.White, StrokeThickness = Px(1.5), StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) },
            "magnifier" => new Rectangle { Stroke = stroke, StrokeThickness = Px(2), StrokeDashArray = new DoubleCollection { 2, 2 } },
            _ => new Rectangle { Stroke = stroke, StrokeThickness = _stroke }
        };
        _overlay.Children.Add(_rubber);
        _overlay.CaptureMouse();
    }

    void OverlayMove(object sender, MouseEventArgs e)
    {
        if (_handle >= 0 && _currentMeta != null && _selAnn != null && AnnotationsFor(_currentMeta.FrameId).FirstOrDefault(x => x.Str("id") == _selAnn) is { } ha)
        {
            // Vorschau der neuen Größe über den Auswahlrahmen
            var probe = new JsonObject { ["type"] = ha.Str("type"), ["geom"] = _handleGeom?.DeepClone(), ["style"] = ha.Obj("style")?.DeepClone() };
            probe["geom"] = AnnotationGeometry.Resized(probe, _handle, PF(ToImage(e.GetPosition(_overlay))));
            if (Bounds(probe) is Rect nb && _selRect != null)
            {
                var tl = ToOverlay(nb.TopLeft); var br = ToOverlay(nb.BottomRight);
                Canvas.SetLeft(_selRect, tl.X); Canvas.SetTop(_selRect, tl.Y); _selRect.Width = Math.Max(4, br.X - tl.X); _selRect.Height = Math.Max(4, br.Y - tl.Y);
            }
            return;
        }
        if (_moveFrom != null && _selRect != null && _currentMeta != null)
        {
            var p = ToImage(e.GetPosition(_overlay));
            double dx = (p.X - _moveFrom.Value.X) * _currentMeta.Scale, dy = (p.Y - _moveFrom.Value.Y) * _currentMeta.Scale;
            Canvas.SetLeft(_selRect, _selBase.X + dx); Canvas.SetTop(_selRect, _selBase.Y + dy);
            return;
        }
        if (_currentMeta != null && !_pipette && _dragStart == null && e.LeftButton == MouseButtonState.Released) _overlay.Cursor = CursorAt(ToImage(e.GetPosition(_overlay)));
        if (_dragStart == null || _rubber == null) return;
        var a = _dragStart.Value; var b = e.GetPosition(_overlay);
        if (_rubber is Polyline pl && _freePts != null)
        {
            if ((pl.Points[^1] - b).Length >= Px(2)) { pl.Points.Add(b); _freePts.Add(PF(ToImage(b))); }
            return;
        }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) b = Constrain(a, b);
        if (_rubber is Line l) { l.X1 = a.X; l.Y1 = a.Y; l.X2 = b.X; l.Y2 = b.Y; }
        else { Canvas.SetLeft(_rubber, Math.Min(a.X, b.X)); Canvas.SetTop(_rubber, Math.Min(a.Y, b.Y)); _rubber.Width = Math.Abs(b.X - a.X); _rubber.Height = Math.Abs(b.Y - a.Y); }
    }

    void OverlayUp(object sender, MouseButtonEventArgs e)
    {
        // Vor dem Freigeben lesen: danach zählt, wo der Zeiger inzwischen ist – nicht mehr, wo losgelassen wurde
        var endPos = e.GetPosition(_overlay);
        if (_handle >= 0)
        {
            _overlay.ReleaseMouseCapture();
            int hi = _handle; _handle = -1;
            var p = ToImage(endPos);
            if (_selAnn is { } rid && _handleGeom != null)
            {
                var start = _handleGeom.DeepClone();
                Change(ed => { if (AnnotationEdit(ed, rid) is { } x) { var probe = new JsonObject { ["type"] = x.Str("type"), ["geom"] = start, ["style"] = x.Obj("style")?.DeepClone() }; x["geom"] = AnnotationGeometry.Resized(probe, hi, PF(p)); } }, refill: false);
            }
            return;
        }
        if (_moveFrom != null)
        {
            _overlay.ReleaseMouseCapture();
            var p = ToImage(endPos);
            var d = p - _moveFrom.Value; _moveFrom = null;
            if (_selAnn != null && (Math.Abs(d.X) >= 1 || Math.Abs(d.Y) >= 1)) MoveAnnotation(_selAnn, d.X, d.Y, _movePart);
            else DrawSelection();
            return;
        }
        if (_dragStart == null) return;
        _overlay.ReleaseMouseCapture();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) endPos = Constrain(_dragStart.Value, endPos);
        var a = ToImage(_dragStart.Value); var b = ToImage(endPos);
        _dragStart = null; _rubber = null;
        if (_tool == "freehand")
        {
            var pts = _freePts; _freePts = null;
            if (pts == null || pts.Count < 2 || Math.Max(pts.Max(q => q.X) - pts.Min(q => q.X), pts.Max(q => q.Y) - pts.Min(q => q.Y)) < 3) { ShowStep(); return; }
            AddAnnotation("freehand", AnnotationGeometry.Simplify(pts), null);
            return;
        }
        if (Math.Abs(b.X - a.X) < 3 && Math.Abs(b.Y - a.Y) < 3) { ShowStep(); return; }
        int x = (int)Math.Min(a.X, b.X), y = (int)Math.Min(a.Y, b.Y), w = (int)Math.Abs(b.X - a.X), h = (int)Math.Abs(b.Y - a.Y);
        switch (_tool)
        {
            case "redact" or "pixelate" or "blur": AddImageRedaction(x, y, w, h, _tool is "pixelate" or "blur" ? _tool : "black"); return;
            case "callout": AddCallout(x, y, w, h); return;
            case "crop": SetCrop(x, y, w, h); return;
            case "arrow" or "line": AddAnnotation(_tool, new JsonArray((int)a.X, (int)a.Y, (int)b.X, (int)b.Y), null); return;
            case "spotlight": AddAnnotation("spotlight", new JsonArray(x, y, w, h), null, new JsonObject { ["dim"] = WidthToDim(_stroke) }); return;
            case "magnifier":
                {
                    if (w < 8 || h < 8 || _currentMeta == null) { ShowStep(); return; }
                    // Linse im sichtbaren Ausschnitt platzieren (Rechnung relativ zum Ausschnitt, dann zurückverschieben)
                    var sr = _currentMeta.SourceRect;
                    var rel = AnnotationGeometry.NewMagnifier(new System.Drawing.RectangleF(x - sr.X, y - sr.Y, w, h), new System.Drawing.Size(sr.Width, sr.Height));
                    var mag = AnnotationGeometry.Moved(new JsonObject { ["type"] = "magnifier", ["geom"] = rel }, sr.X, sr.Y)!;
                    AddAnnotation("magnifier", mag, null, new JsonObject { ["shape"] = "round" });
                    return;
                }
            default: AddAnnotation(_tool, new JsonArray(x, y, w, h), null); return;
        }
    }

    /// <summary>Umschalt beim Zeichnen: Linien in 45°-Schritten, Rahmen und Ellipsen quadratisch.</summary>
    Point Constrain(Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        if (_tool is "arrow" or "line")
        {
            double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4), len = Math.Sqrt(dx * dx + dy * dy);
            return new Point(a.X + Math.Cos(ang) * len, a.Y + Math.Sin(ang) * len);
        }
        if (_tool is "rect" or "ellipse" or "highlight" or "spotlight" or "callout")
        {
            double m = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + Math.Sign(dx == 0 ? 1 : dx) * m, a.Y + Math.Sign(dy == 0 ? 1 : dy) * m);
        }
        return b;
    }

    /// <summary>Freihandstriche in der Reihenfolge, in der sie entstanden: Sie bleiben unausgewählt, damit man gleich weiterschreiben kann.</summary>
    readonly List<string> _ink = new();

    /// <summary>Was Entf löscht: die ausgewählte Zeichnung, mit dem Freihandstift in der Hand sonst den letzten Strich auf diesem Bild.</summary>
    string? MarkToDelete => _selAnn ?? (_tool == "freehand" && _currentMeta is { } m ? _ink.LastOrDefault(id => AnnotationsFor(m.FrameId).Any(x => x.Str("id") == id)) : null);

    /// <summary>
    /// Neue Zeichnung; sie ist danach ausgewählt. <paramref name="at"/>: Schritt und Bild, zu denen sie gehört, wenn inzwischen ein anderer
    /// Schritt gewählt sein kann (Text, der beim Wechsel noch im Eingabefeld stand).
    /// </summary>
    void AddAnnotation(string type, JsonNode geom, string? text, JsonObject? extraStyle = null, (ViewStep step, string frame)? at = null)
    {
        var s = at?.step ?? Sel;
        if (s == null || (at?.frame ?? _currentMeta?.FrameId) is not { } frame) return;
        string color = _color; int width = _stroke, fontSize = _fontSize;
        var toolStyle = ToolStyleFor(type);
        Change(e =>
        {
            var arr = e["annotations"] as JsonArray ?? new JsonArray();
            var style = new JsonObject { ["color"] = color, ["width"] = width, ["fontSize"] = fontSize };
            foreach (var kv in toolStyle ?? new JsonObject()) style[kv.Key] = kv.Value?.DeepClone();
            foreach (var kv in extraStyle ?? new JsonObject()) style[kv.Key] = kv.Value?.DeepClone();
            string id = NextId(e, "annotations", "a");
            var a = new JsonObject { ["id"] = id, ["frame"] = frame, ["anchor"] = s.Anchor, ["type"] = type, ["geom"] = geom, ["style"] = style };
            if (text != null) a["text"] = text;
            if (type == "badge") a["auto"] = true;
            arr.Add(a); e["annotations"] = arr;
            if (type == "badge") Annotations.Renumber(e, frame);
            // Freihand: gleich weiterschreiben, ohne den letzten Strich zu greifen
            if (frame == _currentMeta?.FrameId) _selAnn = type == "freehand" ? null : id;
            if (type == "freehand") _ink.Add(id);
        }, refill: false);
        if (Sel?.Anchor != s.Anchor) InvalidateThumb(s);
        _status.Text = type switch
        {
            "magnifier" => Loc.L("Lupe eingefügt – Linse und Quelle lassen sich getrennt verschieben, der runde Griff ändert den Zoom.", "Magnifier added – lens and source can be moved separately, the round handle changes the zoom."),
            "spotlight" => Loc.L("Spotlight eingefügt – die Strichstärke bestimmt, wie stark der Rest abgedunkelt wird.", "Spotlight added – the stroke width sets how much the rest is dimmed."),
            _ => _status.Text
        };
    }

    JsonObject? AnnotationEdit(JsonObject edits, string id) => (edits.Arr("annotations") ?? new JsonArray()).OfType<JsonObject>().FirstOrDefault(x => x.Str("id") == id);

    void MoveAnnotation(string id, double dx, double dy, int part = 1) => Change(e =>
    {
        if (AnnotationEdit(e, id) is not { } a) return;
        a["geom"] = AnnotationGeometry.Moved(a, (float)dx, (float)dy, part);
    }, refill: false);

    void RecolorSelected(string hex)
    {
        if (_selAnn is not { } id) return;
        Change(e => { if (AnnotationEdit(e, id) is { } a) { var st = a.Obj("style") ?? new JsonObject(); st[a.Str("type") == "highlight" ? "hue" : "color"] = hex; a["style"] = st; } }, refill: false);
    }

    void RestrokeSelected(int width, int fontSize)
    {
        if (_selAnn is not { } id) return;
        Change(e =>
        {
            if (AnnotationEdit(e, id) is not { } a) return;
            var st = a.Obj("style") ?? new JsonObject();
            st["width"] = width; st["fontSize"] = fontSize;
            if (a.Str("type") == "spotlight") st["dim"] = WidthToDim(width);
            a["style"] = st;
        }, refill: false);
    }

    // ---------------- Zuschneiden ----------------

    void SetCrop(int x, int y, int w, int h)
    {
        var s = Sel; if (s == null) return;
        if (w < 32 || h < 32) { _status.Text = Loc.L("Der Ausschnitt ist zu klein (mindestens 32 × 32 Pixel).", "The selection is too small (at least 32 × 32 pixels)."); return; }
        Change(e => StepEdit(e, s.Anchor)["crop"] = new JsonArray(x, y, w, h), refill: false);
        SelectTool("select");
        _zoom.FitNow();
        _status.Text = Loc.F("Zugeschnitten ({0} × {1}) – rückgängig mit Strg+Z oder „Zuschnitt entfernen“.", "Cropped ({0} × {1}) – undo with Ctrl+Z or “Remove crop”.", w, h);
    }

    void RemoveCrop(ViewStep s) => Change(e => StepEdit(e, s.Anchor).Remove("crop"), refill: false);

    /// <summary>Überträgt den Zuschnitt des gewählten Schritts auf alle Schritte mit Bildern desselben Monitors.</summary>
    void CropToAll()
    {
        var s = Sel; if (s == null || _view.CropFor(s) is not { } c) return;
        var m = s.Monitor ?? s.Json.Obj("position")?.Str("m");
        var targets = _view.All.Where(x => x.PreFrame != null && (m == null || (x.Monitor ?? x.Json.Obj("position")?.Str("m")) == m || x.Monitor == null)).ToList();
        _view.SnapshotBefore = "cropAll";
        Change(e => { foreach (var t in targets) StepEdit(e, t.Anchor)["crop"] = new JsonArray(c.X, c.Y, c.Width, c.Height); });
        _status.Text = Loc.N(targets.Count, "Zuschnitt auf 1 Schritt übertragen – rückgängig mit Strg+Z.", "Zuschnitt auf {0} Schritte übertragen – rückgängig mit Strg+Z.", "Crop applied to 1 step – undo with Ctrl+Z.", "Crop applied to {0} steps – undo with Ctrl+Z.");
    }

    // ---------------- Großansicht ----------------

    /// <summary>Bild eines Listeneintrags in voller Auflösung mit allen Markierungen.</summary>
    (BitmapSource img, string caption)? LightboxItem(int i)
    {
        if (i < 0 || i >= _list.Items.Count || ((ListBoxItem)_list.Items[i]).Tag is not ViewStep s) return null;
        string variant = i == _list.SelectedIndex && _variantOverride != null ? _variantOverride : DefaultVariant(s);
        using var img = StepImages.Render(_view, s, _display == "crop" ? "crop" : variant, "original", annotate: true, viewMode: _display == "window" ? "window" : "screen", authorAnnotations: true, stepLabel: StepLabel(s))
            ?? StepImages.Render(_view, s, "before", "original", authorAnnotations: true);
        if (img == null) return null;
        // „Schritt 3 von 11“; mit Kapitelnummern („2.3“) oder außerhalb der Anleitung nur der Name
        string name = int.TryParse(_view.GuideNumber(s), out int k) ? Loc.F("Schritt {0} von {1}", "Step {0} of {1}", k, _view.GuideStepCount) : _view.StepName(s);
        return (U.ToSource(img.Bitmap), name + "  ·  " + (s.AuthorTitle ?? s.Title));
    }

    void OpenLightbox()
    {
        if (_list.SelectedIndex < 0) return;
        var lb = new ImageLightbox(LightboxItem, _list.SelectedIndex, _list.Items.Count) { Owner = this };
        lb.IndexChanged += i => { if (i >= 0 && i < _list.Items.Count) SelectOnly((ListBoxItem)_list.Items[i]); };
        lb.ShowDialog();
    }

    // ---------------- Rechtsklick ins Bild ----------------

    /// <summary>Rechtsklick: auf eine Zeichnung deren Menü, sonst das Menü des Bilds.</summary>
    void OverlayMenu(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_currentMeta == null) return;
        EndTyping();
        var hit = _view.Session.ReadOnly ? null : HitAnnotation(ToImage(e.GetPosition(_overlay))).ann;
        if (hit != null) { _selAnn = hit.Str("id"); SyncColorTo(hit); DrawSelection(); }
        OpenMenu(_overlay, hit != null ? MarkMenu(hit) : StageMenu(), PlacementMode.MousePoint);
    }

    /// <summary>Was mit einer Zeichnung geht: Text, Kopie, Stil übertragen, löschen.</summary>
    List<object> MarkMenu(JsonObject a)
    {
        string type = a.Str("type") ?? "", id = a.Str("id") ?? "";
        var items = new List<object>();
        if (type is "text" or "callout") items.Add(U.Mi(Loc.L("Text ändern", "Edit text"), Loc.L("Doppelklick", "Double-click"), () => EditAnnotationText(a), Theme.IEdit));
        if (type == "badge") items.Add(U.Mi(a.Bool("auto") ? Loc.L("Feste Beschriftung …", "Fixed label …") : Loc.L("Wieder automatisch zählen", "Count automatically again"), null, () => ToggleBadgeAuto(a), Theme.IEdit));
        if (type == "badge" && a.Bool("auto")) items.Add(U.Mi(Loc.L("Ab hier neu zählen bei …", "Restart counting here at …"), null, () => RestartBadge(a)));
        items.Add(Item("copyMark")); items.Add(Item("dupMark"));
        items.Add(U.Mi(Loc.F("Stil auf alle Zeichnungen „{0}“ übertragen", "Apply style to all “{0}” drawings", ToolName(type)), null, () => ApplyStyleToAll(id)));
        items.Add(Sep());
        items.Add(Item("deleteMark", Loc.L("Löschen", "Delete")));
        return items;
    }

    void DeleteSelectedOrAll()
    {
        if (MarkToDelete is { } id)
        {
            _selAnn = null; _ink.Remove(id);
            Change(e => { if (e["annotations"] is JsonArray arr && AnnotationEdit(e, id) is { } a) { arr.Remove(a); if (a.Str("type") == "badge") Annotations.Renumber(e, a.Str("frame") ?? ""); } }, refill: false);
            _status.Text = Loc.L("Zeichnung gelöscht – rückgängig mit Strg+Z", "Drawing deleted – undo with Ctrl+Z");
            return;
        }
        if (_currentMeta == null || !AnnotationsFor(_currentMeta.FrameId).Any()) { _status.Text = Loc.L("Dieses Bild hat keine Zeichnungen.", "This image has no drawings."); return; }
        if (Msg.Show(Loc.L("Alle Zeichnungen dieses Bildes löschen?", "Delete all drawings in this image?"), Loc.L("Zeichnungen", "Drawings"), MessageBoxButton.YesNo, MessageBoxImage.Question, yes: Loc.L("Alle löschen", "Delete all"), no: Loc.L("Abbrechen", "Cancel")) == MessageBoxResult.Yes) ClearAnnotations();
    }
}
