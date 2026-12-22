using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
/// Eigene Schritte und Bilder: als Text, aus Dateien, aus der Zwischenablage (Strg+V), durch Hineinziehen oder als Bildschirmfoto –
/// als neuer Schritt oder als Bild eines vorhandenen.
/// </summary>
sealed partial class ViewerWindow
{
    /// <summary>Einträge „Schritt einfügen“ – im Menü, am Knopf unter der Liste und im Rechtsklickmenü dieselben.</summary>
    object[] InsertItems() => new object[]
    {
        Item("insertStep", Loc.L("Textschritt", "Text step")), Sep(), Item("insertFile"), Item("insertClip", enabled: ClipboardHasImage()), Item("insertShot")
    };

    /// <summary>Einträge „Bild ersetzen“ bzw. „Bild hinzufügen“.</summary>
    object[] ReplaceItems(ViewStep? s)
    {
        var items = new List<object> { Item("replaceShot"), Item("replaceFile"), Item("replaceClip", enabled: ClipboardHasImage()) };
        if (s is { ImageReplaced: true }) { items.Add(Sep()); items.Add(Item("restoreImage")); }
        return items.ToArray();
    }

    // =====================================================================================
    // Schritte einfügen
    // =====================================================================================

    /// <summary>Eben eingefügt und noch in Arbeit: „kein Text“ wäre hier keine Warnung, sondern Drängelei.</summary>
    readonly HashSet<long> _fresh = new();

    void InsertTextStep()
    {
        if (InsertSteps(null, new NewStep(Loc.For(_view.Language, "Neuer Schritt", "New step"))))
            _status.Text = Loc.L("Schritt eingefügt – Überschrift und Text rechts eingeben.", "Step inserted – enter the heading and text on the right.");
    }

    /// <summary>Je Bild ein Schritt.</summary>
    void InsertImageSteps(IReadOnlyList<string> ids, (long anchor, bool after)? at = null)
    {
        if (InsertSteps(at, ids.Select(id => new NewStep(Loc.For(_view.Language, "Bild", "Image"), "", id)).ToArray()))
            _status.Text = Loc.N(ids.Count, "Bild als Schritt eingefügt", "{0} Bilder eingefügt, je Bild ein Schritt", "Image inserted as a step", "{0} images inserted, one step per image") + Loc.F(" – rückgängig mit {0}", " – undo with {0}", Cmd("undo").Gesture);
    }

    /// <summary>Eigene Schritte hinter den ausgewählten setzen – oder an die beim Ziehen gezeigte Stelle; danach ist der erste neue gewählt.</summary>
    bool InsertSteps((long anchor, bool after)? at, params NewStep[] steps)
    {
        if (_view.Session.ReadOnly || steps.Length == 0) return false;
        var shown = StepSplit.Shown(_view);
        var prev = Sel;
        if (at is { } a) { int i = shown.FindIndex(s => s.Anchor == a.anchor) + (a.after ? 1 : 0); prev = i > 0 ? shown[i - 1] : null; }
        var added = new List<long>();
        Change(e => { added = StepSplit.InsertAfter(e, shown, prev, steps); _fresh.Clear(); _fresh.UnionWith(added); });
        if (added.Count == 0 || _view.Manual.All(s => s.Anchor != added[0])) return false;
        JumpTo(added[0], null);
        if (steps.Length == 1) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, FocusInlineTitle);
        return true;
    }

    void DeleteManual(List<ViewStep> steps)
    {
        var anchors = steps.Where(s => s.Manual).Select(s => s.Anchor).ToHashSet();
        if (anchors.Count == 0) return;
        Change(e =>
        {
            foreach (var key in new[] { "inserted", "steps", "comments" })
                if (e[key] is JsonArray arr) foreach (var x in arr.OfType<JsonObject>().Where(x => anchors.Contains(x.Long("anchor"))).ToList()) arr.Remove(x);
            if (e["order"] is JsonArray order) foreach (var x in order.Where(x => x is JsonValue v && v.TryGetValue<long>(out var l) && anchors.Contains(l)).ToList()) order.Remove(x);
        });
        _status.Text = Loc.N(anchors.Count, "Eingefügter Schritt gelöscht", "{0} eingefügte Schritte gelöscht", "Inserted step deleted", "{0} inserted steps deleted") + Loc.F(" – rückgängig mit {0}", " – undo with {0}", Cmd("undo").Gesture);
    }

    // =====================================================================================
    // Bilder übernehmen
    // =====================================================================================

    /// <summary>Ein eigener Schritt, dem noch das Bild fehlt: Er bekommt das nächste eingefügte, statt dass ein weiterer Schritt entsteht.</summary>
    ViewStep? WantsImage => Sel is { Manual: true, PreFrame: null, TextSection: false } s ? s : null;

    void AddImage(System.Drawing.Bitmap bmp)
    {
        if (_view.Session.ReadOnly) return;
        if (WantsImage is { } s) ReplaceImage(s, bmp); else InsertImageSteps(new[] { _view.AddAsset(bmp, "schritt") });
    }

    /// <summary>Bilddateien übernehmen – im Hintergrund, weil Fotos groß sein können; in der Reihenfolge ihrer Namen („Bild 2“ vor „Bild 10“).</summary>
    async void AddImageFiles(IEnumerable<string> files, (long anchor, bool after)? at = null)
    {
        if (_view.Session.ReadOnly) return;
        var names = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        var list = files.Where(ImageInput.IsImage).OrderBy(f => Path.GetFileName(f), names).ToList();
        if (list.Count == 0) return;
        var target = list.Count == 1 && at == null ? WantsImage : null;
        var ids = new List<string>(); var bad = new List<string>();
        try
        {
            await ExportProgressWindow.Run(this, Loc.L("Bilder werden übernommen …", "Adding images …"), (progress, ct) =>
            {
                foreach (var f in list)
                {
                    ct.ThrowIfCancellationRequested();
                    progress.Report(new ExportProgress(ids.Count, list.Count, Path.GetFileName(f)));
                    try { using var b = ImageInput.Load(f); ids.Add(_view.AddAsset(b, "schritt")); }
                    catch (Exception ex) { bad.Add(Path.GetFileName(f)); AppLog.Write("Bild nicht lesbar: " + ex.Message); }
                }
                return true;
            });
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) { UiApp.ShowError(ex); return; }
        if (_closed) return;
        if (ids.Count > 0) { if (target != null) SetImage(target, ids[0]); else InsertImageSteps(ids, at); }
        if (bad.Count > 0) Msg.Show(Loc.L("Nicht jede Datei ließ sich als Bild öffnen\n\n", "Not every file could be opened as an image\n\n") + string.Join("\n", bad), Loc.L("Bilder einfügen", "Insert images"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    void ReplaceImageMenu(ViewStep s, FrameworkElement? anchor = null)
        => OpenMenu(anchor ?? this, ReplaceItems(s), anchor != null ? PlacementMode.Bottom : PlacementMode.MousePoint);

    void ReplaceImage(ViewStep s, System.Drawing.Bitmap bmp) { if (!_view.Session.ReadOnly) SetImage(s, _view.AddAsset(bmp, "ersatz")); }

    void ReplaceFromFile(ViewStep s)
    {
        if (PickImages(many: false) is not [var file]) return;
        try { using var b = ImageInput.Load(file); ReplaceImage(s, b); }
        catch (Exception ex) { Msg.Show(Loc.L("Das Bild lässt sich nicht öffnen\n\n", "The image cannot be opened\n\n") + ex.Message); }
    }

    void SetImage(ViewStep s, string id)
    {
        bool first = s.Manual && s.PreFrame == null;
        if (s.Manual) Change(e => { if (e["inserted"] is JsonArray ins) foreach (var x in ins.OfType<JsonObject>().Where(x => x.Long("anchor") == s.Anchor)) x["image"] = id; }, refill: false);
        else Change(e => StepEdit(e, s.Anchor)["frameChoice"] = new JsonObject { ["pre"] = id, ["post"] = id, ["by"] = "user" }, refill: false);
        InvalidateThumb(s);
        _status.Text = (first ? Loc.L("Bild hinzugefügt", "Image added") : Loc.L("Bild ersetzt", "Image replaced"))
            + (s.Manual ? Loc.F(" – rückgängig mit {0}", " – undo with {0}", Cmd("undo").Gesture) : Loc.L(" – das Original bleibt erhalten („Originalbild wiederherstellen“ im Menü des Schritts)", " – the original is kept (“Restore original image” in the step menu)"));
    }

    string[] PickImages(bool many)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = many, Filter = Loc.L("Bilder", "Images") + $"|{ImageInput.Pattern}|" + Loc.L("Alle Dateien|*.*", "All files|*.*") };
        return dlg.ShowDialog(this) == true ? dlg.FileNames : Array.Empty<string>();
    }

    // =====================================================================================
    // Zwischenablage
    // =====================================================================================

    /// <summary>Strg+V: Bild oder Bilddateien aus der Zwischenablage übernehmen.</summary>
    void PasteImage()
    {
        if (ClipboardFiles() is { Count: > 0 } files) AddImageFiles(files);
        else if (ImageFrom(ClipboardData()) is { } b) using (b) AddImage(b);
        else _status.Text = NoClipImage;
    }

    void ReplaceFromClipboard(ViewStep s)
    {
        if (ClipboardFiles() is [var file, ..]) { try { using var f = ImageInput.Load(file); ReplaceImage(s, f); } catch (Exception ex) { UiApp.ShowError(ex); } }
        else if (ImageFrom(ClipboardData()) is { } b) using (b) ReplaceImage(s, b);
        else _status.Text = NoClipImage;
    }

    static string NoClipImage => Loc.L("In der Zwischenablage ist kein Bild.", "There is no image on the clipboard.");

    /// <summary>Liegt in der Zwischenablage ein Bild – kopiert oder als Bilddatei aus dem Explorer?</summary>
    static bool ClipboardHasImage()
    {
        try { return ClipboardData() is { } d && HasImage(d) || ClipboardFiles().Count > 0; }
        catch { return false; }
    }

    static IDataObject? ClipboardData() { try { return Clipboard.GetDataObject(); } catch { return null; } }   // gerade von einem anderen Programm benutzt

    static bool HasImage(IDataObject d) { try { return d.GetDataPresent("PNG") || d.GetDataPresent(DataFormats.Bitmap); } catch { return false; } }

    static List<string> ClipboardFiles()
    {
        try { return Clipboard.ContainsFileDropList() ? Clipboard.GetFileDropList().Cast<string>().Where(ImageInput.IsImage).ToList() : new(); }
        catch { return new(); }
    }

    /// <summary>Kopiertes oder herübergezogenes Bild. „PNG“ geht vor; im einfachen Bildformat ist die Deckkraft oft leer, deshalb zählt dort nur die Farbe.</summary>
    static System.Drawing.Bitmap? ImageFrom(IDataObject? d)
    {
        try
        {
            if (d == null) return null;
            if (d.GetDataPresent("PNG") && d.GetData("PNG") is MemoryStream png) { using var raw = new System.Drawing.Bitmap(png); return ImageInput.Flat(raw); }
            if (!d.GetDataPresent(DataFormats.Bitmap) || d.GetData(DataFormats.Bitmap) is not BitmapSource src) return null;
            var enc = new BmpBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(src, PixelFormats.Bgr24, null, 0)));
            using var ms = new MemoryStream(); enc.Save(ms); ms.Position = 0;
            using var tmp = new System.Drawing.Bitmap(ms);
            return ImageInput.Flat(tmp);
        }
        catch (Exception ex) { AppLog.Write("Bild nicht übernommen: " + ex.Message); return null; }
    }

    // =====================================================================================
    // Hineinziehen
    // =====================================================================================

    static string[] DroppedFiles(DragEventArgs e) { try { return e.Data.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>(); } catch { return Array.Empty<string>(); } }

    /// <summary>Bilddateien aus dem Explorer – oder das Bild selbst, aus einem anderen Programm herübergezogen.</summary>
    bool BringsImages(DragEventArgs e) => !_view.Session.ReadOnly && (DroppedFiles(e).Any(ImageInput.IsImage) || HasImage(e.Data));

    void TakeImages(DragEventArgs e, (long anchor, bool after)? at = null)
    {
        Activate();
        if (DroppedFiles(e) is { Length: > 0 } files) AddImageFiles(files, at);
        else if (ImageFrom(e.Data) is { } b)
            using (b) { if (at == null) AddImage(b); else InsertImageSteps(new[] { _view.AddAsset(b, "schritt") }, at); }
    }

    /// <summary>Dateien irgendwo auf dem Fenster ablegen: Bilder werden Schritte, eine Aufnahme öffnet sich. In der Liste zeigt eine Linie die Stelle.</summary>
    void InstallFileDrop()
    {
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            var f = DroppedFiles(e);
            e.Effects = BringsImages(e) || f.Length > 0 && Session.LooksLikeSession(f[0]) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            var f = DroppedFiles(e);
            if (f.Length > 0 && Session.LooksLikeSession(f[0])) UiApp.Instance.OpenViewer(f[0]);
            else if (BringsImages(e)) TakeImages(e);
        };
    }

    // =====================================================================================
    // Bildschirmfoto
    // =====================================================================================

    /// <summary>Editor ausblenden, 3 Sekunden Countdown, dann Bildschirmfoto des Monitors unter dem Mauszeiger.</summary>
    void CaptureAfterCountdown(Action<System.Drawing.Bitmap> done)
    {
        var start = UiApp.Instance.Windows.OfType<StartWindow>().FirstOrDefault(w => w.IsVisible);
        Hide(); start?.Hide();
        void Back() { start?.Show(); Show(); Activate(); }
        bool finished = false;
        var cd = new CountdownWindow(3, Loc.L("Bildschirmfoto in", "Screenshot in"));
        cd.Closed += (_, _) => Dispatcher.BeginInvoke(() => { if (!finished) Back(); });   // mit Esc abgebrochen
        cd.Finished += () =>
        {
            finished = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, async () =>
            {
                await Task.Delay(250); // Countdown sicher verschwunden
                System.Drawing.Bitmap? shot = null;
                try
                {
                    Win32.GetCursorPos(out var p);
                    var mons = ScreenGrabber.GetMonitors();
                    var m = mons.FirstOrDefault(x => x.Bounds.Contains(p.X, p.Y)) ?? mons[0];
                    shot = ScreenGrabber.Capture(m.Bounds);
                }
                catch (Exception ex) { UiApp.ShowError(ex); }
                Back();
                if (shot != null) using (shot) done(shot);
            });
        };
        cd.Show();
    }
}
