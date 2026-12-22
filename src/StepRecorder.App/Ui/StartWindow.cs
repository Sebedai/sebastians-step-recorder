using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using StepRecorder.Capture;
using StepRecorder.Data;
using StepRecorder.Native;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Startfenster als kleine Windows-11-App (WPF-UI, Mica, eigene Titelleiste) mit linker Navigation:
/// „Neue Aufnahme“ (ein Klick startet, darunter „Zuletzt“), „Aufnahmen“, „Einstellungen“, „Hilfe“.
/// </summary>
sealed partial class StartWindow : Wpf.Ui.Controls.FluentWindow
{
    public StartWindow()
    {
        Title = AppInfo.DisplayName;
        Theme.Prepare(this);
        var wa = Theme.ActiveWorkArea();
        Width = Math.Min(1080, wa.Width - 24); Height = Math.Min(720, wa.Height - 24);
        MinWidth = Math.Min(640, wa.Width - 24); MinHeight = Math.Min(460, wa.Height - 24);
        WindowStartupLocation = WindowStartupLocation.CenterScreen; ResizeMode = ResizeMode.CanResize;
        WindowPlacer.Attach(this, "start");
        AllowDrop = true;
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0 && Session.LooksLikeSession(f[0])) UiApp.Instance.OpenViewer(f[0]); };

        // Fenster: Windows-Titelleiste (WPF-UI), darunter Navigation links und die Seite rechts
        var titleBar = new Wpf.Ui.Controls.TitleBar { Title = AppInfo.DisplayName, Icon = new Wpf.Ui.Controls.ImageIcon { Source = Theme.LogoImage(32), Width = 16, Height = 16 } };
        var body = new DockPanel();
        var nav = BuildNav();
        DockPanel.SetDock(nav, Dock.Left); body.Children.Add(nav); body.Children.Add(_pageHost);
        var frame = new DockPanel();
        DockPanel.SetDock(titleBar, Dock.Top); frame.Children.Add(titleBar); frame.Children.Add(body);
        Content = frame;
        _newPage = BuildNewPage();
        ShowPage("new");

        SizeChanged += (_, _) => AdaptNav();
        PreviewKeyDown += (_, e) =>
        {
            // Eingabe startet – auch, wenn gerade der Zweck gewählt wurde; nur nicht aus einem Feld, einer Liste oder von einem Knopf aus
            if (e.Key == Key.Enter && _page == "new" && Keyboard.FocusedElement is not (TextBox or Button or ComboBox or ComboBoxItem)) { Begin(ScopeMode.Screen); e.Handled = true; }
            if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control) { RecordingPicker.Open(this); e.Handled = true; }
            if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control) { ShowPage("sessions"); e.Handled = true; }
        };
        Activated += (_, _) => { if (_page == "new") RefreshNewPage(); };
    }

    protected override void OnClosed(EventArgs e) { base.OnClosed(e); UiApp.Instance.MaybeShutdown(); }
}

/// <summary>Auswahl, welche Eingabearten aufgezeichnet werden (Mausgruppe oben, Tastaturgruppe unten).</summary>
static class RecordChoice
{
    /// <summary>Baut die Auswahl; jede Änderung wird in <paramref name="target"/> geschrieben und <paramref name="changed"/> gemeldet.</summary>
    public static FrameworkElement Build(Dictionary<string, bool> target, Action? changed)
    {
        var col = new StackPanel();
        var warn = U.Text(Loc.L("Alles ausgeschaltet – es entstehen nur noch Bilder bei Bildschirmänderungen.", "Everything is switched off – only images of screen changes will be created."), Theme.FsHint, fg: Theme.Warn, margin: new Thickness(0, 4, 0, 0));
        void UpdWarn() => warn.Visibility = RecordingOptions.Channels.All(c => !target.GetValueOrDefault(c.key, true)) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (group, glyph, keys) in new[] { (Loc.L("Maus", "Mouse"), Theme.IMouse, new[] { "clicks", "wheel", "moves" }), (Loc.L("Tastatur", "Keyboard"), Theme.IKeyboard, new[] { "typing", "hotkeys", "keys" }) })
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            var head = U.Row(U.Icon(glyph, 14, Theme.Muted), U.Text(group, Theme.FsHint, true, Theme.Fg2, new Thickness(8, 0, 0, 0)));
            head.VerticalAlignment = VerticalAlignment.Top; head.Margin = new Thickness(0, 9, 0, 0);
            grid.Children.Add(head);
            for (int i = 0; i < keys.Length; i++)
            {
                var (key, name, hint) = RecordingOptions.Channels.First(c => c.key == keys[i]);
                var cb = new CheckBox { IsChecked = target.GetValueOrDefault(key, true), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0) };
                var text = U.Col(U.Text(name, Theme.FsBody, true), U.Text(hint, Theme.FsCaption, fg: Theme.Muted, margin: new Thickness(0, 2, 0, 0)));
                var item = new DockPanel();
                DockPanel.SetDock(cb, Dock.Left); item.Children.Add(cb); item.Children.Add(text);
                var box = new Border { Child = item, Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, 8, 0), CornerRadius = new CornerRadius(Theme.RControl), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = hint };
                box.MouseEnter += (_, _) => box.Background = Theme.HoverBg;
                box.MouseLeave += (_, _) => box.Background = Brushes.Transparent;
                text.MouseLeftButtonUp += (_, _) => cb.IsChecked = cb.IsChecked != true;
                void Set() { target[key] = cb.IsChecked == true; UpdWarn(); changed?.Invoke(); }
                cb.Checked += (_, _) => Set(); cb.Unchecked += (_, _) => Set();
                Grid.SetColumn(box, i + 1); grid.Children.Add(box);
            }
            col.Children.Add(grid);
        }
        col.Children.Add(warn);
        UpdWarn();
        return col;
    }

    /// <summary>Kurzfassung für eine Zeile: „alles“ oder was fehlt.</summary>
    public static void Summary(TextBlock t, Dictionary<string, bool> rec)
    {
        var off = RecordingOptions.Channels.Where(c => !rec.GetValueOrDefault(c.key, true)).Select(c => c.name).ToList();
        var on = RecordingOptions.Channels.Where(c => rec.GetValueOrDefault(c.key, true)).Select(c => c.name).ToList();
        t.Inlines.Clear();
        t.Inlines.Add(new System.Windows.Documents.Run(Loc.L("Aufgezeichnet: ", "Recorded: ")) { FontWeight = FontWeights.SemiBold });
        t.Inlines.Add(new System.Windows.Documents.Run(off.Count == 0 ? Loc.L("alles – ", "everything – ") + string.Join(", ", on) : on.Count == 0 ? Loc.L("keine Eingaben", "no input") : string.Join(", ", on)));
        if (off.Count > 0 && on.Count > 0)
        {
            t.Inlines.Add(new System.Windows.Documents.Run(Loc.L("   ·   Nicht: ", "   ·   Not: ")) { FontWeight = FontWeights.SemiBold, Foreground = Theme.Warn });
            t.Inlines.Add(new System.Windows.Documents.Run(string.Join(", ", off)) { Foreground = Theme.Warn });
        }
    }
}

/// <summary>Hinweis-Pille für die Auswahl-Overlays.</summary>
static class OverlayUi
{
    public static Brush PillBg => Theme.Night.Pill;
    public static Brush DarkLine => Theme.Night.Line;

    public static Border Pill(string glyph, string text)
    {
        var row = U.Row(U.Icon(glyph, 16, Theme.Night.Fg), U.Text(text, Theme.FsBody, false, Theme.Night.Fg, new Thickness(10, 0, 16, 0)), U.Kbd("Esc", Theme.Night.Chip, Theme.Night.Fg, Theme.Night.Line), U.Text(Loc.L("abbrechen", "cancel"), Theme.FsHint, false, Theme.Night.Muted, new Thickness(2, 0, 0, 0)));
        foreach (var c in row.Children.OfType<FrameworkElement>()) c.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Background = PillBg, BorderBrush = Theme.Night.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RCard), Padding = new Thickness(20, 11, 20, 11), Child = row,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 48), Effect = Theme.Shadow(24, 4, 0.4)
        };
    }

    public static Border Label(TextBlock t)
    {
        t.Foreground = Theme.Night.Fg; t.FontSize = Theme.FsHint; t.LineHeight = 19;
        return new Border { Background = PillBg, BorderBrush = Theme.Night.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Theme.RControl), Padding = new Thickness(12, 7, 12, 8), Child = t };
    }
}

/// <summary>Fensterauswahl: Bildschirm abgedunkelt, Fenster unter der Maus hervorgehoben; Klick wählt die Anwendung.</summary>
sealed class WindowPicker : Window
{
    readonly Rectangle _hl = new() { StrokeThickness = 3, RadiusX = 8, RadiusY = 8, Fill = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)) };
    readonly TextBlock _labelText = new();
    readonly Border _label;
    readonly Canvas _canvas = new();
    (nint hwnd, uint pid, string process)? _result, _current;
    readonly System.Drawing.Rectangle _virt;
    double _scale = 1;

    WindowPicker()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)); Topmost = true; ShowInTaskbar = false; Cursor = Cursors.Cross;
        FontFamily = Theme.UiFont;
        _hl.Stroke = Theme.Accent;
        _label = OverlayUi.Label(_labelText);
        _virt = ScreenGrabber.VirtualScreen(ScreenGrabber.GetMonitors());
        _canvas.Children.Add(_hl); _canvas.Children.Add(_label);
        Content = new Grid { Children = { _canvas, OverlayUi.Pill(Theme.IPointer, Loc.L("Anwendung anklicken, die aufgenommen werden soll", "Click the application to record")) } };
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowPos(h, -1, _virt.X, _virt.Y, _virt.Width, _virt.Height, 0x0040);
            _scale = PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1;
        };
        MouseMove += (_, _) => Track();
        MouseLeftButtonDown += (_, _) => { _result = _current; DialogResult = _result != null; };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) DialogResult = false; };
    }

    void Track()
    {
        Win32.GetCursorPos(out var p);
        nint own = new WindowInteropHelper(this).Handle;
        nint found = 0;
        Win32.EnumWindows((h, _) =>
        {
            if (h == own || !Win32.IsWindowVisible(h) || Win32.IsIconic(h)) return true;
            Win32.GetWindowThreadProcessId(h, out uint pid);
            if (pid == Environment.ProcessId) return true;
            if (!Win32.GetWindowRect(h, out var r) || r.Width < 50 || r.Height < 30) return true;
            if (p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom && Win32.GetWindowTitle(h).Length > 0) { found = h; return false; }
            return true;
        }, 0);
        if (found == 0) { _current = null; _hl.Visibility = Visibility.Hidden; _label.Visibility = Visibility.Hidden; return; }
        Win32.GetWindowThreadProcessId(found, out uint fpid);
        string proc = System.IO.Path.GetFileName(Win32.GetProcessPath(fpid) ?? "?");
        _current = (found, fpid, proc);
        Win32.GetWindowRect(found, out var wr);
        _hl.Visibility = Visibility.Visible; _label.Visibility = Visibility.Visible;
        Canvas.SetLeft(_hl, (wr.Left - _virt.X) / _scale); Canvas.SetTop(_hl, (wr.Top - _virt.Y) / _scale);
        _hl.Width = wr.Width / _scale; _hl.Height = wr.Height / _scale;
        bool excluded = RecordingOptions.DefaultExcluded.Contains(proc, StringComparer.OrdinalIgnoreCase);
        _labelText.Text = Win32.GetWindowTitle(found) + "\n" + Loc.F("{0} · alle Fenster dieser Anwendung", "{0} · all windows of this application", proc) + (excluded ? "\n" + Loc.L("ausgeschlossen – wird nicht aufgezeichnet", "excluded – not recorded") : "");
        Canvas.SetLeft(_label, (wr.Left - _virt.X) / _scale + 12); Canvas.SetTop(_label, (wr.Top - _virt.Y) / _scale + 12);
    }

    public static (nint hwnd, uint pid, string process)? Pick()
    {
        var w = new WindowPicker();
        return w.ShowDialog() == true ? w._result : null;
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
}

/// <summary>
/// Bereichsauswahl: Rechteck aufziehen (mindestens 64×64, auf einem Monitor). Mit Vorgabe (letzter Bereich) im
/// Anpassmodus: Rahmen verschieben, an acht Griffen ziehen, Pfeiltasten (Umschalt: 10 px) – erst Eingabe startet.
/// </summary>
sealed class RegionPicker : Window
{
    readonly Rectangle _sel = new() { StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), Visibility = Visibility.Hidden };
    readonly List<Rectangle> _grips = new();
    readonly TextBlock _sizeText = new();
    readonly Border _size;
    readonly System.Drawing.Rectangle _virt;
    readonly bool _adjust;
    double _scale = 1;
    System.Drawing.Rectangle? _rect, _result;
    Win32.POINT _start;
    int _mode = -1;                       // -1 nichts, 0–7 Griff, 8 neu aufziehen, 9 verschieben
    System.Drawing.Rectangle _orig;

    RegionPicker(System.Drawing.Rectangle? preset)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)); Topmost = true; ShowInTaskbar = false; Cursor = Cursors.Cross;
        FontFamily = Theme.UiFont;
        _sel.Stroke = Theme.Accent;
        _adjust = preset != null; _rect = preset;
        _size = OverlayUi.Label(_sizeText); _size.Visibility = Visibility.Hidden;
        _virt = ScreenGrabber.VirtualScreen(ScreenGrabber.GetMonitors());
        var c = new Canvas { Children = { _sel, _size } };
        for (int i = 0; i < 8; i++) { var g = new Rectangle { Width = 10, Height = 10, Fill = Brushes.White, Stroke = Theme.Accent, StrokeThickness = 1.5, Visibility = Visibility.Hidden, IsHitTestVisible = false }; _grips.Add(g); c.Children.Add(g); }
        string hint = _adjust
            ? Loc.L("Letzten Bereich anpassen: verschieben, an den Griffen ziehen, Pfeiltasten – Eingabe startet, Esc bricht ab", "Adjust the last area: move, drag the handles, arrow keys – Enter starts, Esc cancels")
            : Loc.L("Rechteck aufziehen, das aufgenommen werden soll", "Drag a rectangle to record");
        Content = new Grid { Children = { c, OverlayUi.Pill(Theme.ICrop, hint) } };
        SourceInitialized += (_, _) =>
        {
            SetWindowPos(new WindowInteropHelper(this).Handle, -1, _virt.X, _virt.Y, _virt.Width, _virt.Height, 0x0040);
            _scale = PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1;
        };
        Loaded += (_, _) => { if (_rect != null) Draw(); };
        MouseLeftButtonDown += (_, _) =>
        {
            Win32.GetCursorPos(out _start);
            _mode = Hit(_start);
            if (_mode < 0) _mode = 8;
            _orig = _rect ?? default;
            CaptureMouse();
        };
        MouseMove += (_, _) =>
        {
            Win32.GetCursorPos(out var p);
            if (_mode < 0) { Cursor = Hit(p) switch { 9 => Cursors.SizeAll, 0 or 4 => Cursors.SizeNWSE, 2 or 6 => Cursors.SizeNESW, 1 or 5 => Cursors.SizeNS, 3 or 7 => Cursors.SizeWE, _ => Cursors.Cross }; return; }
            int dx = p.X - _start.X, dy = p.Y - _start.Y;
            var o = _orig;
            _rect = _mode switch
            {
                8 => System.Drawing.Rectangle.FromLTRB(Math.Min(p.X, _start.X), Math.Min(p.Y, _start.Y), Math.Max(p.X, _start.X), Math.Max(p.Y, _start.Y)),
                9 => new System.Drawing.Rectangle(o.X + dx, o.Y + dy, o.Width, o.Height),
                _ => Resize(o, _mode, dx, dy)
            };
            Draw();
        };
        MouseLeftButtonUp += (_, _) =>
        {
            if (_mode < 0) return;
            bool wasNew = _mode == 8;
            _mode = -1; ReleaseMouseCapture();
            if (!_adjust && wasNew) Confirm();      // ohne Vorgabe wie bisher: Loslassen startet
        };
        KeyDown += (_, e) =>
        {
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
            switch (e.Key)
            {
                case Key.Escape: DialogResult = false; break;
                case Key.Enter: Confirm(); break;
                case Key.Left when _rect is { } r: _rect = r with { X = r.X - step }; Draw(); break;
                case Key.Right when _rect is { } r: _rect = r with { X = r.X + step }; Draw(); break;
                case Key.Up when _rect is { } r: _rect = r with { Y = r.Y - step }; Draw(); break;
                case Key.Down when _rect is { } r: _rect = r with { Y = r.Y + step }; Draw(); break;
                default: return;
            }
            e.Handled = true;
        };
    }

    static System.Drawing.Rectangle Resize(System.Drawing.Rectangle o, int grip, int dx, int dy)
    {
        int l = o.Left, t = o.Top, r = o.Right, b = o.Bottom;
        if (grip is 0 or 6 or 7) l += dx;
        if (grip is 2 or 3 or 4) r += dx;
        if (grip is 0 or 1 or 2) t += dy;
        if (grip is 4 or 5 or 6) b += dy;
        return System.Drawing.Rectangle.FromLTRB(Math.Min(l, r), Math.Min(t, b), Math.Max(l, r), Math.Max(t, b));
    }

    static System.Drawing.Point[] GripPoints(System.Drawing.Rectangle r) => new System.Drawing.Point[]
    {
        new(r.Left, r.Top), new(r.Left + r.Width / 2, r.Top), new(r.Right, r.Top), new(r.Right, r.Top + r.Height / 2),
        new(r.Right, r.Bottom), new(r.Left + r.Width / 2, r.Bottom), new(r.Left, r.Bottom), new(r.Left, r.Top + r.Height / 2)
    };

    /// <summary>Griff 0–7, 9 im Rahmen, -1 außerhalb.</summary>
    int Hit(Win32.POINT p)
    {
        if (_rect is not { } r) return -1;
        int tol = (int)Math.Ceiling(8 * _scale);
        var g = GripPoints(r);
        for (int i = 0; i < g.Length; i++) if (Math.Abs(p.X - g[i].X) <= tol && Math.Abs(p.Y - g[i].Y) <= tol) return i;
        return r.Contains(p.X, p.Y) ? 9 : -1;
    }

    void Draw()
    {
        if (_rect is not { } r) return;
        _sel.Visibility = Visibility.Visible; _size.Visibility = Visibility.Visible;
        Canvas.SetLeft(_sel, (r.X - _virt.X) / _scale); Canvas.SetTop(_sel, (r.Y - _virt.Y) / _scale); _sel.Width = r.Width / _scale; _sel.Height = r.Height / _scale;
        bool small = r.Width < RegionMemory.MinSize || r.Height < RegionMemory.MinSize;
        _sizeText.Text = small ? Loc.F("{0} × {1} px – mindestens 64 × 64", "{0} × {1} px – at least 64 × 64", r.Width, r.Height) : $"{r.Width} × {r.Height} px";
        Canvas.SetLeft(_size, (r.X - _virt.X) / _scale); Canvas.SetTop(_size, Math.Max(0, (r.Y - _virt.Y) / _scale - 36));
        var g = GripPoints(r);
        for (int i = 0; i < 8; i++)
        {
            _grips[i].Visibility = _adjust ? Visibility.Visible : Visibility.Hidden;
            Canvas.SetLeft(_grips[i], (g[i].X - _virt.X) / _scale - 5); Canvas.SetTop(_grips[i], (g[i].Y - _virt.Y) / _scale - 5);
        }
    }

    void Confirm()
    {
        if (_rect is not { } r || r.Width < RegionMemory.MinSize || r.Height < RegionMemory.MinSize) { if (_rect != null) Draw(); return; }
        var mons = ScreenGrabber.GetMonitors();
        var mon = RegionMemory.MonitorOf(r, mons) ?? mons.First();
        var cut = System.Drawing.Rectangle.Intersect(r, mon.Bounds);
        if (cut.Width < RegionMemory.MinSize || cut.Height < RegionMemory.MinSize) return;
        _result = cut;
        // für „Letzter Bereich“ merken (relativ zum Monitor)
        try { AppState.Update(s => s.LastRegion = RegionMemory.Save(cut, mon)); } catch { }
        DialogResult = true;
    }

    /// <param name="preset">Vorgabe (z. B. letzter Bereich): öffnet im Anpassmodus, gestartet wird erst mit Eingabe.</param>
    public static System.Drawing.Rectangle? Pick(System.Drawing.Rectangle? preset = null)
    {
        var w = new RegionPicker(preset);
        return w.ShowDialog() == true ? w._result : null;
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
}
