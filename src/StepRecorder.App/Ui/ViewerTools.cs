using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.Native;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Editor-Werkzeuge: Mehrfachauswahl, Suchen und Ersetzen, personenbezogene Daten in Bildern finden (Texterkennung),
/// Sprache der Texte, Rechtschreibprüfung. Eigene Schritte und Bilder: ViewerInsert.cs.
/// </summary>
sealed partial class ViewerWindow
{
    List<ViewStep> SelSteps => _list.SelectedItems.OfType<ListBoxItem>().Select(i => i.Tag).OfType<ViewStep>()
        .Select(s => _view.All.FirstOrDefault(x => x.Id == s.Id) ?? _view.Manual.FirstOrDefault(x => x.Id == s.Id) ?? s).ToList();

    /// <summary>Rechtschreibprüfung in der Sprache der Texte (Windows-Wörterbücher, Vorschläge per Rechtsklick).</summary>
    void Spell(TextBox t)
    {
        t.Language = System.Windows.Markup.XmlLanguage.GetLanguage(_view.Language == "en" ? "en-US" : "de-DE");
        SpellCheck.SetIsEnabled(t, true);
        // WPF zeigt Korrekturvorschläge nur ohne eigenes Kontextmenü – das von WPF-UI (nur Kopieren/Einfügen) abschalten
        t.ContextMenu = null;
        if (t is Wpf.Ui.Controls.TextBox ut) ut.ClearButtonEnabled = false;
    }

    // =====================================================================================
    // Mehrfachauswahl
    // =====================================================================================

    void ShowBulk()
    {
        var steps = SelSteps;
        bool ro = _view.Session.ReadOnly;
        _details.Children.Add(U.Heading(Loc.N(steps.Count, "1 Schritt ausgewählt", "{0} Schritte ausgewählt", "1 step selected", "{0} steps selected"), Theme.FsTitle, new Thickness(0, 0, 0, 4)));
        _details.Children.Add(U.Hint(Loc.L("Alles hier gilt für alle ausgewählten Schritte. Ziehen verschiebt sie gemeinsam.", "Everything here applies to all selected steps. Drag to move them together."), new Thickness(0, 0, 0, 12)));
        void Act(string glyph, string text, Action<Button> a, string? tip = null, bool menu = false)
        {
            var b = U.Make("RowButton").Named(text, tip);
            var row = new DockPanel();
            if (menu) { var arrow = U.Icon(Theme.IRight, 11, Theme.Muted); arrow.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(arrow, Dock.Right); row.Children.Add(arrow); }
            var icon = U.Icon(glyph, 16, Theme.Fg2); icon.Margin = new Thickness(0, 0, 12, 0); icon.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
            var t = U.Text(text, Theme.FsBody); t.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(t);
            b.Content = row; b.ToolTip = tip; b.IsEnabled = !ro; b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Click += (_, _) => a(b);
            _details.Children.Add(b);
        }
        void Menu(string glyph, string text, MenuItem sub) => Act(glyph, text, b => { var items = sub.Items.Cast<object>().ToList(); sub.Items.Clear(); OpenMenu(b, items); }, null, menu: true);
        void Line() => _details.Children.Add(new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(8, 6, 8, 6) });

        Act(Theme.ICompare, Loc.L("Zu einem Schritt zusammenfassen", "Merge into one step"), _ => Run("merge"), TipOf("merge"));
        if (steps.Any(x => !x.Hidden)) Act(Theme.IHide, Loc.L("Ausblenden", "Hide"), _ => BulkEdit(steps, se => se["hidden"] = true), Loc.L("Die Schritte fehlen dann in der Anleitung", "The steps are then left out of the guide"));
        if (steps.Any(x => x.Hidden)) Act(Theme.IEye, Loc.L("Einblenden", "Show"), _ => BulkEdit(steps, se => se.Remove("hidden")));
        Act(Theme.IDoc, Loc.L("Kapitel davor beginnen", "Start chapter before them"), _ => ToggleChapter(steps[0].Anchor, true), Loc.L("Vor dem ersten ausgewählten Schritt beginnt ein neues Kapitel", "A new chapter starts before the first selected step"));
        Act(Theme.IComment, Loc.L("Hinweis hinzufügen …", "Add note …"), _ => AddNoteToMany(steps));
        Line();
        Menu(Theme.ICamera, Loc.L("Bilder in der Anleitung", "Images in the guide"), ImagesSubMenu(steps));
        var importance = Sub(Loc.L("Wichtigkeit", "Importance"), Theme.IInfo);
        foreach (var imp in ImportanceOrder) { string to = imp; importance.Items.Add(U.Mi(ImportanceLabel(imp), null, () => BulkEdit(steps.Where(x => !x.Manual), se => se["importance"] = to))); }
        Menu(Theme.IInfo, Loc.L("Wichtigkeit", "Importance"), importance);
        if (steps.Any(x => !x.Manual)) Act(Theme.IRecord, Cmd("rerecord").Label, _ => Run("rerecord"), TipOf("rerecord"));
        var manual = steps.Where(x => x.Manual).ToList();
        if (manual.Count > 0) { Line(); Act(Theme.IDelete, Loc.N(manual.Count, "Eingefügten Schritt löschen", "{0} eingefügte Schritte löschen", "Delete inserted step", "Delete {0} inserted steps"), _ => DeleteManual(manual)); }
    }

    void BulkEdit(IEnumerable<ViewStep> steps, Action<JsonObject> edit)
    {
        var list = steps.ToList();
        if (list.Count == 0) return;
        var keep = list.Select(s => s.Id).ToHashSet();
        Change(e => { foreach (var s in list) edit(StepEdit(e, s.Anchor)); });
        // Auswahl wiederherstellen
        foreach (var it in _list.Items.OfType<ListBoxItem>()) if (it.Tag is ViewStep vs && keep.Contains(vs.Id)) it.IsSelected = true;
        _status.Text = Loc.N(list.Count, "1 Schritt geändert – rückgängig mit Strg+Z", "{0} Schritte geändert – rückgängig mit Strg+Z", "1 step changed – undo with Ctrl+Z", "{0} steps changed – undo with Ctrl+Z");
    }

    // =====================================================================================
    // Suchen und Ersetzen
    // =====================================================================================

    void ShowSearchReplace()
    {
        InlineCommit();
        var w = new SearchReplaceWindow(this) { Owner = this };
        w.ShowDialog();
    }

    /// <summary>Ersetzt in Überschriften, Texten, Hinweiskästen, Kapiteln und Dokumenttexten der aktuellen Sprache; liefert die Zahl der Treffer.</summary>
    internal int ReplaceAll(Regex rx, string replacement, bool steps, bool notes, bool chapters, bool doc, bool dryRun)
    {
        var scope = (steps ? TextReplacer.Scope.Steps : 0) | (notes ? TextReplacer.Scope.Notes : 0) | (chapters ? TextReplacer.Scope.Chapters : 0) | (doc ? TextReplacer.Scope.Document : 0);
        int Count() => TextReplacer.Apply((JsonObject)_view.Edits.DeepClone(), _view, rx, replacement, scope);
        if (dryRun) return Count();
        if (Count() == 0) return 0;   // ohne Treffer kein leerer Rückgängig-Schritt
        int hits = 0;
        _view.SnapshotBefore = "replaceAll";
        Change(e => hits = TextReplacer.Apply(e, _view, rx, replacement, scope));
        UpdateTitle();
        return hits;
    }

    // =====================================================================================
    // Personenbezogene Daten in Bildern (Texterkennung)
    // =====================================================================================

    void ScanImagesForPersonalData()
    {
        if (!Ocr.Available) { Msg.Show(Loc.L("Texterkennung nicht verfügbar\n\nFür diese Funktion braucht Windows ein OCR-Sprachpaket (Einstellungen › Zeit und Sprache › Sprache › Optionen › „Optische Zeichenerkennung“).", "Text recognition not available\n\nThis feature needs a Windows OCR language pack (Settings › Time & language › Language & region › Language options › “Optical character recognition”)."), Loc.L("Persönliche Daten suchen", "Find personal data"), MessageBoxButton.OK, MessageBoxImage.Information); return; }
        new PiiScanWindow(this, _view) { Owner = this }.ShowDialog();
    }

    internal void ApplyPiiRedactions(IEnumerable<(string frame, string m, System.Drawing.Rectangle rect)> hits, string style)
    {
        var list = hits.ToList();
        if (list.Count == 0) return;
        Change(e => SessionEdits.Append(e, "redactions", "r", list.Select(h => new JsonObject
        {
            ["id"] = "", ["kind"] = "image", ["style"] = style,
            ["areas"] = new JsonArray(new JsonObject { ["m"] = h.m, ["from"] = h.frame, ["to"] = h.frame, ["rect"] = new JsonArray(h.rect.X, h.rect.Y, h.rect.Width, h.rect.Height) }),
            ["rule"] = new JsonObject { ["kind"] = "ocr", ["origin"] = new JsonObject { ["frame"] = h.frame } }, ["createdUtc"] = Json.UtcNow(), ["by"] = "user"
        })));
        _status.Text = Loc.N(list.Count, "1 Stelle in Bildern geschwärzt – rückgängig mit Strg+Z", "{0} Stellen in Bildern geschwärzt – rückgängig mit Strg+Z", "1 place in images redacted – undo with Ctrl+Z", "{0} places in images redacted – undo with Ctrl+Z");
    }

    // =====================================================================================
    // Sprache der Texte
    // =====================================================================================

    void SetTextLanguage(string lang)
    {
        if (_view.Language == lang) return;
        InlineCommit();
        var keep = Sel?.Id;
        _view.Language = lang; _view.Rebuild();
        _thumbs.Clear();
        Fill(keep);
        if (_cover) ApplyCoverMode();
        AfterEditsSaved();
        _status.Text = lang == "en"
            ? Loc.L("Texte auf Englisch – die deutschen Texte bleiben getrennt erhalten.", "Texts in English – the German texts are kept separately.")
            : Loc.L("Texte auf Deutsch – die englischen Texte bleiben getrennt erhalten.", "Texts in German – the English texts are kept separately.");
    }
}

/// <summary>Großer Countdown mitten auf dem Bildschirm (vor Bildschirmfotos und Aufnahmen).</summary>
sealed class CountdownWindow : Window
{
    readonly TextBlock _num = new() { FontSize = 64, FontWeight = FontWeights.SemiBold, Foreground = Theme.Night.Fg, HorizontalAlignment = HorizontalAlignment.Center };
    int _left;
    public event Action? Finished;

    public CountdownWindow(int seconds, string caption, string? hint = null)
    {
        _left = seconds;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; ResizeMode = ResizeMode.NoResize;
        _num.FontFamily = Theme.Display;
        var col = new StackPanel { Margin = new Thickness(40, 24, 40, 26) };
        col.Children.Add(new TextBlock { Text = caption, Foreground = Theme.Night.Muted, FontSize = Theme.FsBody, HorizontalAlignment = HorizontalAlignment.Center });
        col.Children.Add(_num);
        if (hint != null) col.Children.Add(new TextBlock { Text = hint, Foreground = Theme.Night.Muted, FontSize = Theme.FsHint, LineHeight = 19, TextAlignment = TextAlignment.Center, MaxWidth = 360, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center });
        Content = new Border { Background = Theme.Night.Bg, CornerRadius = new CornerRadius(Theme.RCard), BorderBrush = Theme.Night.Line, BorderThickness = new Thickness(1), Child = col, Effect = Theme.Shadow(24, 4, 0.45), Margin = new Thickness(16) };
        _num.Text = _left.ToString();
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) =>
        {
            _left--;
            if (_left <= 0) { t.Stop(); Close(); Finished?.Invoke(); return; }
            _num.Text = _left.ToString();
            Tones.Tick();
        };
        Loaded += (_, _) => { Tones.Tick(); t.Start(); if (Content is UIElement ce) Anim.Appear(ce, 0, 0, 160); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { t.Stop(); Close(); } };
    }
}

/// <summary>Suchen und Ersetzen über alle Schritte, Hinweise, Kapitel und Dokumenttexte.</summary>
sealed class SearchReplaceWindow : DialogWindow
{
    readonly Wpf.Ui.Controls.TextBox _find = new() { PlaceholderText = Loc.L("Suchen nach …", "Find …") }, _repl = new() { PlaceholderText = Loc.L("Ersetzen durch …", "Replace with …") };
    readonly CheckBox _case = new() { Content = Loc.L("Groß-/Kleinschreibung beachten", "Match case"), Margin = new Thickness(0, 0, 20, 8) }, _word = new() { Content = Loc.L("Nur ganze Wörter", "Whole words only"), Margin = new Thickness(0, 0, 20, 8) };
    readonly CheckBox _steps = new() { Content = Loc.L("Überschriften und Texte", "Headings and texts"), IsChecked = true, Margin = new Thickness(0, 0, 20, 8) }, _notes = new() { Content = Loc.L("Hinweiskästen", "Notes"), IsChecked = true, Margin = new Thickness(0, 0, 20, 8) },
        _chapters = new() { Content = Loc.L("Kapitel", "Chapters"), IsChecked = true, Margin = new Thickness(0, 0, 20, 8) }, _doc = new() { Content = Loc.L("Titel und Dokumenttexte", "Title and document texts"), IsChecked = true, Margin = new Thickness(0, 0, 20, 8) };
    readonly TextBlock _count = new() { FontSize = Theme.FsBody, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) };
    readonly ViewerWindow _v;

    public SearchReplaceWindow(ViewerWindow v)
    {
        _v = v;
        Title = Loc.L("Suchen und Ersetzen", "Find and replace"); Width = 600; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Theme.Prepare(this, Theme.Surface);
        var opts = new WrapPanel(); foreach (var c in new[] { _case, _word }) opts.Children.Add(c);
        var scope = new WrapPanel(); foreach (var c in new[] { _steps, _notes, _chapters, _doc }) scope.Children.Add(c);
        var body = U.Col(U.Field(Loc.L("Suchen", "Find"), _find), U.Field(Loc.L("Ersetzen durch", "Replace with"), _repl), opts, U.SectionLabel(Loc.L("Wo", "Where"), new Thickness(0, 12, 0, 10)), scope, _count,
            U.Hint(Loc.L("Ersetzt wird in der aktuellen Textsprache. Automatisch erzeugte Texte werden dabei zu Ihren eigenen Texten.", "Replacements apply to the current text language. Automatically generated texts become your own texts."), new Thickness(0, 8, 0, 0)));
        var go = U.Primary(Loc.L("Alle ersetzen", "Replace all"), Apply);
        U.Dialog(this, Loc.L("Suchen und Ersetzen", "Find and replace"), body, go, U.Btn(Loc.L("Schließen", "Close"), Close));
        foreach (var t in new[] { _find, _repl }) t.TextChanged += (_, _) => Count();
        foreach (var c in new[] { _case, _word, _steps, _notes, _chapters, _doc }) { c.Checked += (_, _) => Count(); c.Unchecked += (_, _) => Count(); }
        Loaded += (_, _) => _find.Focus();
        Count();
    }

    Regex? Rx()
    {
        if (_find.Text.Length == 0) return null;
        var p = Regex.Escape(_find.Text);
        if (_word.IsChecked == true) p = @"(?<![\p{L}\p{N}])" + p + @"(?![\p{L}\p{N}])";
        return new Regex(p, _case.IsChecked == true ? RegexOptions.None : RegexOptions.IgnoreCase);
    }

    void Count()
    {
        var rx = Rx();
        if (rx == null) { _count.Text = Loc.L("Suchbegriff eingeben.", "Enter a search term."); _count.Foreground = Theme.Muted; return; }
        int n = _v.ReplaceAll(rx, _repl.Text, _steps.IsChecked == true, _notes.IsChecked == true, _chapters.IsChecked == true, _doc.IsChecked == true, dryRun: true);
        _count.Text = n == 0 ? Loc.L("Keine Treffer.", "No matches.") : Loc.N(n, "{0} Treffer", "{0} Treffer", "1 match", "{0} matches");
        _count.Foreground = n == 0 ? Theme.Muted : Theme.AccentText;
    }

    void Apply()
    {
        var rx = Rx(); if (rx == null) return;
        int n = _v.ReplaceAll(rx, _repl.Text, _steps.IsChecked == true, _notes.IsChecked == true, _chapters.IsChecked == true, _doc.IsChecked == true, dryRun: false);
        _count.Text = Loc.N(n, "1 Stelle ersetzt – rückgängig mit Strg+Z im Editor.", "{0} Stellen ersetzt – rückgängig mit Strg+Z im Editor.", "1 replacement made – undo with Ctrl+Z in the editor.", "{0} replacements made – undo with Ctrl+Z in the editor.");
        _count.Foreground = Theme.Success;
    }
}

/// <summary>Durchsucht alle Bilder der Aufnahme per Texterkennung nach E-Mail-Adressen, IBANs, Telefon- und Kartennummern, Schlüsseln.</summary>
sealed class PiiScanWindow : DialogWindow
{
    readonly ViewerWindow _v;
    readonly SessionView _view;
    readonly StackPanel _list = new();
    readonly TextBlock _status = new() { FontSize = Theme.FsHint, Foreground = Theme.Fg2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
    readonly ComboBox _style = new() { Items = { Loc.L("Schwärzen", "Redact"), Loc.L("Verpixeln", "Pixelate") }, SelectedIndex = 0, MinWidth = 150 };
    readonly List<(CheckBox cb, string frame, string m, System.Drawing.Rectangle rect)> _hits = new();
    readonly Button _apply;
    bool _cancel;

    public PiiScanWindow(ViewerWindow v, SessionView view)
    {
        _v = v; _view = view;
        Title = Loc.L("Persönliche Daten in Bildern", "Personal data in images"); Width = 680; Height = 600; ResizeMode = ResizeMode.CanResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Theme.Prepare(this, Theme.Surface);
        var body = new DockPanel();
        var top = U.Col(U.Para(Loc.L("Die Texterkennung von Windows sucht in allen Bildern nach E-Mail-Adressen, IBANs, Kartennummern, Telefonnummern und Schlüsseln. Gefundene Stellen werden nur im jeweiligen Bild geschwärzt.", "Windows text recognition searches all images for email addresses, IBANs, card numbers, phone numbers and keys. Matches are redacted only in the image where they were found."), Theme.FsBody, Theme.Fg2, new Thickness(0, 0, 0, 12)), _status);
        DockPanel.SetDock(top, Dock.Top); body.Children.Add(top);
        // Liste füllt die (vergrößerbare) Fensterhöhe
        body.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        _apply = U.Primary(Loc.L("Ausgewählte schwärzen", "Redact selected"), Apply, Theme.IShield);
        _apply.IsEnabled = false;
        var root = new DockPanel();
        var foot = U.Footer(_apply, U.Btn(Loc.L("Schließen", "Close"), () => { _cancel = true; Close(); }));
        var art = U.Row(U.Text(Loc.L("Art", "Style"), Theme.FsHint, fg: Theme.Muted, margin: new Thickness(0, 0, 10, 0)), _style);
        ((FrameworkElement)art.Children[0]).VerticalAlignment = VerticalAlignment.Center;
        var footRow = new DockPanel();
        var buttons = (UIElement)foot.Child; foot.Child = null;
        DockPanel.SetDock(buttons, Dock.Right); footRow.Children.Add(buttons); footRow.Children.Add(art);
        foot.Child = footRow;
        DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);
        var head = U.Heading(Loc.L("Persönliche Daten in Bildern suchen", "Find personal data in images"), Theme.FsTitle, new Thickness(0, 0, 0, 12));
        DockPanel.SetDock(head, Dock.Top);
        var main = new DockPanel { Margin = new Thickness(28, 24, 28, 16) };
        main.Children.Add(head); main.Children.Add(body);
        root.Children.Add(main);
        Content = root;
        Closed += (_, _) => _cancel = true;
        Loaded += async (_, _) => await Scan();
    }

    async Task Scan()
    {
        var steps = _view.Effective(guide: false, importance: "all", includeManual: true).Where(s => !s.Redacted).ToList();
        var frames = new List<(string frame, ViewStep step)>();
        foreach (var s in steps) foreach (var f in new[] { s.PreFrame, s.PostFrame }) if (f != null && !frames.Any(x => x.frame == f)) frames.Add((f, s));
        int done = 0, found = 0;
        foreach (var (frame, step) in frames)
        {
            if (_cancel) return;
            done++;
            _status.Text = Loc.F("Bild {0} von {1} wird geprüft …  ({2} Fundstellen)", "Checking image {0} of {1} …  ({2} findings)", done, frames.Count, found);
            var res = await Task.Run(() =>
            {
                using var bmp = _view.Frame(frame);
                return bmp == null ? new() : Ocr.FindSensitive(bmp);
            });
            string m = frame.StartsWith("u:") ? frame : _view.Session.Frame(frame)?.Str("m") ?? "";
            foreach (var (rect, kind, text) in res)
            {
                found++;
                var cb = new CheckBox { IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);
                var label = new TextBlock { FontSize = Theme.FsHint, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                label.Inlines.Add(new System.Windows.Documents.Run(_view.StepName(step) + "  ") { Foreground = Theme.Muted });
                label.Inlines.Add(new System.Windows.Documents.Run(Patterns.KindName(kind) + ": ") { FontWeight = FontWeights.SemiBold });
                label.Inlines.Add(new System.Windows.Documents.Run(text));
                label.MouseLeftButtonUp += (_, _) => cb.IsChecked = cb.IsChecked != true;
                row.Children.Add(label);
                _list.Children.Add(row);
                _hits.Add((cb, frame, m, rect));
            }
        }
        _status.Text = found == 0
            ? Loc.N(frames.Count, "{0} Bilder geprüft – keine Fundstellen. Namen und frei geschriebene Angaben erkennt die Suche nicht; bitte trotzdem selbst durchsehen.", "{0} Bilder geprüft – keine Fundstellen. Namen und frei geschriebene Angaben erkennt die Suche nicht; bitte trotzdem selbst durchsehen.",
                "1 image checked – no findings. The search does not detect names or free-form details; please review the images yourself anyway.", "{0} images checked – no findings. The search does not detect names or free-form details; please review the images yourself anyway.")
            : Loc.F("{0} Bilder geprüft – {1} Fundstellen. Bitte prüfen und auswählen.", "{0} image(s) checked – {1} finding(s). Please review and select.", frames.Count, found);
        _apply.IsEnabled = found > 0;
    }

    void Apply()
    {
        var sel = _hits.Where(h => h.cb.IsChecked == true).Select(h => (h.frame, h.m, h.rect)).ToList();
        _v.ApplyPiiRedactions(sel, _style.SelectedIndex == 1 ? "pixelate" : "black");
        Close();
    }
}

/// <summary>Kurze Signaltöne (selbst erzeugt, über die Standard-Audioausgabe – funktioniert auch per Remotedesktop).</summary>
static class Tones
{
    static byte[] Wave(params (double freq, int ms)[] parts)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var (f, ms) in parts)
        {
            int n = rate * ms / 1000;
            for (int i = 0; i < n; i++)
            {
                double env = Math.Min(1, Math.Min(i / (rate * 0.005), (n - i) / (rate * 0.02)));
                samples.Add(f <= 0 ? (short)0 : (short)(Math.Sin(2 * Math.PI * f * i / rate) * 9000 * env));
            }
        }
        using var ms2 = new MemoryStream(); using var w = new BinaryWriter(ms2);
        int bytes = samples.Count * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + bytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(bytes); foreach (var s in samples) w.Write(s);
        return ms2.ToArray();
    }

    static void Play(byte[] wav)
    {
        Task.Run(() => { try { using var ms = new MemoryStream(wav); using var p = new System.Media.SoundPlayer(ms); p.PlaySync(); } catch { } });
    }

    static readonly Lazy<byte[]> _start = new(() => Wave((660, 90), (0, 30), (880, 140)));
    static readonly Lazy<byte[]> _stop = new(() => Wave((880, 90), (0, 30), (520, 180)));
    static readonly Lazy<byte[]> _pause = new(() => Wave((600, 120)));
    static readonly Lazy<byte[]> _tick = new(() => Wave((1000, 45)));
    static readonly Lazy<byte[]> _remind = new(() => Wave((740, 80), (0, 60), (740, 80), (0, 60), (740, 80)));

    public static void Remind() => Play(_remind.Value);
    public static void Start() => Play(_start.Value);
    public static void Stop() => Play(_stop.Value);
    public static void Pause() => Play(_pause.Value);
    public static void Tick() => Play(_tick.Value);
}
