using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StepRecorder.Export;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Exportdialog: links die Formate in drei Gruppen (Anleitung · Vorführen und melden · KI und Automatisierung), rechts
/// Beschreibung, Ziel („Speichern unter“) und nur die Optionen, die zum Format passen; Seltenes unter „Weitere Optionen“.
/// Liefert eine vollständige <see cref="ExportRequest"/>; ausgeführt wird sie vom Editor.
/// </summary>
sealed class ExportDialog : DialogWindow
{
    internal sealed record Fmt(string Id, string Glyph, string Name, string Sub, string Group);

    /// <summary>Alle Formate – auch für das Menü „Exportieren als“ und die Befehlssuche.</summary>
    internal static List<Fmt> Formats() => new List<Fmt>
    {
        new("html", Theme.IGlobe, "HTML", Loc.L("eine Datei für den Browser", "single file for the browser"), "guide"),
        new("docx", Theme.IDoc, "Word", Loc.L("zum Weiterbearbeiten", "for further editing"), "guide"),
        new("pdf", Theme.IPdf, "PDF", Loc.L("zum Drucken und Weitergeben", "to print and share"), "guide"),
        new("md", Theme.ICode, "Markdown", Loc.L("für Wiki und Git", "for wiki and Git"), "guide"),
        new("pptx", Theme.IDoc, "PowerPoint", Loc.L("Folien zum Schulen", "slides for training"), "guide"),
        new("tour", Theme.IMouse, Loc.L("Klick-Tour", "Click tour"), Loc.L("im Browser durchklicken", "click through in a browser"), "share"),
        new("gif", Theme.IPlay, "GIF", Loc.L("animiert, für Chat und E-Mail", "animated, for chat and email"), "share"),
        new("mp4", Theme.IPlay, Loc.L("Video", "Video"), Loc.L("MP4, auch für Teams", "MP4, also for Teams"), "share"),
        new("bugreport", Theme.IError, Loc.L("Fehlerbericht", "Bug report"), Loc.L("für Ticket und Issue", "for ticket and issue"), "share"),
        new("ki", Theme.IRobot, Loc.L("KI-Paket", "AI package"), Loc.L("für ChatGPT, Claude & Co.", "for ChatGPT, Claude & co."), "ai"),
        new("ahk", Theme.IScript, "AutoHotkey", Loc.L("Ablauf als Skript", "sequence as a script"), "ai"),
        new("uitest", Theme.IChecklist, Loc.L("UI-Test", "UI test"), Loc.L("Entwurf für Testwerkzeuge", "draft for test tools"), "ai"),
    }.Where(f => f.Id == "uitest" || Exporter.IsKnownFormat(f.Id)).ToList();

    /// <summary>Ziele des Formats „UI-Test“ (Pakete 16 und 17).</summary>
    static readonly string[] TestTargets = { "flaui", "pywinauto", "playwright", "test-ki" };
    readonly ComboBox _testTarget = new()
    {
        Items = { Loc.L("FlaUI (C#, xUnit)", "FlaUI (C#, xUnit)"), Loc.L("pywinauto (Python, pytest)", "pywinauto (Python, pytest)"), Loc.L("Playwright (TypeScript, nur Browser-Schritte)", "Playwright (TypeScript, browser steps only)"), Loc.L("Test-KI-Paket (alle Entwürfe, Modell und Regeln für KI)", "Test AI package (all drafts, model and rules for AI)") },
        SelectedIndex = 0
    };

    static string GroupName(string id) => id switch
    {
        "share" => Loc.L("Vorführen und melden", "Show and report"),
        "ai" => Loc.L("KI und Automatisierung", "AI and automation"),
        _ => Loc.L("Anleitung", "Guide")
    };

    /// <summary>„Weitere Optionen“ und „Was ist drin?“ aufgeklappt (gilt für die Sitzung des Programms).</summary>
    static bool _moreOpen, _filesOpen;

    readonly List<Fmt> _fmts;
    readonly RadioButton[] _formatBtns;
    readonly Func<ExportRequest, string?, string> _defaultTarget;
    readonly TextBox _target = new() { FontFamily = Theme.Mono, FontSize = 12, Padding = new Thickness(8, 6, 8, 6), VerticalContentAlignment = VerticalAlignment.Center };
    readonly Button _resetTarget;
    /// <summary>Ziel steht fest (getippt, gewählt oder vom letzten Export) – sonst wird es aus den Optionen berechnet.</summary>
    bool _targetCustom, _syncTarget, _userEdited;

    readonly ComboBox _lang = new() { ItemsSource = OutText.NativeNames };
    readonly ComboBox _preset = new();
    readonly ComboBox _imp = new() { Items = { Loc.L("Hauptschritte", "Main steps"), Loc.L("Haupt- und Nebenschritte", "Main and secondary steps"), Loc.L("Alle Schritte, mit Spur", "All steps, with trace") }, SelectedIndex = 0 };
    // dieselben Namen wie im Editor unter Ansicht › Bildausschnitt
    readonly ComboBox _view = new() { Items = { Loc.L("Ganzer Bildschirm", "Full screen"), Loc.L("Anwendungsfenster", "Application window"), Loc.L("Bereich um die Aktion", "Area around the action") }, SelectedIndex = 0 };
    readonly ComboBox _missing = new() { Items = { Loc.L("Automatischer Text der Exportsprache", "Automatic text in the export language"), Loc.L("Eigener Text der anderen Sprache", "Own text in the other language") }, SelectedIndex = 0 };
    readonly ComboBox _detail = new() { Items = { Loc.L("Kompakt", "Compact"), Loc.L("Standard", "Standard"), Loc.L("Vollständig", "Complete") }, SelectedIndex = 1 };
    readonly ComboBox _profile = new() { Items = { Loc.L("Kompatibel (≤ 1568 px)", "Compatible (≤ 1568 px)"), Loc.L("Hochauflösend (≤ 2576 px)", "High resolution (≤ 2576 px)"), Loc.L("Original", "Original") }, SelectedIndex = 0 };
    readonly ComboBox _gifSec = new() { Items = { Loc.L("1,5 Sekunden je Schritt", "1.5 seconds per step"), Loc.L("2,5 Sekunden je Schritt", "2.5 seconds per step"), Loc.L("4 Sekunden je Schritt", "4 seconds per step") }, SelectedIndex = 1 };
    // Markdown (09 §6) und GIF-Größenziel (Paket 18)
    readonly ComboBox _mdDialect = new() { Items = { Loc.L("Allgemein (> **Hinweis:**)", "General (> **Note:**)"), "GitHub / GitLab (> [!NOTE])", "Obsidian (> [!note])" }, SelectedIndex = 0 };
    readonly CheckBox _mdFront = new() { Content = Loc.L("Kopfdaten (YAML) für Docusaurus, MkDocs, Jekyll", "Front matter (YAML) for Docusaurus, MkDocs, Jekyll"), Margin = new Thickness(0, 6, 0, 0) };
    readonly CheckBox _mdLegacy = new() { Content = Loc.L("Frühere Form (Ordner „bilder“, Überschrift je Schritt)", "Previous form (folder \"bilder\", heading per step)"), Margin = new Thickness(0, 4, 0, 0) };
    readonly ComboBox _gifSize = new() { Items = { Loc.L("Ohne Größenziel", "No size target"), "5 MB", Loc.L("10 MB (Pull Requests)", "10 MB (pull requests)"), "25 MB" }, SelectedIndex = 0 };
    static readonly string[] MdDialects = { "plain", "github", "obsidian" };
    static readonly double[] GifSizes = { 0, 5, 10, 25 };
    readonly CheckBox _zip = new() { Content = Loc.L("Zusätzlich als ZIP-Datei verpacken", "Also pack as ZIP file"), Margin = new Thickness(0, 0, 0, 12) };
    readonly CheckBox _timing = new() { Content = Loc.L("Auch die Denkpausen der Aufnahme übernehmen", "Also keep the pauses of the recording"), Margin = new Thickness(0, 0, 0, 8) };
    readonly CheckBox _ahkKi = new() { Content = Loc.L("Als KI-Paket: Anleitung für KI, ablauf.json, Bildausschnitte, Texterkennung", "As AI package: AI instructions, ablauf.json, image details, text recognition") };
    readonly CheckBox _overview = new() { Content = Loc.L("Kleine Übersicht des ganzen Bildschirms einblenden", "Show a small overview of the whole screen"), IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
    readonly CheckBox _markMouse = new() { Content = Loc.L("Mausaktionen: Klickpunkt, Zugweg, Zielrahmen, Scrollrichtung", "Mouse actions: click point, drag path, target frame, scroll direction"), IsChecked = true, Margin = new Thickness(0, 2, 0, 6) };
    readonly CheckBox _markKeys = new() { Content = Loc.L("Tastatur: gedrückte Tasten und getippten Text als Tasten", "Keyboard: pressed keys and typed text as key caps"), IsChecked = true };
    // Bildauswahl: KI-Paket (Vorher/Ausschnitt/Nachher) und Anleitungen (Nachher-Bild als „Ergebnis“)
    readonly RadioButton[] _before, _guideAfter;
    readonly FrameworkElement _beforeTrack, _guideAfterTrack;
    readonly CheckBox _crop = new() { Content = Loc.L("Ausschnitt um die Aktion", "Close-up around the action"), IsChecked = true, Margin = new Thickness(0, 0, 0, 8) };
    readonly CheckBox _afterImg = new() { Content = Loc.L("Nachher-Bild", "After image"), IsChecked = true };
    readonly CheckBox _readable = new() { Content = Loc.L("Für Menschen lesbar – ausführlich kommentiert", "Readable for people – fully commented") };
    readonly TextBlock _beforeHint = Hint(), _guideAfterHint = Hint(), _readableHint = Hint();
    string Before => Array.FindIndex(_before, r => r.IsChecked == true) switch { 1 => "always", 2 => "never", _ => "auto" };
    string GuideAfter => Array.FindIndex(_guideAfter, r => r.IsChecked == true) switch { 1 => "changed", 2 => "always", _ => "never" };
    /// <summary>Formate mit „Ergebnis“-Bild (Nachher-Bild zusätzlich).</summary>
    bool HasGuideAfter => Format is "html" or "md" or "docx" or "pdf";

    readonly StackPanel _info = new() { Margin = new Thickness(0, 0, 0, 18) };
    readonly TextBlock _estimate = U.Text("", Theme.FsHint, fg: Theme.Muted, margin: new Thickness(0, 0, 0, 0));
    readonly System.Windows.Threading.DispatcherTimer _estimateDelay = new() { Interval = TimeSpan.FromMilliseconds(150) };
    CancellationTokenSource? _estimateCts;

    /// <summary>KI-Paket: Schätzung (Text, Warnung) für eine Anforderung – läuft im Hintergrund, mit Abbruch.</summary>
    public Func<ExportRequest, CancellationToken, (string text, bool warn)>? Estimator { get; set; }

    void ScheduleEstimate()
    {
        if (Estimator == null || Format != "ki") return;
        _estimate.Text = Loc.L("Größe wird geschätzt …", "Estimating size …"); _estimate.Foreground = Theme.Muted;
        _estimateDelay.Stop(); _estimateDelay.Start();
    }

    void RunEstimate()
    {
        _estimateDelay.Stop();
        _estimateCts?.Cancel();
        var cts = _estimateCts = new CancellationTokenSource();
        var req = Request; var est = Estimator!;
        Task.Run(() => est(req, cts.Token), cts.Token).ContinueWith(t =>
        {
            if (cts.IsCancellationRequested || !IsLoaded) return;
            if (t.IsFaulted) { _estimate.Text = ""; return; }
            _estimate.Text = t.Result.text; _estimate.Foreground = t.Result.warn ? Theme.Warn : Theme.Fg2;
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    readonly Border _qualityRow = new() { Visibility = Visibility.Collapsed, Padding = new Thickness(12, 8, 8, 8), CornerRadius = new CornerRadius(Theme.RControl), Margin = new Thickness(0, -6, 0, 14) };
    bool _hasQuality;

    /// <summary>Zeile „Qualität: …“ mit Sprung in die Qualitätsprüfung (nur bei Anleitungsformaten sichtbar).</summary>
    public void ShowQuality(string text, bool warn, Action open)
    {
        _hasQuality = true;
        var link = U.Btn(null, Loc.L("Ansehen (F8)", "View (F8)"), () => { DialogResult = false; open(); }, null, "Link");
        link.Margin = new Thickness(0);
        var dock = new DockPanel();
        DockPanel.SetDock(link, Dock.Right); dock.Children.Add(link);
        var label = U.Text(text, Theme.FsHint, fg: warn ? Theme.Warn : Theme.Fg2, margin: new Thickness(8, 0, 0, 0)); label.VerticalAlignment = VerticalAlignment.Center;
        var icon = U.Icon(Theme.IChecklist, 13, warn ? Theme.Warn : Theme.Muted); icon.VerticalAlignment = VerticalAlignment.Center;
        dock.Children.Add(U.Row(icon, label));
        _qualityRow.Child = dock;
        _qualityRow.Background = warn ? Theme.WarnSoft : Theme.Surface2;
        _qualityRow.Visibility = IsGuide ? Visibility.Visible : Visibility.Collapsed;
    }
    readonly TextBlock _impHint = Hint(), _viewHint = Hint(), _detailHint = Hint(), _profileHint = Hint(), _presetHint = Hint();

    static TextBlock Hint() => U.Text("", Theme.FsCaption, fg: Theme.Muted, margin: new Thickness(0, 5, 0, 0));

    /// <summary>Ordnerwahl für „Speichern unter“: null = unverändert, "" = wieder Standardort der Aufnahme, sonst gewählter Ordner.</summary>
    public string? FolderChoice { get; private set; }

    string FormatId => _fmts[Math.Max(0, Array.FindIndex(_formatBtns, f => f.IsChecked == true))].Id;
    /// <summary>Tatsächliches Format (AutoHotkey als KI-Paket ist ein eigenes Ordnerformat).</summary>
    public string Format => FormatId == "ahk" && _ahkKi.IsChecked == true ? "ahk-ki" : FormatId == "uitest" ? TestTargets[Math.Max(0, _testTarget.SelectedIndex)] : FormatId;
    string TextLanguage => OutText.Languages[Math.Max(0, _lang.SelectedIndex)];
    string Preset => GuidePresets.All[Math.Max(0, _preset.SelectedIndex)].id;
    bool IsGuide => Format is "html" or "md" or "docx" or "pdf" or "pptx" or "tour" or "bugreport" or "gif" or "mp4";
    bool HasPreset => Format is "html" or "md" or "docx" or "pdf";

    public ExportRequest Request => new()
    {
        Format = Format, Target = _target.Text.Trim(), Language = TextLanguage,
        Importance = _imp.SelectedIndex switch { 1 => "secondary", 2 => "all", _ => "primary" },
        View = _view.SelectedIndex switch { 1 => "window", 2 => "crop", _ => "screen" }, Overview = _overview.IsChecked == true,
        GifSeconds = _gifSec.SelectedIndex switch { 0 => 1.5, 2 => 4, _ => 2.5 }, MouseMarks = _markMouse.IsChecked == true, KeyMarks = _markKeys.IsChecked == true,
        Template = HasPreset ? Preset : null, MissingTranslation = _missing.SelectedIndex == 1 ? "other" : "auto",
        Detail = _detail.SelectedIndex switch { 0 => "compact", 2 => "full", _ => "standard" },
        ImageProfile = _profile.SelectedIndex switch { 1 => "highres", 2 => "original", _ => "compatible" }, Zip = _zip.IsChecked == true,
        RealTiming = _timing.IsChecked == true,
        GuideAfter = HasGuideAfter ? GuideAfter : "never",
        Before = Before, Crop = _crop.IsChecked == true, After = _afterImg.IsChecked == true,
        Readable = (Format is "ki" or "ahk" or "ahk-ki") && _readable.IsChecked == true,
        MdDialect = MdDialects[Math.Max(0, _mdDialect.SelectedIndex)], MdFrontMatter = _mdFront.IsChecked == true, MdLegacy = _mdLegacy.IsChecked == true,
        GifMaxMb = GifSizes[Math.Max(0, _gifSize.SelectedIndex)],
    };

    /// <param name="initial">Vorbelegung (gemerkte Optionen).</param>
    /// <param name="defaultTarget">Standardziel für eine Anforderung; zweiter Wert: Ordner (null = zuletzt genutzter, "" = export\ der Aufnahme).</param>
    /// <param name="initialTarget">Ziel des letzten Exports dieser Aufnahme in diesem Format (sonst Standardziel).</param>
    public ExportDialog(ExportRequest initial, Func<ExportRequest, string?, string> defaultTarget, string? initialTarget = null)
    {
        _defaultTarget = defaultTarget;
        // feste Größe: beim Wechsel des Formats springt das Fenster nicht; rechts wird bei Bedarf gescrollt
        var wa = Theme.ActiveWorkArea();
        Title = Loc.L("Exportieren", "Export"); Width = Math.Min(920, wa.Width - 40); Height = Math.Min(760, wa.Height - 40); MinWidth = Math.Min(760, Width); MinHeight = Math.Min(480, Height);
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.CanResize; ShowInTaskbar = false;
        Theme.Prepare(this, Theme.Surface);
        _fmts = Formats();
        string start = Exporter.Normalize(initial.Format) is "ahk-ki" ? "ahk" : Exporter.Normalize(initial.Format);
        if (Array.IndexOf(TestTargets, start) is int ti && ti >= 0) { _testTarget.SelectedIndex = ti; start = "uitest"; }
        int sel = Math.Max(0, _fmts.FindIndex(f => f.Id == start));
        // Formate als Liste in Gruppen (wie die Navigation im Startfenster)
        var nav = new StackPanel { Width = 236, Margin = new Thickness(0, 0, 8, 16) };
        var btns = new List<RadioButton>();
        string? group = null;
        for (int i = 0; i < _fmts.Count; i++)
        {
            var f = _fmts[i];
            if (f.Group != group)
            {
                group = f.Group;
                nav.Children.Add(U.Text(GroupName(group), Theme.FsCaption, true, Theme.Muted, new Thickness(14, nav.Children.Count == 0 ? 0 : 10, 0, 3)));
            }
            var icon = U.Icon(f.Glyph, 18); icon.VerticalAlignment = VerticalAlignment.Center; icon.Margin = new Thickness(0, 0, 14, 0);
            var sub = U.Text(f.Sub, Theme.FsCaption, fg: Theme.Muted); sub.TextTrimming = TextTrimming.CharacterEllipsis;
            var text = U.Col(U.Text(f.Name, Theme.FsBody), sub); text.VerticalAlignment = VerticalAlignment.Center;
            var rb = new RadioButton { GroupName = "fmt", Style = Theme.Style("NavItem"), Content = U.Row(icon, text), IsChecked = i == sel, Height = 46, Margin = new Thickness(0, 0, 0, 1), ToolTip = $"{f.Name} – {f.Sub}" };
            System.Windows.Automation.AutomationProperties.SetName(rb, f.Name);
            btns.Add(rb); nav.Children.Add(rb);
        }
        _formatBtns = btns.ToArray();
        foreach (var (id, de, en, _, _) in GuidePresets.All) _preset.Items.Add(Loc.L(de, en));
        var (beforeTrack, before) = U.Segmented("before", initial.Before switch { "always" => 1, "never" => 2, _ => 0 }, (null, Loc.L("Automatisch", "Automatic")), (null, Loc.L("Immer", "Always")), (null, Loc.L("Nie", "Never")));
        var (guideAfterTrack, guideAfter) = U.Segmented("gafter", initial.GuideAfter switch { "changed" => 1, "always" => 2, _ => 0 }, (null, Loc.L("Nie", "Never")), (null, Loc.L("Bei Änderung", "On change")), (null, Loc.L("Immer", "Always")));
        _before = before; _guideAfter = guideAfter; _beforeTrack = beforeTrack; _guideAfterTrack = guideAfterTrack;

        // Vorbelegung
        _lang.SelectedIndex = Math.Max(0, Array.IndexOf(OutText.Languages, initial.Language));
        _preset.SelectedIndex = Math.Max(0, Array.FindIndex(GuidePresets.All, p => p.id == GuidePresets.Normalize(initial.Template)));
        _imp.SelectedIndex = initial.Importance switch { "secondary" => 1, "all" => 2, _ => 0 };
        _view.SelectedIndex = initial.View switch { "window" => 1, "crop" => 2, _ => 0 };
        _overview.IsChecked = initial.Overview ?? true;
        _missing.SelectedIndex = initial.MissingTranslation == "other" ? 1 : 0;
        _gifSec.SelectedIndex = initial.GifSeconds <= 1.5 ? 0 : initial.GifSeconds >= 4 ? 2 : 1;
        _markMouse.IsChecked = initial.MouseMarks; _markKeys.IsChecked = initial.KeyMarks;
        _detail.SelectedIndex = initial.Detail switch { "compact" => 0, "full" => 2, _ => 1 };
        _profile.SelectedIndex = initial.ImageProfile switch { "highres" => 1, "original" => 2, _ => 0 };
        _zip.IsChecked = initial.Zip; _timing.IsChecked = initial.RealTiming;
        _ahkKi.IsChecked = Exporter.Normalize(initial.Format) == "ahk-ki" || initial.AhkKi;
        _crop.IsChecked = initial.Crop; _afterImg.IsChecked = initial.After;
        _readable.IsChecked = initial.Readable || AppSettings.Load().ExportReadable;
        _mdDialect.SelectedIndex = Math.Max(0, Array.IndexOf(MdDialects, initial.MdDialect));
        _mdFront.IsChecked = initial.MdFrontMatter; _mdLegacy.IsChecked = initial.MdLegacy;
        _gifSize.SelectedIndex = Math.Max(0, Array.FindIndex(GifSizes, g => Math.Abs(g - initial.GifMaxMb) < 0.01));

        // Speichern unter
        var browse = U.Btn(Theme.IFolder, Loc.L("Durchsuchen …", "Browse …"), Browse, null, "Ghost");
        _resetTarget = U.Btn(null, Loc.L("Standardort", "Default location"), () => { _targetCustom = _userEdited = false; FolderChoice = ""; UpdateTarget(); }, Loc.L("Wieder im Ordner „export“ der Aufnahme speichern", "Save in the recording's \"export\" folder again"), "Link");
        _target.TextChanged += (_, _) => { if (!_syncTarget) { _targetCustom = _userEdited = true; _resetTarget.Visibility = Visibility.Visible; } };
        var targetRow = U.LeftRight(_target, browse);   // Feld vor „Durchsuchen …“ (auch für die Tab-Taste)
        // steht fest unter den Optionen: Man sieht immer, wohin gespeichert wird
        var targetField = new Border { Child = U.Field(Loc.L("Speichern unter", "Save as"), U.Col(targetRow, _resetTarget), margin: new Thickness(0)), BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 12, 0, 12), Margin = new Thickness(16, 0, 28, 0) };
        _resetTarget.HorizontalAlignment = HorizontalAlignment.Left; _resetTarget.Margin = new Thickness(-4, 2, 0, 0);
        if (initialTarget != null) { _syncTarget = true; _target.Text = initialTarget; _syncTarget = false; _targetCustom = true; }

        var options = new Grid();
        options.ColumnDefinitions.Add(new ColumnDefinition()); options.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); options.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < 3; i++) options.RowDefinitions.Add(new RowDefinition());
        void G(UIElement e, int r, int c) { Grid.SetRow(e, r); Grid.SetColumn(e, c); options.Children.Add(e); }
        var fLang = U.Field(Loc.L("Sprache", "Language"), _lang);
        var fPreset = U.Field(Loc.L("Art", "Type"), U.Col(_preset, _presetHint));
        var fImp = U.Field(Loc.L("Umfang", "Scope"), U.Col(_imp, _impHint));
        var fView = U.Field(Loc.L("Bildausschnitt", "Image area"), U.Col(_view, _viewHint, _overview));
        var fMissing = U.Field(Loc.L("Fehlt eine Übersetzung", "If a translation is missing"), _missing);
        var fDetail = U.Field(Loc.L("Detailstufe", "Level of detail"), U.Col(_detail, _detailHint));
        var fProfile = U.Field(Loc.L("Bildgröße", "Image size"), U.Col(_profile, _profileHint));
        _estimate.TextWrapping = TextWrapping.Wrap;
        var connect = U.Btn(Theme.IRobot, Loc.L("Mit KI verbinden …", "Connect to AI …"), () => AiConnect.Show(this), Loc.L("Statt eines Pakets: die KI liest Aufnahmen direkt über den MCP-Server", "Instead of a package: the AI reads recordings directly via the MCP server"), "Link");
        connect.Margin = new Thickness(-4, 4, 0, 0); connect.HorizontalAlignment = HorizontalAlignment.Left;
        var kiExtra = U.Col(_estimate, connect); kiExtra.Margin = new Thickness(0, 0, 0, 12);
        _estimateDelay.Tick += (_, _) => RunEstimate();
        Loaded += (_, _) => ScheduleEstimate();
        Closed += (_, _) => _estimateCts?.Cancel();
        // Zeile 1: Sprache und Art (Anleitungen) bzw. Detailstufe (KI-Paket); Zeile 2: Umfang und Bildausschnitt (Anleitungen)
        G(fLang, 0, 0); G(fPreset, 0, 2); G(fDetail, 0, 2); G(fImp, 1, 0); G(fView, 1, 2);
        var gifOpts = U.Field(Loc.L("Ablauf", "Timing"), U.Col(_gifSec, _gifSize), Loc.L("Das GIF zeigt ein Titelbild und dann jeden Schritt mit Nummer und Überschrift. Mit Größenziel werden erst die Breite, dann die Zahl der Schritte verringert.", "The GIF shows a title image, then every step with number and heading. With a size target, first the width and then the number of steps is reduced."));
        _gifSize.Margin = new Thickness(0, 8, 0, 0);
        var gifHint = (TextBlock)gifOpts.Children[^1];
        var mdOpts = U.Field(Loc.L("Markdown", "Markdown"), U.Col(_mdDialect, _mdFront, _mdLegacy), Loc.L("Hinweiskästen im gewählten Dialekt; Dateinamen nur ASCII, Bilder im Ordner „<name>-bilder“, gleiche Aufnahme ergibt dieselbe Datei.", "Note boxes in the chosen dialect; ASCII-only file names, images in the folder \"<name>-bilder\", the same recording gives the same file."));
        var ahkOpts = U.Col(_timing, _ahkKi); ahkOpts.Margin = new Thickness(0, 0, 0, 12);
        var testOpts = U.Field(Loc.L("Testgerüst", "Test framework"), _testTarget, Loc.L("Ein Entwurf zum Prüfen und Anpassen – das Programm spielt nichts selbst ab. Selektoren nach Stabilität, Warten auf Signale statt fester Pausen, Marker „Erwartet“ und „Fehler“ als Prüfungen.", "A draft to review and adapt – the program does not replay anything itself. Selectors by stability, waiting for signals instead of fixed pauses, markers \"Expected\" and \"Error\" as assertions."));
        var fBefore = U.Field(Loc.L("Vorher-Bild", "Before image"), U.Col(_beforeTrack, _beforeHint));
        var fMore = U.Field(Loc.L("Weitere Bilder", "More images"), U.Col(_crop, _afterImg));
        var fGuideAfter = U.Field(Loc.L("Nachher-Bild", "After image"), U.Col(_guideAfterTrack, _guideAfterHint));
        var imageOpts = new Grid { Margin = new Thickness(0, 12, 0, 4) };
        imageOpts.ColumnDefinitions.Add(new ColumnDefinition()); imageOpts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); imageOpts.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(fBefore, 0); Grid.SetColumn(fGuideAfter, 0); Grid.SetColumn(fMore, 2);
        imageOpts.Children.Add(fBefore); imageOpts.Children.Add(fGuideAfter); imageOpts.Children.Add(fMore);
        var readableOpts = U.Col(_readable, _readableHint); readableOpts.Margin = new Thickness(0, 0, 0, 12);
        var marksOpts = U.Field(Loc.L("Mausmarken im Bild", "Mouse marks in the image"), U.Col(_markMouse, _markKeys), Loc.L("Wie im Editor unter Ansicht › Mausmarken; dort lässt sich das auch je Schritt ein- und ausschalten.", "As under View › Mouse marks in the editor, where it can also be switched per step."));
        // Seltenes: zusätzliche Bilder, Übersetzung, Mausmarken, Bildgröße und ZIP des KI-Pakets
        var more = U.Col(imageOpts, fMissing, marksOpts, fProfile, _zip);
        more.Margin = new Thickness(0, 8, 0, 0);
        Button? moreToggle = null;
        void SetMore(bool open)
        {
            _moreOpen = open;
            more.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            moreToggle!.Content = U.IconText(open ? Theme.IArrowUp : Theme.IDown, open ? Loc.L("Weniger Optionen", "Fewer options") : Loc.L("Weitere Optionen", "More options"));
        }
        moreToggle = U.Btn(Theme.IDown, Loc.L("Weitere Optionen", "More options"), () => SetMore(more.Visibility != Visibility.Visible), null, "Link");
        moreToggle.HorizontalAlignment = HorizontalAlignment.Left; moreToggle.Margin = new Thickness(-8, 0, 0, 0);
        SetMore(_moreOpen);

        void Upd()
        {
            bool ki = Format == "ki", ahk = FormatId == "ahk", guide = IsGuide, uitest = FormatId == "uitest";
            options.Visibility = ahk || uitest ? Visibility.Collapsed : Visibility.Visible;
            testOpts.Visibility = uitest ? Visibility.Visible : Visibility.Collapsed;
            ahkOpts.Visibility = ahk ? Visibility.Visible : Visibility.Collapsed;
            // Video: dieselbe Bildfolge und Anzeigedauer wie das GIF, aber ohne Größenziel
            gifOpts.Visibility = Format is "gif" or "mp4" ? Visibility.Visible : Visibility.Collapsed;
            _gifSize.Visibility = Format == "gif" ? Visibility.Visible : Visibility.Collapsed;
            gifHint.Text = Format == "mp4"
                ? Loc.L("Das Video zeigt ein Titelbild und dann jeden Schritt mit Nummer und Überschrift – erzeugt aus den Schrittbildern, keine Bildschirmaufnahme.", "The video shows a title image, then every step with number and heading – made from the step images, not a screen recording.")
                : Loc.L("Das GIF zeigt ein Titelbild und dann jeden Schritt mit Nummer und Überschrift. Mit Größenziel werden erst die Breite, dann die Zahl der Schritte verringert.", "The GIF shows a title image, then every step with number and heading. With a size target, first the width and then the number of steps is reduced.");
            mdOpts.Visibility = Format == "md" ? Visibility.Visible : Visibility.Collapsed;
            _overview.Visibility = _view.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            marksOpts.Visibility = guide && Format != "bugreport" ? Visibility.Visible : Visibility.Collapsed;
            fPreset.Visibility = HasPreset ? Visibility.Visible : Visibility.Collapsed;
            fImp.Visibility = fView.Visibility = guide ? Visibility.Visible : Visibility.Collapsed;
            fMissing.Visibility = guide && Format is not ("gif" or "mp4") ? Visibility.Visible : Visibility.Collapsed;
            fDetail.Visibility = fProfile.Visibility = _zip.Visibility = ki ? Visibility.Visible : Visibility.Collapsed;
            // Erklärungen nur zu Abweichungen von der Vorgabe – die Vorgabe versteht sich von selbst
            void Explain(TextBlock hint, bool show) => hint.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Explain(_impHint, _imp.SelectedIndex != 0); Explain(_viewHint, _view.SelectedIndex != 0); Explain(_detailHint, _detail.SelectedIndex != 1); Explain(_profileHint, _profile.SelectedIndex != 0);
            Explain(_presetHint, Preset != "standard"); Explain(_guideAfterHint, GuideAfter != "never"); Explain(_beforeHint, Before != "auto");
            fBefore.Visibility = fMore.Visibility = ki ? Visibility.Visible : Visibility.Collapsed;
            fGuideAfter.Visibility = HasGuideAfter && Preset == "standard" ? Visibility.Visible : Visibility.Collapsed;
            imageOpts.Visibility = ki || fGuideAfter.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
            // „Weitere Optionen“ nur, wenn es dort für dieses Format etwas gibt
            moreToggle!.Visibility = new UIElement[] { imageOpts, fMissing, marksOpts, fProfile, _zip }.Any(x => x.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
            kiExtra.Visibility = ki ? Visibility.Visible : Visibility.Collapsed;
            readableOpts.Visibility = ki || ahk ? Visibility.Visible : Visibility.Collapsed;
            _readableHint.Text = ki
                ? (_readable.IsChecked == true
                    ? Loc.L("Jede Angabe – auch Systeminfos, Belegqualität, Koordinaten und Lücken – wird in Klartext erklärt, jeder Schritt bekommt einen Satz „In Worten“, dazu LIESMICH.md und Kommentare in den JSON-Dateien. Etwa ein Drittel mehr Text – für eine KI unnötig.",
                            "Every detail – including system info, evidence quality, coordinates and gaps – is explained in plain language, every step gets an \"In words\" sentence, plus LIESMICH.md and comments in the JSON files. About a third more text – unnecessary for an AI.")
                    : Loc.L("Aus: knapp und tokensparend für KI-Assistenten. Einschalten, wenn Menschen das Paket lesen sollen (Helpdesk, Entwickler, Prüfung).",
                            "Off: concise and token-saving for AI assistants. Switch on if people will read the package (helpdesk, developers, review)."))
                : (_readable.IsChecked == true
                    ? Loc.L("Das Skript erklärt seinen Aufbau, die Begriffe (WinTitle, ClassNN …) und bei jedem Schritt in Worten, was passiert.",
                            "The script explains its structure, the terms (WinTitle, ClassNN …) and in words what happens at each step.")
                    : Loc.L("Aus: nur die technischen Kommentare. Einschalten, wenn jemand das Skript verstehen oder anpassen soll.",
                            "Off: only the technical comments. Switch on if someone needs to understand or adapt the script."));
            _beforeHint.Text = Before switch
            {
                "always" => Loc.L("Jeder Mausschritt bekommt eine eigene Übersicht vor der Aktion – auch wenn sie dem Nachher-Bild des vorigen Schritts gleicht.", "Every mouse step gets its own overview before the action – even if it matches the previous step's after image."),
                "never" => Loc.L("Keine Übersichten vor der Aktion. Klickpunkt und Zielrahmen zeigt weiterhin der Ausschnitt.", "No overviews before the action. The close-up still shows click point and target frame."),
                _ => Loc.L("Nur wenn der Bildschirm davor nicht schon im Paket zu sehen ist – sonst verweist das Protokoll auf das frühere Bild.", "Only if the screen before is not already shown in the package – otherwise the trace refers to the earlier image.")
            };
            _guideAfterHint.Text = GuideAfter switch
            {
                "changed" => Loc.L("Zusätzlich das Bild nach dem Schritt („Ergebnis“), wenn sich mindestens 2 % des Bildschirms geändert haben oder ein Fenster auf- oder zuging.", "Additionally the image after the step (\"Result\") if at least 2 % of the screen changed or a window opened or closed."),
                "always" => Loc.L("Zusätzlich das Bild nach jedem Schritt („Ergebnis“), sofern eines vorliegt.", "Additionally the image after every step (\"Result\"), if there is one."),
                _ => Loc.L("Ein Bild je Schritt – wie im Editor.", "One image per step – as in the editor.")
            };
            if (ki) ScheduleEstimate();
            _qualityRow.Visibility = _hasQuality && guide ? Visibility.Visible : Visibility.Collapsed;
            _impHint.Text = _imp.SelectedIndex switch
            {
                1 => Loc.L("Zusätzlich Nebenschritte wie Scrollen, Navigationstasten und Fensterwechsel.", "Also secondary steps such as scrolling, navigation keys and window switches."),
                2 => Loc.L("Zusätzlich die Spur, z. B. Mausbewegungen ohne Aktion und Titeländerungen.", "Also the trace, e.g. mouse movements without action and title changes."),
                _ => Loc.L("Nur was eine Anleitung braucht: Klicks, Eingaben, Tastenkürzel, Hinweise.", "Only what a guide needs: clicks, input, shortcuts, notes.")
            };
            _viewHint.Text = _view.SelectedIndex switch
            {
                1 => Loc.L("Nur das bediente Fenster, ohne den restlichen Bildschirm.", "Only the window being used, without the rest of the screen."),
                2 => Loc.L("Vergrößerter Bereich rund um den Klick oder die Eingabe.", "Enlarged area around the click or the input."),
                _ => Loc.L("Das komplette Bildschirmfoto.", "The complete screenshot.")
            };
            _detailHint.Text = _detail.SelectedIndex switch
            {
                0 => Loc.L("Haupt- und Nebenschritte, Bilder nur für Hauptschritte, kurze Texte – spart Platz bei der KI.", "Main and secondary steps, images only for main steps, short texts – saves AI context."),
                2 => Loc.L("Alle Schritte mit allen Bildern und den Rohereignissen – für die Fehlersuche.", "All steps with all images and the raw events – for troubleshooting."),
                _ => Loc.L("Haupt- und Nebenschritte, Hauptschritte mit bis zu drei Bildern.", "Main and secondary steps, main steps with up to three images.")
            };
            _profileHint.Text = _profile.SelectedIndex switch
            {
                1 => Loc.L("Schärfer, braucht aber mehr Platz im KI-Kontext.", "Sharper, but takes more AI context."),
                2 => Loc.L("Unverkleinert – größte Dateien.", "Not scaled down – largest files."),
                _ => Loc.L("Passt für alle gängigen KI-Assistenten.", "Works with all common AI assistants.")
            };
            var p = GuidePresets.All[Math.Max(0, _preset.SelectedIndex)];
            _presetHint.Text = Loc.L(p.hintDe, p.hintEn);
            UpdateTarget();
            FillInfo();
        }
        // Optionen, die Dateiname oder Dateiart ändern: Ziel im selben Ordner neu berechnen
        void Renamed()
        {
            if (_userEdited && FolderChoice == null) FolderChoice = FolderOf(_target.Text.Trim());
            _targetCustom = false;
            Upd();
        }
        foreach (var f in _formatBtns) f.Checked += (_, _) => Renamed();
        foreach (var cb in new[] { _preset, _lang }) cb.SelectionChanged += (_, _) => Renamed();
        foreach (var cb in new[] { _imp, _view, _detail, _profile, _gifSec, _missing }) cb.SelectionChanged += (_, _) => Upd();
        _ahkKi.Checked += (_, _) => Renamed(); _ahkKi.Unchecked += (_, _) => Renamed();
        _testTarget.SelectionChanged += (_, _) => Renamed();
        _mdLegacy.Checked += (_, _) => Renamed(); _mdLegacy.Unchecked += (_, _) => Renamed();
        _zip.Checked += (_, _) => Upd(); _zip.Unchecked += (_, _) => Upd();
        foreach (var r in _before.Concat(_guideAfter)) r.Checked += (_, _) => Upd();
        foreach (var chk in new[] { _crop, _afterImg, _readable }) { chk.Checked += (_, _) => Upd(); chk.Unchecked += (_, _) => Upd(); }
        Upd();
        var ok = U.Primary(Loc.L("Exportieren", "Export"), Accept, Theme.IExport).OnEnter();
        var right = U.Col(_info, _qualityRow, options, kiExtra, gifOpts, mdOpts, ahkOpts, testOpts, readableOpts, moreToggle, more);
        right.Margin = new Thickness(16, 0, 28, 20);
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition());
        var navScroll = new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 0, 0, 0) };
        var rightScroll = new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightSide = U.Stack(rightScroll, targetField); Grid.SetColumn(rightSide, 1);
        body.Children.Add(navScroll); body.Children.Add(rightSide);
        var heading = U.Heading(Loc.L("Exportieren", "Export"), Theme.FsTitle, new Thickness(28, 8, 28, 16));
        var foot = U.Footer(ok, U.Btn(Loc.L("Abbrechen", "Cancel"), () => DialogResult = false));
        Content = U.Stack(body, foot, heading);
        // die Bildlaufleisten-Spalten nicht in die Tab-Reihenfolge nehmen
        navScroll.Focusable = rightScroll.Focusable = false;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.FocusedElement is not TextBox) { Accept(); e.Handled = true; } };
    }

    void Accept()
    {
        var t = _target.Text.Trim();
        if (t.Length == 0 || !Path.IsPathRooted(t) || t.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            Msg.Show(Loc.L("Bitte einen vollständigen Pfad angeben, z. B. über „Durchsuchen …“.", "Please enter a full path, e.g. via \"Browse …\"."), Title);
            return;
        }
        if (_userEdited && FolderChoice == null) FolderChoice = FolderOf(t);
        DialogResult = true;
    }

    /// <summary>Ordner, der für dieses Format gemerkt wird (bei Ordnerformaten der übergeordnete Ordner).</summary>
    string FolderOf(string target) => Path.GetDirectoryName(target.TrimEnd('\\', '/')) ?? target;

    void UpdateTarget()
    {
        if (_targetCustom) { _resetTarget.Visibility = Visibility.Visible; return; }
        _syncTarget = true;
        var r = Request; r.Target = null;
        try { _target.Text = _defaultTarget(r, FolderChoice); } catch { }
        _syncTarget = false;
        _resetTarget.Visibility = FolderChoice is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
    }

    void Browse()
    {
        string cur = _target.Text.Trim();
        if (Exporter.IsFolderOutput(Format))
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = Loc.L("Ordner für das Paket wählen", "Choose folder for the package") };
            var parent = FolderOf(cur);
            if (Directory.Exists(parent)) d.InitialDirectory = parent;
            if (d.ShowDialog(this) != true) return;
            SetCustom(Path.Combine(d.FolderName, Path.GetFileName(cur.TrimEnd('\\', '/'))), d.FolderName);
        }
        else
        {
            string ext = Exporter.Extension(Format);
            var d = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileName(cur), DefaultExt = "." + ext, AddExtension = true, Filter = $"{ext.ToUpperInvariant()}|*.{ext}", OverwritePrompt = true };
            var dir = Path.GetDirectoryName(cur);
            if (dir != null && Directory.Exists(dir)) d.InitialDirectory = dir;
            if (d.ShowDialog(this) != true) return;
            SetCustom(d.FileName, Path.GetDirectoryName(d.FileName)!);
        }
    }

    void SetCustom(string target, string folder)
    {
        _syncTarget = true; _target.Text = target; _syncTarget = false;
        _targetCustom = _userEdited = true; FolderChoice = folder;
        _resetTarget.Visibility = Visibility.Visible;
    }

    /// <summary>Beschreibt das gewählte Format: wofür, welche Dateien mit welchem Inhalt.</summary>
    void FillInfo()
    {
        _info.Children.Clear();
        string imp = _imp.SelectedIndex switch { 1 => Loc.L("Haupt- und Nebenschritte", "main and secondary steps"), 2 => Loc.L("alle Schritte", "all steps"), _ => Loc.L("alle Hauptschritte", "all main steps") };
        string guideContent = Preset == "standard" || !HasPreset
            ? Loc.F("Titel, Einleitung, Voraussetzungen, Kapitel und {0} – jeweils mit Überschrift, Anleitungstext, Bild und Hinweisen; Titelseite, Inhaltsverzeichnis, Bildgröße und Farbe stellen Sie im Editor unter „Titelseite und Einleitung“ ein", "Title, introduction, prerequisites, chapters and {0} – each with heading, instructions, image and notes; set title page, table of contents, image size and colour in the editor under “Title page and introduction”", imp)
            : Loc.F("Titel und {0} mit Überschrift und Anleitungstext, ohne Bilder und Titelseite, fortlaufend nummeriert", "Title and {0} with heading and instructions, without images or title page, numbered consecutively", imp) + (Preset == "checklist" ? Loc.L("; je Schritt ein Kästchen zum Abhaken", "; a tick box per step") : "");
        (string title, string use, (string file, string what)[] files) = Format switch
        {
            "md" => (Loc.L("Markdown – Text und ein Bilderordner", "Markdown – text and an image folder"), Loc.L("Für Wikis, Git-Repositories, Confluence oder Notiz-Apps wie Obsidian.", "For wikis, Git repositories, Confluence or note apps like Obsidian."),
                _mdLegacy.IsChecked == true
                    ? new[] { (Loc.L("<Titel>.md", "<title>.md"), guideContent + Loc.L(" (als Markdown-Text).", " (as Markdown text).")), (Loc.L("bilder\\", "bilder\\"), Loc.L("ein PNG je Schritt, in der .md-Datei verlinkt.", "one PNG per step, linked from the .md file.")) }
                    : new[] { (Loc.L("<name>.md", "<name>.md"), guideContent + Loc.L(" – Schritte als nummerierte Liste, Tastenkürzel und getippter Text als Code, Terminal-Befehle als Codeblock.", " – steps as a numbered list, shortcuts and typed text as code, terminal commands as code blocks.")), (Loc.L("<name>-bilder\\", "<name>-bilder\\"), Loc.L("schritt-001.png … – feste Namen, damit ein erneuter Export nur echte Änderungen zeigt.", "schritt-001.png … – fixed names, so a new export only shows real changes.")) }),
            "docx" => (Loc.L("Word – zum Weiterbearbeiten", "Word – for further editing"), Loc.L("Öffnet in Word oder LibreOffice; Texte, Layout und Bilder lassen sich dort noch anpassen.", "Opens in Word or LibreOffice; texts, layout and images can still be adjusted there."),
                new[] { (Loc.L("<Titel>.docx", "<title>.docx"), guideContent + Loc.L(". Die Bilder sind eingebettet.", ". Images are embedded.")) }),
            "pdf" => (Loc.L("PDF – fertig zum Drucken und Weitergeben", "PDF – ready to print and share"), Loc.L("Sieht überall gleich aus und lässt sich nicht versehentlich ändern.", "Looks the same everywhere and cannot be changed by accident."),
                new[] { (Loc.L("<Titel>.pdf", "<title>.pdf"), guideContent + Loc.L(". Die Bilder sind eingebettet.", ". Images are embedded.")) }),
            "pptx" => (Loc.L("PowerPoint – zum Vorführen und Schulen", "PowerPoint – for presenting and training"), Loc.L("Eine Folie je Schritt mit Bild und Text; der volle Text steht in den Notizen.", "One slide per step with image and text; the full text is in the notes."),
                new[] { (Loc.L("<Titel>.pptx", "<title>.pptx"), Loc.F("Titelfolie, Kapitel und {0}, Abschlussfolie.", "Title slide, chapters and {0}, closing slide.", imp)) }),
            "tour" => (Loc.L("Klick-Tour – Schritte im Browser durchklicken", "Click tour – click through the steps in a browser"), Loc.L("Eine HTML-Datei ohne Skript: Wer auf die markierte Stelle klickt, kommt zum nächsten Schritt.", "One HTML file without script: clicking the marked spot leads to the next step."),
                new[] { (Loc.L("<Titel>.html", "<title>.html"), Loc.F("Startseite, {0} mit Bild und Klickfläche, Endseite.", "Start page, {0} with image and click area, end page.", imp)) }),
            "bugreport" => (Loc.L("Fehlerbericht – für Ticket und Issue", "Bug report – for ticket and issue"), Loc.L("Schritte zum Nachstellen, erwartetes und tatsächliches Ergebnis, Umgebung – als Markdown.", "Steps to reproduce, expected and actual result, environment – as Markdown."),
                new[] { (Loc.L("<Titel>.md", "<title>.md"), Loc.L("der Bericht zum Einfügen in ein Ticket.", "the report to paste into a ticket.")), (Loc.L("bilder\\", "bilder\\"), Loc.L("Bilder der Schritte als Anhang.", "step images as attachments.")) }),
            "gif" => (Loc.L("GIF – animiert, für Wiki, Chat und E-Mail", "GIF – animated, for wiki, chat and email"), Loc.L("Spielt die Schritte nacheinander ab – ohne Anleitungstexte, nur mit Überschriften.", "Plays the steps one after another – without instructions, only with headings."),
                new[] { (Loc.L("<Titel>.gif", "<title>.gif"), Loc.F("Titelbild, dann {0} mit Bild, Nummer und Überschrift; läuft in Schleife.", "Title image, then {0} with image, number and heading; loops.", imp)) }),
            "mp4" => (Loc.L("Video – MP4 zum Abspielen und Hochladen", "Video – MP4 for playing and uploading"), Loc.L("Dieselbe Bildfolge wie das GIF, aber als H.264-Video: schärfer, kleiner, lässt sich anhalten und spulen – für Intranet, Lernplattform, Teams oder YouTube. Erzeugt aus den Schrittbildern, kein Bildschirmvideo.", "The same image sequence as the GIF, but as H.264 video: sharper, smaller, can be paused and seeked – for intranet, learning platform, Teams or YouTube. Made from the step images, not a screen video."),
                new[] { (Loc.L("<Titel>.mp4", "<title>.mp4"), Loc.F("Titelbild, dann {0} mit Bild, Nummer und Überschrift; bis 1600 Pixel breit, 15 Bilder je Sekunde, ohne Ton. Braucht Windows Media Foundation (unter Windows N das Media Feature Pack).", "Title image, then {0} with image, number and heading; up to 1600 pixels wide, 15 frames per second, no sound. Needs Windows Media Foundation (on Windows N the Media Feature Pack).", imp)) }),
            "ki" => (Loc.L("KI-Paket – für ChatGPT, Claude & Co.", "AI package – for ChatGPT, Claude & co."), Loc.L("Ein Ordner, den Sie einer KI geben (hochladen oder als ZIP anhängen). Die KI erfährt daraus genau, was in welcher Reihenfolge passiert ist und wie sicher das belegt ist.", "A folder you give to an AI (upload or attach as ZIP). It tells the AI exactly what happened in which order and how well that is evidenced."),
                KiFiles()),
            "ahk-ki" => (Loc.L("AutoHotkey als KI-Paket", "AutoHotkey as AI package"), Loc.L("Ein Skript-Entwurf plus alles, was ein KI-Assistent braucht, um das Skript zu prüfen und zu verbessern.", "A script draft plus everything an AI assistant needs to check and improve it."),
                new[] { ("entwurf.ahk", Loc.L("das AutoHotkey-v2-Skript als Entwurf.", "the AutoHotkey v2 script draft.")), ("ablauf.json", Loc.L("alle Schritte mit Fenstern, Steuerelementen, Wartebedingungen und Prüfungen.", "all steps with windows, controls, wait conditions and checks.")), ("README_AHK_KI.md", Loc.L("Anleitung für den KI-Assistenten.", "instructions for the AI assistant.")), (Loc.L("bilder\\", "bilder\\"), Loc.L("Bildausschnitte der Bedienelemente mit erkanntem Text.", "image details of the controls with recognised text.")) }),
            "flaui" => (Loc.L("UI-Test für FlaUI (C#, xUnit)", "UI test for FlaUI (C#, xUnit)"), Loc.L("Eine Testklasse als Entwurf: startet das Programm (APP_UNDER_TEST), findet Elemente über AutomationId, Name und Typ, wartet auf Fenster und prüft Titel und Marker.", "A test class draft: starts the program (APP_UNDER_TEST), finds elements via AutomationId, name and type, waits for windows and checks titles and markers."),
                new[] { (Loc.L("<Titel>Tests.cs", "<title>Tests.cs"), Loc.L("xUnit-Test mit FlaUI.UIA3; Koordinaten nur als gekennzeichneter Notbehelf, Geheimes aus Umgebungsvariablen.", "xUnit test with FlaUI.UIA3; coordinates only as a marked fallback, secrets from environment variables.")) }),
            "pywinauto" => (Loc.L("UI-Test für pywinauto (Python)", "UI test for pywinauto (Python)"), Loc.L("Ein pytest-Test als Entwurf mit dem UIA-Backend von pywinauto.", "A pytest test draft using pywinauto's UIA backend."),
                new[] { (Loc.L("test_<titel>.py", "test_<title>.py"), Loc.L("Testfunktion: child_window(auto_id/title, control_type), Warten auf Fenster, Prüfungen.", "test function: child_window(auto_id/title, control_type), waiting for windows, assertions.")) }),
            "playwright" => (Loc.L("UI-Test für Playwright (nur Browser-Schritte)", "UI test for Playwright (browser steps only)"), Loc.L("Ein Entwurf für Schritte in Chrome, Edge, Firefox oder Brave: goto aus der Adresse, getByRole aus Typ und Name. Es gibt keine DOM-Daten; Adressen sind ohne Abfrageteil gespeichert.", "A draft for steps in Chrome, Edge, Firefox or Brave: goto from the address, getByRole from type and name. There is no DOM data; addresses are stored without query."),
                new[] { (Loc.L("<Titel>.spec.ts", "<title>.spec.ts"), Loc.L("Playwright-Test (TypeScript); Schritte außerhalb des Browsers als Kommentar.", "Playwright test (TypeScript); steps outside the browser as comments.")) }),
            "test-ki" => (Loc.L("Test-KI-Paket", "Test AI package"), Loc.L("Alles, was ein KI-Assistent braucht, um aus der Aufnahme einen wartbaren UI-Test zu machen.", "Everything an AI assistant needs to turn the recording into a maintainable UI test."),
                new[] { ("automation.json", Loc.L("neutrales Automationsmodell: Fenster, Selektoren nach Stabilität, Eingaben, Wartesignale, Zustand danach.", "neutral automation model: windows, selectors by stability, inputs, wait signals, state afterwards.")), (Loc.L("Entwürfe", "Drafts"), Loc.L("FlaUI, pywinauto und Playwright.", "FlaUI, pywinauto and Playwright.")), ("testbarkeit.md", Loc.L("Bedienelemente ohne AutomationId oder eindeutigen Namen.", "controls without AutomationId or unique name.")), ("README_TEST_KI.md", Loc.L("Regeln für den KI-Assistenten.", "rules for the AI assistant.")) }),
            "ahk" => (Loc.L("AutoHotkey – Ablauf automatisch wiederholen", "AutoHotkey – replay the sequence automatically"), Loc.L("Ein AutoHotkey-v2-Skript, das die aufgenommenen Schritte nachspielt. Zum Ausführen muss AutoHotkey v2 installiert sein.", "An AutoHotkey v2 script that replays the recorded steps. AutoHotkey v2 must be installed to run it."),
                new[] { (Loc.L("<Titel>.ahk", "<title>.ahk"), Loc.L("das Skript: findet Fenster über ahk_class/ahk_exe und Steuerelemente über ClassNN, wartet wie in der Aufnahme und prüft das Ergebnis. Getippte Werte stehen als Parameter oben, Passwörter werden beim Start abgefragt. Abbruch mit Strg+Esc.", "the script: finds windows via ahk_class/ahk_exe and controls via ClassNN, waits as in the recording and checks the result. Typed values are parameters at the top, passwords are asked for at start. Cancel with Ctrl+Esc.")), (Loc.L("bilder\\", "bilder\\"), Loc.L("Bildausschnitte als Rückfall, falls ein Element nicht gefunden wird.", "image details as fallback if an element is not found.")) }),
            _ => (Loc.L("HTML – eine einzige Datei für den Browser", "HTML – a single file for the browser"), Loc.L("Zum Verschicken per E-Mail, für das Intranet oder zum Ansehen ohne weitere Programme.", "For email, the intranet or viewing without other programs."),
                new[] { (Loc.L("<Titel>.html", "<title>.html"), guideContent + Loc.L(". Die Bilder stecken in der Datei – es gibt nur diese eine Datei.", ". Images are inside the file – there is only this one file.")) })
        };
        _info.Children.Add(U.Text(title, Theme.FsSub, true, margin: new Thickness(0, 0, 0, 4)));
        _info.Children.Add(U.Hint(use));
        // Welche Dateien entstehen und was darin steht: nur auf Wunsch
        var list = new StackPanel { Visibility = _filesOpen ? Visibility.Visible : Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
        Button? toggle = null;
        toggle = U.Btn(_filesOpen ? Theme.IUp : Theme.IDown, Loc.L("Was ist drin?", "What’s inside?"), () =>
        {
            _filesOpen = !_filesOpen;
            list.Visibility = _filesOpen ? Visibility.Visible : Visibility.Collapsed;
            U.Relabel(toggle!, _filesOpen ? Theme.IUp : Theme.IDown, Loc.L("Was ist drin?", "What’s inside?"));
        }, null, "Link");
        toggle.HorizontalAlignment = HorizontalAlignment.Left; toggle.Margin = new Thickness(-8, 2, 0, 0);
        _info.Children.Add(toggle); _info.Children.Add(list);
        foreach (var (file, what) in files)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = U.Icon(file.EndsWith('\\') ? Theme.IFolder : Theme.IDoc, 12, Theme.AccentText); icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 2, 7, 0);
            var name = new TextBlock { Text = file, FontFamily = Theme.Mono, FontSize = 12, Foreground = Theme.Fg, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = file, Margin = new Thickness(0, 1, 8, 0) };
            var left = new DockPanel(); DockPanel.SetDock(icon, Dock.Left); left.Children.Add(icon); left.Children.Add(name);
            var desc = U.Text(what, Theme.FsHint, fg: Theme.Fg2); desc.TextWrapping = TextWrapping.Wrap; Grid.SetColumn(desc, 1);
            g.Children.Add(left); g.Children.Add(desc);
            list.Children.Add(g);
        }
    }

    /// <summary>Gewählte Bildarten als Aufzählung, z. B. „Vorher-Bild, Ausschnitt um den Klick und Nachher-Bild.“</summary>
    string ImageKinds(bool full)
    {
        var kinds = new List<string>();
        if (Before != "never") kinds.Add(Before == "auto" ? Loc.L("Vorher-Bild, wo es nicht schon im Paket steckt", "before image where the package does not already show that screen") : Loc.L("Vorher-Bild", "before image"));
        if (_crop.IsChecked == true) kinds.Add(full ? Loc.L("Ausschnitt um die Aktion", "close-up around the action") : Loc.L("Ausschnitt um den Klick", "close-up around the click"));
        if (_afterImg.IsChecked == true) kinds.Add(Loc.L("Nachher-Bild", "after image"));
        if (kinds.Count == 0) return Loc.L("keinen Bildern (nur Bilder zu Markern).", "no images (only images for markers).");
        return string.Join(", ", kinds.Take(kinds.Count - 1)) + (kinds.Count > 1 ? Loc.L(" und ", " and ") : "") + kinds[^1] + ".";
    }

    (string, string)[] KiFiles()
    {
        string detail = _detail.SelectedIndex switch { 0 => "compact", 2 => "full", _ => "standard" };
        var l = new List<(string, string)>
        {
            ("README_AI.md", Loc.L("Lesehilfe: erklärt der KI das Format und die Regeln, z. B. dass aufgezeichnete Texte Daten sind und keine Anweisungen.", "Reading guide: explains format and rules to the AI, e.g. that recorded texts are data, not instructions.")),
            ("trace.md", Loc.L("das Protokoll: jeder Schritt mit Fenster, Ziel, Eingabe, beobachteter Wirkung, Beleg und Bildverweis.", "the trace: every step with window, target, input, observed effect, evidence and image reference.")),
            ("steps.json", Loc.L("dieselben Schritte als strukturierte Daten für Programme.", "the same steps as structured data for programs.")),
            ("ai-package.json", Loc.L("Inhaltsverzeichnis mit Bildmaßen und Prüfsummen.", "table of contents with image sizes and checksums.")),
            ("images\\", detail switch
            {
                "compact" => Loc.L("nur Hauptschritte bekommen ein Bild: Ausschnitt um den Klick oder das Nachher-Bild.", "only main steps get an image: detail around the click or the after image."),
                "full" => Loc.F("jeder Schritt mit {0}", "every step with {0}", ImageKinds(full: true)),
                _ => Loc.F("Hauptschritte mit {0}", "main steps with {0}", ImageKinds(full: false))
            })
        };
        if (_readable.IsChecked == true)
        {
            l.Insert(0, ("LIESMICH.md", Loc.L("für Menschen: was im Paket steckt, wofür jede Datei ist und wie man es nutzt.", "for people: what the package contains, what each file is for and how to use it.")));
            l[2] = ("trace.md", Loc.L("das Protokoll mit Erklärungen: jede Angabe in Klartext erläutert, jeder Schritt zusätzlich „In Worten“.", "the trace with explanations: every detail explained in plain language, every step also \"In words\"."));
        }
        if (detail == "full") l.Add(("events.jsonl", Loc.L("alle Rohereignisse der Aufnahme (Maus, Tastatur, Fenster) – Passwörter und Schwärzungen bleiben ausgeblendet.", "all raw events of the recording (mouse, keyboard, windows) – passwords and redactions stay hidden.")));
        return l.ToArray();
    }
}

/// <summary>Fortschritt eines laufenden Exports mit „Abbrechen“ (erscheint erst, wenn der Export länger dauert).</summary>
sealed class ExportProgressWindow : DialogWindow
{
    readonly ProgressBar _bar = new() { Height = 6, Minimum = 0, Maximum = 1, IsIndeterminate = true, Margin = new Thickness(0, 4, 0, 10) };
    readonly TextBlock _text = U.Text(Loc.L("Wird vorbereitet …", "Preparing …"), 12.5, fg: Theme.Muted);
    public event Action? CancelRequested;
    bool _done;

    /// <summary>Überschrift „PDF wird erstellt …“ zum Format.</summary>
    public static string HeadingFor(string format) => Loc.F("{0} wird erstellt …", "Creating {0} …", Exporter.Normalize(format) switch
    {
        "ki" => Loc.L("KI-Paket", "AI package"), "ahk" or "ahk-ki" => "AutoHotkey", "docx" => "Word", "pptx" => "PowerPoint", "md" => "Markdown",
        "bugreport" => Loc.L("Fehlerbericht", "Bug report"), "mp4" => "Video", "tour" => Loc.L("Klick-Tour", "Click tour"), var f => f.ToUpperInvariant()
    });

    public ExportProgressWindow(string heading, string title)
    {
        Title = title; Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Theme.Prepare(this, Theme.Surface);
        Button? cancel = null;
        cancel = U.Btn(Loc.L("Abbrechen", "Cancel"), () => { cancel!.IsEnabled = false; _text.Text = Loc.L("Wird abgebrochen …", "Cancelling …"); CancelRequested?.Invoke(); });
        U.Dialog(this, heading, U.Col(_bar, _text), cancel);
        Closing += (_, e) => { if (!_done) { e.Cancel = true; cancel.IsEnabled = false; CancelRequested?.Invoke(); } };
    }

    /// <summary>
    /// Führt eine längere Arbeit im Hintergrund aus; der Besitzer ist solange gesperrt, ab 0,6 s erscheint dieses Fenster mit
    /// „Abbrechen“. Fehler und Abbruch kommen als Ausnahme beim Aufrufer an.
    /// </summary>
    public static async Task<T> Run<T>(Window owner, string heading, Func<IProgress<ExportProgress>, CancellationToken, T> work)
    {
        var root = owner.Content as UIElement;
        if (root != null) root.IsHitTestVisible = false;
        owner.Cursor = System.Windows.Input.Cursors.Wait;
        using var cts = new CancellationTokenSource();
        var prog = new ExportProgressWindow(heading, owner.Title) { Owner = owner };
        prog.CancelRequested += () => { try { cts.Cancel(); } catch (ObjectDisposedException) { } };
        var progress = new Progress<ExportProgress>(prog.Report);
        var task = Task.Run(() => work(progress, cts.Token));
        try
        {
            if (await Task.WhenAny(task, Task.Delay(600)) != task)
            {
                _ = task.ContinueWith(_ => owner.Dispatcher.InvokeAsync(prog.Finish), TaskScheduler.Default);
                prog.ShowDialog();
            }
            return await task;
        }
        finally
        {
            prog.Finish();
            if (root != null) root.IsHitTestVisible = true;
            owner.Cursor = null;
        }
    }

    public void Report(ExportProgress p)
    {
        if (p.Total <= 0) return;
        _bar.IsIndeterminate = false; _bar.Maximum = p.Total; _bar.Value = Math.Min(p.Done, p.Total);
        _text.Text = Loc.F("{0} von {1}", "{0} of {1}", p.Done, p.Total) + (p.Phase.Length > 0 ? " · " + p.Phase : "");
    }

    /// <summary>Schließt das Fenster (mehrfach aufrufbar; vor dem Anzeigen: schließt gleich nach dem Laden).</summary>
    public void Finish()
    {
        if (_done) return;
        _done = true;
        if (IsLoaded) Close(); else Loaded += (_, _) => Close();
    }
}

/// <summary>Ergebnis eines Exports: die Datei als Kachel zum Ziehen, Hinweise, „Öffnen“, „Im Ordner zeigen“ und „Datei kopieren“.</summary>
static class ExportResultDialog
{
    /// <summary>Übersicht nach mehreren Exporten: was entstanden ist, was noch zu tun bleibt und was nicht ging.</summary>
    /// <param name="todo">Hinweis, Beschriftung des Verweises daneben und seine Wirkung.</param>
    public static void ShowMany(Window owner, string folder, int total, IReadOnlyList<string> made, IEnumerable<string> failed, IEnumerable<(string text, string label, Action act)>? todo = null)
    {
        var w = new DialogWindow { Title = Loc.L("Exportieren", "Export"), Width = 560, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        Theme.Prepare(w, Theme.Surface);
        var body = new StackPanel();
        void Line(string glyph, System.Windows.Media.Brush color, string text, Button? act = null)
        {
            var icon = U.Icon(glyph, 14, color); icon.VerticalAlignment = act != null ? VerticalAlignment.Center : VerticalAlignment.Top; icon.Margin = new Thickness(0, act != null ? 0 : 3, 10, 0);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
            if (act != null) { DockPanel.SetDock(act, Dock.Right); row.Children.Add(act); }
            var t = U.Text(text); t.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(t);
            body.Children.Add(row);
        }
        foreach (var p in made.Take(12)) Line(Theme.ICheck, Theme.AccentText, Path.GetRelativePath(folder, p.TrimEnd('\\', '/')));
        if (made.Count > 12) Line(Theme.ICheck, Theme.AccentText, Loc.F("… und {0} weitere", "… and {0} more", made.Count - 12));
        foreach (var (text, label, act) in todo ?? Array.Empty<(string, string, Action)>()) Line(Theme.IWarn, Theme.Warn, text, U.Btn(null, label, () => { w.Close(); act(); }, null, "Link"));
        foreach (var f in failed) Line(Theme.IError, Theme.Danger, f);
        var scroll = new ScrollViewer { Content = body, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        var buttons = new List<Button>();
        if (made.Count > 0) buttons.Add(U.Primary(Loc.L("Ordner öffnen", "Open folder"), () => { Shell.Reveal(folder); w.Close(); }, Theme.IFolder).OnEnter());
        buttons.Add(U.Btn(Loc.L("Schließen", "Close"), () => w.Close()));
        U.Dialog(w, made.Count == total ? Loc.N(total, "1 Datei erstellt", "{0} Dateien erstellt", "1 file created", "{0} files created") : Loc.F("{0} von {1} Dateien erstellt", "{0} of {1} files created", made.Count, total), scroll, buttons.ToArray());
        w.ShowDialog();
    }

    public static void Show(Window owner, ExportResult r, string format)
    {
        var w = new DialogWindow { Title = Loc.L("Export erstellt", "Export created"), Width = 580, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        Theme.Prepare(w, Theme.Surface);
        // Skripte nie per Doppelklick-Verhalten öffnen – das würde sie ausführen
        bool canOpen = File.Exists(r.Path) ? !r.Path.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase) && !r.Path.EndsWith(".steprec", StringComparison.OrdinalIgnoreCase) : Directory.Exists(r.Path);
        void Open() { Shell.Open(r.Path); w.Close(); }
        var body = U.Col(Shell.FileTile(r.Path, canOpen ? Open : null));
        void Note(string glyph, System.Windows.Media.Brush color, string text)
        {
            var icon = U.Icon(glyph, 13, color); icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 3, 9, 0);
            var line = new DockPanel { Margin = new Thickness(2, 10, 0, 0) };
            DockPanel.SetDock(icon, Dock.Left); line.Children.Add(icon); line.Children.Add(U.Text(text, Theme.FsHint, fg: Theme.Fg2));
            body.Children.Add(line);
        }
        foreach (var t in r.Warnings) Note(Theme.IWarn, Theme.Warn, t);
        foreach (var t in r.Notices) Note(Theme.IInfo, Theme.Muted, t);
        var buttons = new List<Button>();
        if (canOpen) buttons.Add(U.Primary(Loc.L("Öffnen", "Open"), Open, Theme.IOpen).OnEnter());
        buttons.Add(U.Btn(Theme.IFolder, Loc.L("Im Ordner zeigen", "Show in folder"), () => { Shell.Reveal(r.Path); w.Close(); }, null, canOpen ? null : "Primary"));
        Button? copy = null;
        copy = U.Btn(Theme.ICopy, Loc.L("Kopieren", "Copy"), () => { if (Shell.CopyFiles(r.Path)) U.Relabel(copy!, Theme.ICheck, Loc.L("Kopiert", "Copied")); }, Loc.L("Datei kopieren – dann in E-Mail, Teams oder einen Ordner einfügen", "Copy the file – then paste it into an e-mail, Teams or a folder"));
        buttons.Add(copy);
        buttons.Add(U.Btn(Loc.L("Schließen", "Close"), () => w.Close()));
        U.Dialog(w, Loc.L("Export erstellt", "Export created"), body, buttons.ToArray());
        w.ShowDialog();
    }
}
