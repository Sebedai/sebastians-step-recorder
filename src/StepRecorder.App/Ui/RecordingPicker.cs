using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StepRecorder.Data;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>Vorschaubilder gespeicherter Aufnahmen – über die Leseschicht, also mit allen Schwärzungen.</summary>
static class Thumbs
{
    /// <summary>Bild laden (dauert beim ersten Mal; im Hintergrund aufrufen). null = es gibt keins.</summary>
    public static BitmapSource? Load(string path, int width = 192)
    {
        try
        {
            if (SessionCatalog.Thumbnail(path, width) is not { } png) return null;
            using var ms = new MemoryStream(png);
            var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit(); bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    /// <summary>Ein Bild im Hintergrund laden und auf der Oberfläche übergeben.</summary>
    public static void LoadAsync(string path, int width, Action<BitmapSource> done)
        => Task.Run(() => Load(path, width)).ContinueWith(t => { if (t.Result is { } src) done(src); }, TaskScheduler.FromCurrentSynchronizationContext());
}

/// <summary>
/// Eine Aufnahme auswählen – mit Bild, Titel und Suche statt über einen Dateidialog, in dem man „manifest.json“ im richtigen Unterordner
/// finden müsste. Gemeinsam für „Öffnen“, „Anhängen“ und „Vergleichen“.
/// </summary>
static class RecordingPicker
{
    /// <param name="heading">Überschrift und Fenstertitel, z. B. „Aufnahme öffnen“.</param>
    /// <param name="action">Beschriftung des Knopfs, z. B. „Öffnen“.</param>
    /// <param name="hint">Ein Satz, was mit der Auswahl geschieht.</param>
    /// <param name="except">Diese Aufnahme nicht anbieten (die gerade bearbeitete).</param>
    /// <param name="archives">Auch .steprec-Dateien anbieten?</param>
    /// <returns>Pfad der gewählten Aufnahme oder null.</returns>
    public static string? Ask(Window owner, string heading, string action, string? hint = null, string? except = null, bool archives = true)
    {
        var w = new DialogWindow
        {
            Title = heading, Width = 640, Height = Math.Min(700, Theme.ActiveWorkArea().Height - 60), MinHeight = 380, MinWidth = 460, ResizeMode = ResizeMode.CanResize, ShowInTaskbar = false,
            Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        Theme.Prepare(w, Theme.Surface);
        string? result = null;
        var all = new List<SessionInfo>();
        var images = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        var metas = new Dictionary<string, TextBlock>(StringComparer.OrdinalIgnoreCase);
        var loaded = new Dictionary<string, BitmapSource?>(StringComparer.OrdinalIgnoreCase);
        var cts = new CancellationTokenSource();
        w.Closed += (_, _) => cts.Cancel();

        var search = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = Loc.L("Titel suchen", "Search titles"), ClearButtonEnabled = true,
            Icon = new Wpf.Ui.Controls.FontIcon { Glyph = Theme.ISearch, FontFamily = Theme.Icons, FontSize = 14 }
        };
        search.Named(Loc.L("Aufnahme suchen", "Search recording"));
        var list = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch, ItemContainerStyle = Theme.Style("StepItem") };
        list.Named(Loc.L("Aufnahmen", "Recordings"));
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        var note = U.Hint(Loc.L("Aufnahmen werden gelesen …", "Reading recordings …")); note.HorizontalAlignment = HorizontalAlignment.Center; note.VerticalAlignment = VerticalAlignment.Center; note.TextAlignment = TextAlignment.Center;

        void Done(string? path) { if (path == null) return; result = path; w.DialogResult = true; }
        string? Chosen() => (list.SelectedItem as ListBoxItem)?.Tag is SessionInfo s ? s.Path : null;
        var ok = U.Primary(action, () => Done(Chosen()));
        ok.IsDefault = true; ok.IsEnabled = false;

        static string Norm(string p) { try { return Path.GetFullPath(p).TrimEnd('\\', '/'); } catch { return p; } }
        void Fill()
        {
            string? keep = Chosen();
            list.Items.Clear(); images.Clear(); metas.Clear();
            var q = SearchQuery.Parse(search.Text);
            foreach (var s in all.Where(s => q.Matches(s.Title + " " + Path.GetFileName(s.Path))))
            {
                var img = new Image { Stretch = Stretch.UniformToFill, Width = 78, Height = 48, Source = loaded.GetValueOrDefault(s.Path) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                images[s.Path] = img;
                var box = new Border { Width = 80, Height = 50, CornerRadius = new CornerRadius(4), Background = Theme.Surface2, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), ClipToBounds = true, Margin = new Thickness(0, 0, 14, 0),
                    Child = new Grid { Children = { U.Icon(s.Archive ? Theme.ILock : Theme.IDoc, 15, Theme.Muted), img } } };
                var meta = metas[s.Path] = U.Meta(string.Join(" · ", RecordingActions.Facts(s)), new Thickness(0, 3, 0, 0));
                var title = new TextBlock { Text = s.Title, FontSize = Theme.FsBody, FontWeight = FontWeights.SemiBold, Foreground = Theme.Fg, TextTrimming = TextTrimming.CharacterEllipsis };
                var text = U.Col(title, meta); text.VerticalAlignment = VerticalAlignment.Center;
                var row = new DockPanel(); DockPanel.SetDock(box, Dock.Left); row.Children.Add(box); row.Children.Add(text);
                var item = new ListBoxItem { Content = row, Tag = s, Padding = new Thickness(12, 7, 12, 7), ToolTip = s.Path };
                item.Named(s.Title, meta.Text);
                list.Items.Add(item);
                if (string.Equals(s.Path, keep, StringComparison.OrdinalIgnoreCase)) item.IsSelected = true;
            }
            if (list.SelectedItem == null && list.Items.Count > 0) list.SelectedIndex = 0;
            if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
            note.Visibility = list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            note.Text = all.Count == 0 ? (except != null ? Loc.L("Es gibt noch keine weitere Aufnahme.", "There is no other recording yet.") : Loc.L("Noch keine Aufnahmen", "No recordings yet"))
                : Loc.F("Nichts gefunden zu „{0}“", "Nothing found for “{0}”", search.Text.Trim());
            ok.IsEnabled = list.SelectedItem != null;
        }

        var ui = TaskScheduler.FromCurrentSynchronizationContext();
        string root = AppPaths.DefaultSessionsFolder();
        var recent = AppSettings.Load().RecentSessions.ToList();
        Task.Run(() => LibraryPage.WithRecent(SessionCatalog.Scan(root, includeArchives: archives, ct: cts.Token), recent)
            .Where(s => !s.Recording && s.State != "unreadable" && (archives || !s.Archive) && (except == null || !string.Equals(Norm(s.Path), Norm(except), StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => s.StartUtc).ToList(), cts.Token).ContinueWith(t =>
        {
            if (cts.IsCancellationRequested) return;
            if (t.IsFaulted) { note.Text = t.Exception?.InnerException?.Message ?? ""; return; }
            all = t.Result; Fill();
            // Bilder und Schrittzahlen nacheinander, von oben nach unten – beim ersten Mal müssen sie erst entstehen
            Task.Run(() =>
            {
                foreach (var s in t.Result)
                {
                    if (cts.IsCancellationRequested) return;
                    var src = Thumbs.Load(s.Path);
                    int? steps = s.GuideSteps ?? SessionCatalog.Details(s.Path)?.GuideSteps;
                    Task.Factory.StartNew(() =>
                    {
                        loaded[s.Path] = src; s.GuideSteps = steps;
                        if (src != null && images.TryGetValue(s.Path, out var img)) img.Source = src;
                        if (metas.TryGetValue(s.Path, out var meta)) meta.Text = string.Join(" · ", RecordingActions.Facts(s));
                    }, cts.Token, TaskCreationOptions.None, ui);
                }
            }, cts.Token);
        }, ui);

        // Aufnahmen an anderen Orten – der frühere Weg, für die seltenen Fälle
        var other = U.Btn(Theme.IFolder, Loc.L("Aus einem anderen Ordner …", "From another folder …"), () =>
        {
            string pattern = archives ? "manifest.json;*.steprec" : "manifest.json";
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = heading, Filter = Loc.L("Aufnahme", "Recording") + $" ({pattern})|{pattern}", InitialDirectory = Directory.Exists(root) ? root : "" };
            if (dlg.ShowDialog(w) != true) return;
            string p = Path.GetFileName(dlg.FileName).Equals("manifest.json", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(dlg.FileName)! : dlg.FileName;
            if (except != null && string.Equals(Norm(p), Norm(except), StringComparison.OrdinalIgnoreCase)) { Msg.Show(Loc.L("Das ist die Aufnahme, die Sie gerade bearbeiten. Bitte eine andere wählen.", "This is the recording you are editing. Please choose another one."), heading); return; }
            Done(p);
        }, Loc.L("Den Ordner einer Aufnahme öffnen und darin „manifest.json“ wählen", "Open the folder of a recording and choose “manifest.json” in it"), "Ghost");

        void Step(int dir)
        {
            int i = Math.Clamp(list.SelectedIndex + dir, 0, list.Items.Count - 1);
            if (list.Items.Count > 0) { list.SelectedIndex = i; list.ScrollIntoView(list.Items[i]); }
        }
        search.TextChanged += (_, _) => Fill();
        search.PreviewKeyDown += (_, e) =>
        {
            int dir = e.Key switch { Key.Down => 1, Key.Up => -1, Key.PageDown => 8, Key.PageUp => -8, _ => 0 };
            if (dir != 0) { Step(dir); e.Handled = true; }
        };
        list.SelectionChanged += (_, _) => ok.IsEnabled = list.SelectedItem != null;
        list.MouseDoubleClick += (_, e) => { if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(list, d) is ListBoxItem) Done(Chosen()); };
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && search.Text.Length > 0) { search.Clear(); e.Handled = true; } };   // das zweite Esc schließt

        var top = new StackPanel { Margin = new Thickness(24, 4, 24, 8) };
        top.Children.Add(U.Heading(heading));
        if (hint != null) top.Children.Add(U.Hint(hint, new Thickness(0, -6, 0, 12)));
        top.Children.Add(search);
        var footer = U.Footer(ok, U.Btn(Loc.L("Abbrechen", "Cancel"), () => w.Close()));
        var buttons = footer.Child; footer.Child = null;
        footer.Child = U.LeftRight(other, buttons); other.HorizontalAlignment = HorizontalAlignment.Left;
        w.Content = U.Stack(new Grid { Margin = new Thickness(10, 0, 10, 8), Children = { list, note } }, footer, top);
        w.Loaded += (_, _) => search.Focus();
        return w.ShowDialog() == true ? result : null;
    }

    /// <summary>„Öffnen …“ (Strg+O) aus Startfenster und Editor.</summary>
    public static void Open(Window owner)
    {
        if (Ask(owner, Loc.L("Aufnahme öffnen", "Open recording"), Loc.L("Öffnen", "Open")) is { } p) UiApp.Instance.OpenViewer(p);
    }
}
