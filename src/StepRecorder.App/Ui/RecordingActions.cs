using System.Windows;
using System.Windows.Controls;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.Native;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Was sich mit gespeicherten Aufnahmen tun lässt – eine Stelle für „Zuletzt“ auf der Startseite und für die Bibliothek
/// (Leiste, Rechtsklick, Tasten). Angeboten wird nur, was zur Auswahl passt.
/// </summary>
static class RecordingActions
{
    static string Title => Loc.L("Aufnahmen", "Recordings");

    /// <summary>„gestern · 11 Schritte · 2 Min.“ – so viele Schritte, wie die Anleitung hat (anfangs die aufgezeichneten, bis sie gezählt ist).</summary>
    public static List<string> Facts(SessionInfo s, bool duration = true)
    {
        var facts = new List<string>();
        if (s.StartUtc > DateTime.MinValue) facts.Add(Loc.Relative(s.StartUtc.ToLocalTime()));
        if (s.ShownSteps > 0) facts.Add(Loc.N(s.ShownSteps, "1 Schritt", "{0} Schritte", "1 step", "{0} steps"));
        if (duration && s.DurationUs > 0) facts.Add(Loc.Span(s.DurationUs));
        return facts;
    }

    static bool Usable(SessionInfo s) => !s.Recording && s.State != "unreadable";
    static bool HasExports(SessionInfo s) => !s.Archive && Directory.Exists(Path.Combine(s.Path, "export"));

    /// <summary>Kontextmenü zur Auswahl. <paramref name="changed"/> läuft, wenn sich an den Aufnahmen etwas geändert hat.</summary>
    /// <param name="keys">Tastenkürzel anzeigen – sie gelten nur in der Bibliothek.</param>
    public static List<object> Menu(Window owner, IReadOnlyList<SessionInfo> sel, Action changed, bool keys = false)
    {
        var items = new List<object>();
        if (sel.Count == 0) return items;
        var one = sel.Count == 1 ? sel[0] : null;
        var usable = sel.Where(Usable).ToList();
        void Add(string label, Action a, string? glyph = null, string? key = null) => items.Add(U.Mi(label, keys && key != null ? Loc.Keys(key) : null, a, glyph));
        void Line() { if (items.Count > 0 && items[^1] is not Separator) items.Add(new Separator()); }

        if (usable.Count > 0)
        {
            Add(one != null ? Loc.L("Öffnen", "Open") : Loc.F("{0} öffnen", "Open {0}", Math.Min(usable.Count, 5)), () => Open(usable), Theme.IOpen, "Enter");
            var export = U.Mi(Loc.L("Exportieren als", "Export as"), null, null, Theme.IExport);
            foreach (var i in ExportItems(owner, usable, changed)) export.Items.Add(i);
            items.Add(export);
            if (usable.Count == 2) Add(Loc.L("Miteinander vergleichen", "Compare with each other"), () => Compare(owner, usable), Theme.ICompare);
        }
        if (one is { Archive: true }) Add(Loc.L("In die Bibliothek übernehmen", "Add to library"), () => _ = SessionImport.Unpack(owner, one.Path, changed), Theme.ISave);
        Line();
        if (one is { Archive: false, Recording: false })
        {
            Add(Loc.L("Umbenennen …", "Rename …"), () => Rename(owner, one, changed), Theme.IEdit, "F2");
            if (Usable(one)) Add(Loc.L("Als Datei weitergeben …", "Share as a file …"), () => PackDialog.Show(owner, one.Path), Theme.IPack);
            Line();
        }
        if (one != null) Add(Loc.L("Im Explorer zeigen", "Show in Explorer"), () => Shell.Reveal(one.Path), Theme.IFolder);
        Add(Loc.L("Pfad kopieren", "Copy path"), () => Shell.CopyPath(string.Join(Environment.NewLine, sel.Select(x => x.Path))), Theme.ICopy);
        var recent = AppSettings.Load().RecentSessions;
        if (sel.Any(s => recent.Contains(s.Path, StringComparer.OrdinalIgnoreCase)))
            Add(Loc.L("Aus „Zuletzt“ entfernen", "Remove from “Recent”"), () => { var s = AppSettings.Load(); foreach (var x in sel) s.RemoveRecent(x.Path); changed(); });
        Line();
        if (sel.Any(HasExports)) Add(Loc.L("Exporte löschen …", "Delete exports …"), () => DeleteExports(owner, sel, changed));
        if (!sel.Any(s => s.Recording)) Add(Loc.L("Löschen …", "Delete …"), () => Delete(owner, sel, changed), Theme.IDelete, "Delete");
        return items;
    }

    /// <summary>Formate für „Exportieren als“; bei einer einzelnen Aufnahme führt der letzte Eintrag in den Exportdialog des Editors.</summary>
    public static List<object> ExportItems(Window owner, IReadOnlyList<SessionInfo> sel, Action changed)
    {
        var items = new List<object>();
        foreach (var (id, name, info, glyph) in ExportRunner.QuickFormats(sel.Count == 1 ? sel[0].ProfileId : null))
        {
            string f = id;
            items.Add(U.MiInfo(name, info, () => _ = ExportAs(owner, sel, f, changed), glyph));
        }
        if (sel.Count != 1) return items;
        items.Add(new Separator());
        items.Add(U.Mi(Loc.L("Alle Formate und Optionen …", "All formats and options …"), null, () => UiApp.Instance.OpenViewer(sel[0].Path).ShowExportDialog(AppState.Load().Export.LastFormat ?? "pdf")));
        return items;
    }

    public static void Open(IEnumerable<SessionInfo> sel) { foreach (var s in sel.Where(s => s.State != "unreadable").Take(5).ToList()) UiApp.Instance.OpenViewer(s.Path); }

    /// <summary>Zwei Aufnahmen nebeneinander; links steht die ältere.</summary>
    static void Compare(Window owner, IReadOnlyList<SessionInfo> two)
    {
        try
        {
            var pair = two.OrderBy(s => s.StartUtc).ToList();
            new CompareWindow(pair[0].Path, pair[1].Path) { Owner = owner }.Show();
        }
        catch (Exception ex) { UiApp.ShowError(ex); }
    }

    // =====================================================================================
    // Exportieren, ohne den Editor zu öffnen
    // =====================================================================================

    /// <summary>
    /// Eine Aufnahme: gleich an den gemerkten Ort, wie im Editor. Mehrere: in einen gemeinsamen Ordner, mit einer Übersicht am Ende.
    /// Aufnahmen mit ungeprüften Eingaben werden nie ungefragt ausgegeben – dort folgt zuerst die Durchsicht im Editor.
    /// </summary>
    static async Task ExportAs(Window owner, IReadOnlyList<SessionInfo> sel, string format, Action changed)
    {
        try
        {
            if (sel.Count > 1) { await ExportMany(owner, sel, format, changed); return; }
            var s = sel[0];
            // im Editor geöffnet: dort exportieren, damit gerade getippter Text dabei ist
            if (UiApp.Instance.ViewerFor(s.Path) != null) { UiApp.Instance.OpenViewer(s.Path).QuickExport(format); return; }
            owner.Cursor = System.Windows.Input.Cursors.Wait;
            ExportRequest? req;
            try { req = await Task.Run(() => Prepare(s, format, null, open: false)); }
            finally { owner.Cursor = null; }
            if (req == null) { UiApp.Instance.OpenViewer(s.Path).QuickExport(format); return; }
            if (await ExportRunner.Run(owner, s.Path, req, req.Language ?? AppSettings.Load().Language) is { } r) ExportResultDialog.Show(owner, r, format);
            changed();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { UiApp.ShowError(ex); }
    }

    /// <summary>Auftrag mit den gemerkten Optionen; null = erst müssen Eingaben durchgesehen werden.</summary>
    /// <param name="open">Gerade im Editor geöffnet – dort ist alles schon geschehen.</param>
    static ExportRequest? Prepare(SessionInfo s, string format, string? folder, bool open)
    {
        var st = AppState.Load();
        var settings = AppSettings.Load();
        using var view = SessionView.Open(s.Path, lang: st.PeekSession(s.Id)?.Export?.Str("language") ?? settings.Language);
        // noch nie im Editor gewesen: Vorlage, Anrede und Aufräumen nachholen, damit dasselbe herauskommt wie dort
        if (!open) FirstOpen.Prepare(view, settings);
        if (view.UnreviewedCount > 0 && Exporter.Normalize(format) != "ki") return null;
        var req = ExportRunner.Initial(view, format, st);
        req.Target = folder == null ? ExportRunner.QuickTarget(view, req, st) : Exporter.FreeTarget(ExportRunner.Target(view, req, folder));
        if (folder == null) ExportRunner.Remember(view, req, null);
        return req;
    }

    static async Task ExportMany(Window owner, IReadOnlyList<SessionInfo> sel, string format, Action changed)
    {
        string? last = AppState.Load().Export.Formats.TryGetValue(format, out var o) ? o.Str("folder") : null;
        using var pick = new System.Windows.Forms.FolderBrowserDialog
        {
            UseDescriptionForTitle = true, Description = Loc.F("Ordner für {0} Dateien", "Folder for {0} files", sel.Count),
            SelectedPath = last is { Length: > 0 } && Directory.Exists(last) ? last : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pick.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        string folder = pick.SelectedPath;
        var made = new List<string>(); var pending = new List<SessionInfo>(); var failed = new List<string>();
        var settings = AppSettings.Load();
        var open = sel.Where(s => UiApp.Instance.IsOpenInViewer(s.Path)).Select(s => s.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool cancelled = await ExportProgressWindow.Run(owner, ExportProgressWindow.HeadingFor(format), (progress, ct) =>
        {
            for (int i = 0; i < sel.Count; i++)
            {
                if (ct.IsCancellationRequested) return true;
                progress.Report(new ExportProgress(i, sel.Count, sel[i].Title));
                try
                {
                    if (Prepare(sel[i], format, folder, open.Contains(sel[i].Path)) is not { } req) { pending.Add(sel[i]); continue; }
                    using var view = FirstOpen.View(sel[i].Path, settings, headless: Exporter.Normalize(format) == "ki", req.Language);
                    using var job = ExportJob.Begin(null, ct);
                    made.Add(Exporter.Run(view, req).Path);
                }
                catch (OperationCanceledException) { return true; }
                catch (Exception ex) { failed.Add(sel[i].Title + ": " + ex.Message); }
            }
            return false;
        });
        changed();
        if (cancelled && made.Count == 0) return;
        ExportResultDialog.ShowMany(owner, folder, sel.Count, made, failed, pending.Select(s => (Loc.F("„{0}“ enthält Eingaben, die Sie erst ansehen sollten.", "“{0}” contains input you should look at first.", s.Title),
            Loc.L("Ansehen", "Review"), (Action)(() => UiApp.Instance.OpenViewer(s.Path).QuickExport(format)))));
    }

    // =====================================================================================
    // Verwalten
    // =====================================================================================

    public static void Rename(Window owner, SessionInfo s, Action changed)
    {
        if (s.Archive) { Msg.Show(Loc.L("Eine .steprec-Datei ist schreibgeschützt. Zum Umbenennen bitte zuerst in die Bibliothek übernehmen.", "A .steprec file is read-only. Add it to the library first to rename it."), Title); return; }
        if (s.Recording) return;
        var d = new InputDialog(Loc.L("Titel der Aufnahme", "Title of the recording"), s.Title, line: true) { Owner = owner };
        if (d.ShowDialog() != true || d.Value.Trim().Length == 0) return;
        if (UiApp.Instance.ViewerFor(s.Path) is { } v) v.RenameTo(d.Value.Trim());
        else if (!SessionEdits.SetTitle(s.Path, d.Value)) { Msg.Show(Loc.L("Die Aufnahme wurde gerade an anderer Stelle geändert; bitte erneut versuchen.", "The recording was just changed elsewhere; please try again."), Title); return; }
        changed();
    }

    public static async void Delete(Window owner, IReadOnlyList<SessionInfo> sel, Action changed)
    {
        if (sel.Count == 0) return;
        if (sel.Any(s => UiApp.Instance.IsOpenInViewer(s.Path) || s.Recording)) { Msg.Show(Loc.L("Geöffnete oder laufende Aufnahmen können nicht gelöscht werden. Bitte zuerst den Editor schließen.", "Open or running recordings cannot be deleted. Please close the editor first."), Title); return; }
        string what = sel.Count == 1 ? Loc.F("„{0}“", "“{0}”", sel[0].Title) : Loc.N(sel.Count, "1 Aufnahme", "{0} Aufnahmen", "1 recording", "{0} recordings");
        bool bin = sel.All(s => RecycleBin.LikelyAvailable(s.Path));
        if (Msg.Show(bin ? Loc.F("{0} in den Papierkorb verschieben?", "Move {0} to the recycle bin?", what)
                    : Loc.F("{0} löschen?\n\nFür dieses Laufwerk gibt es vermutlich keinen Papierkorb – es wird vorher noch einmal gefragt.", "Delete {0}?\n\nThis drive probably has no recycle bin – you will be asked again first.", what),
                Loc.L("Löschen", "Delete"), MessageBoxButton.YesNo, MessageBoxImage.Question, yes: Loc.L("Löschen", "Delete"), no: Loc.L("Abbrechen", "Cancel")) != MessageBoxResult.Yes) return;
        var paths = sel.Select(s => s.Path).ToList();
        try
        {
            string? error = null;
            var result = await ExportProgressWindow.Run(owner, Loc.L("Wird gelöscht …", "Deleting …"), (_, _) => RecycleBin.Delete(paths, out error));
            if (result == RecycleResult.NoRecycleBin)
            {
                if (Msg.Show(Loc.F("Für dieses Laufwerk gibt es keinen Papierkorb.\n\n{0} endgültig löschen? Das lässt sich nicht rückgängig machen.", "This drive has no recycle bin.\n\nDelete {0} permanently? This cannot be undone.", what),
                        Loc.L("Endgültig löschen", "Delete permanently"), MessageBoxButton.YesNo, MessageBoxImage.Warning, yes: Loc.L("Endgültig löschen", "Delete permanently"), no: Loc.L("Abbrechen", "Cancel")) != MessageBoxResult.Yes) return;
                foreach (var p in paths)
                    try { if (File.Exists(p)) File.Delete(p); else Directory.Delete(p, true); }
                    catch (Exception ex) { UiApp.ShowError(ex); break; }
            }
            else if (result == RecycleResult.Failed) Msg.Show(Loc.F("Löschen fehlgeschlagen: {0}", "Delete failed: {0}", error ?? "?"), Title);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { UiApp.ShowError(ex); }
        var settings = AppSettings.Load();
        foreach (var p in paths) if (!Directory.Exists(p) && !File.Exists(p)) settings.RemoveRecent(p);
        changed();
    }

    static async void DeleteExports(Window owner, IReadOnlyList<SessionInfo> all, Action changed)
    {
        var sel = all.Where(HasExports).ToList();
        long bytes = sel.Sum(s => SessionCatalog.SizeOnDisk(s.Path, exportsOnly: true));
        if (Msg.Show(Loc.F("Exporte von {0} löschen ({1})? Die Aufnahmen selbst bleiben erhalten.", "Delete exports of {0} ({1})? The recordings themselves are kept.", Loc.N(sel.Count, "1 Aufnahme", "{0} Aufnahmen", "1 recording", "{0} recordings"), Loc.Bytes(bytes)),
                Loc.L("Exporte löschen", "Delete exports"), MessageBoxButton.YesNo, MessageBoxImage.Question, yes: Loc.L("Exporte löschen", "Delete exports"), no: Loc.L("Abbrechen", "Cancel")) != MessageBoxResult.Yes) return;
        var dirs = sel.Select(s => Path.Combine(s.Path, "export")).ToList();
        try
        {
            string? error = null;
            var r = await ExportProgressWindow.Run(owner, Loc.L("Wird gelöscht …", "Deleting …"), (_, _) => RecycleBin.Delete(dirs, out error));
            if (r == RecycleResult.NoRecycleBin && Msg.Show(Loc.L("Kein Papierkorb auf diesem Laufwerk. Exporte endgültig löschen?", "No recycle bin on this drive. Delete exports permanently?"), Title, MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    yes: Loc.L("Endgültig löschen", "Delete permanently"), no: Loc.L("Abbrechen", "Cancel")) == MessageBoxResult.Yes)
                foreach (var d in dirs) try { Directory.Delete(d, true); } catch (Exception ex) { AppLog.Write("Exporte löschen: " + ex.Message); }
            else if (r == RecycleResult.Failed) Msg.Show(error ?? "?", Title);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { UiApp.ShowError(ex); }
        changed();
    }
}
