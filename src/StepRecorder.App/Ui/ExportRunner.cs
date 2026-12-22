using System.Windows;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Gemeinsamer Weg aller Exporte aus der Oberfläche – Editor, Bibliothek und Startseite: Vorbelegung mit den zuletzt benutzten
/// Optionen, Ziel, Lauf im Hintergrund mit Fortschritt und „Abbrechen“, verständliche Meldungen statt Fehlertexten.
/// </summary>
static class ExportRunner
{
    /// <summary>Schlüssel, unter dem sich das Programm den letzten Export einer Aufnahme merkt.</summary>
    public static string Key(SessionView view) => view.Session.SessionId is { Length: > 0 } id ? id : view.Session.Path;

    /// <summary>
    /// Formate, die ohne Rückfrage mit den zuletzt benutzten Optionen entstehen. Vorn steht das zuletzt benutzte, danach,
    /// was zum Zweck der Aufnahme passt: bei Fehlern und Support-Fällen der Fehlerbericht, bei KI-Spuren das KI-Paket.
    /// </summary>
    public static (string id, string name, string info, string glyph)[] QuickFormats(string? purpose)
    {
        var all = new List<(string id, string name, string info, string glyph)>
        {
            ("pdf", "PDF", Loc.L("zum Drucken und Weitergeben", "to print and share"), Theme.IDoc),
            ("docx", "Word", Loc.L("zum Weiterbearbeiten", "to keep editing"), Theme.IEdit),
            ("html", "HTML", Loc.L("eine Datei für den Browser", "one file for the browser"), Theme.IGlobe),
            ("pptx", "PowerPoint", Loc.L("eine Folie je Schritt", "one slide per step"), Theme.IMonitor),
        };
        if (purpose is "bugRepro" or "support") all.Insert(0, ("bugreport", Loc.L("Fehlerbericht", "Bug report"), Loc.L("Schritte, Umgebung und Bilder für ein Ticket", "steps, environment and images for a ticket"), Theme.IWarn));
        if (purpose == "aiTrace") all.Insert(0, ("ki", Loc.L("KI-Paket", "AI package"), Loc.L("Bilder und Protokoll für ChatGPT, Claude & Co.", "images and log for ChatGPT, Claude & co."), Theme.IRobot));
        string? last = AppState.Load().Export.LastFormat;
        return all.Where(f => Exporter.IsKnownFormat(f.id)).OrderBy(f => f.id == last ? 0 : 1).ToArray();
    }

    /// <summary>Vorbelegung: zuletzt gewählte Optionen dieses Formats, Sprache wie beim letzten Export dieser Aufnahme.</summary>
    public static ExportRequest Initial(SessionView view, string format, AppState st)
    {
        ExportRequest r;
        if (st.Export.Formats.TryGetValue(format, out var o)) r = ExportRequest.FromJson(o);
        else
        {
            r = new ExportRequest();
            var doc = DocSettings.From(view.Edits.Obj("guide"));
            r.View = doc.View; r.Overview = doc.Overview;
        }
        r.Format = format; r.Target = null;
        r.Language = st.PeekSession(Key(view))?.Export?.Str("language") ?? view.Language;
        return r;
    }

    /// <param name="folder">null = zuletzt genutzter Ordner dieses Formats, "" = export\ der Aufnahme, sonst dieser Ordner.</param>
    public static string Target(SessionView view, ExportRequest r, string? folder)
    {
        if (folder == null && AppState.Load().Export.Formats.TryGetValue(Exporter.Normalize(r.Format), out var o)) folder = o.Str("folder");
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) folder = null;
        return Exporter.DefaultTarget(view, r.Format, folder, r.Template, r.Language, r.MdLegacy);
    }

    /// <summary>
    /// Ziel für einen Export ohne Rückfrage: ersetzt nur, was aus dieser Aufnahme stammt (letzter Export oder Datei im Ordner der
    /// Aufnahme) – sonst bekommt die Datei einen freien Namen.
    /// </summary>
    public static string QuickTarget(SessionView view, ExportRequest r, AppState st)
    {
        string target = Target(view, r, null);
        bool own = string.Equals(st.PeekSession(Key(view))?.Export?.Str("target"), target, StringComparison.OrdinalIgnoreCase)
                   || !view.Session.ReadOnly && Path.GetFullPath(target).StartsWith(Path.GetFullPath(Exporter.SessionExportDir(view)) + "\\", StringComparison.OrdinalIgnoreCase);
        return own ? target : Exporter.FreeTarget(target);
    }

    /// <summary>Optionen, Ordner und Ziel für das nächste Mal merken.</summary>
    /// <param name="folderChoice">null = Ordner unverändert, "" = Standardordner, sonst dieser Ordner.</param>
    public static void Remember(SessionView view, ExportRequest req, string? folderChoice)
    {
        try
        {
            string format = Exporter.Normalize(req.Format), sessionExport = Path.GetFullPath(Exporter.SessionExportDir(view));
            AppState.Update(st =>
            {
                st.Export.LastFormat = format;
                var o = req.ToJson(); o.Remove("target"); o.Remove("language");
                string? prev = st.Export.Formats.TryGetValue(format, out var p) ? p.Str("folder") : null;
                string? folder = folderChoice == null ? prev : folderChoice.Length == 0 ? null : folderChoice;
                // Ordner innerhalb einer Aufnahme nicht als Vorgabe für andere Aufnahmen merken
                if (folder != null && (Path.GetFullPath(folder) + "\\").StartsWith(sessionExport + "\\", StringComparison.OrdinalIgnoreCase)) folder = null;
                if (folder != null) o["folder"] = folder;
                st.Export.Formats[format] = o;
                var session = st.Session(Key(view));
                // anderes Ziel: Die bisherige Datei ist nicht mehr die, die „Aktualisieren“ ersetzen würde
                if (!string.Equals(session.Export?.Str("target"), req.Target, StringComparison.OrdinalIgnoreCase)) session.ExportFile = session.ExportState = null;
                session.Export = req.ToJson();
            });
        }
        catch (Exception ex) { AppLog.Write("Exportoptionen nicht gemerkt: " + ex.Message); }
    }

    /// <summary>
    /// Export im Hintergrund mit eigener Leseansicht; dauert es länger, erscheint ein Fortschrittsfenster mit „Abbrechen“.
    /// Fehler werden hier gemeldet (Ergebnis null); ein Abbruch kommt als <see cref="OperationCanceledException"/> an und hinterlässt nichts am Ziel.
    /// </summary>
    public static async Task<ExportResult?> Run(Window owner, string path, ExportRequest req, string lang)
    {
        var settings = AppSettings.Load();
        while (true)
        {
            try
            {
                var (result, key, state) = await ExportProgressWindow.Run(owner, ExportProgressWindow.HeadingFor(req.Format), (progress, ct) =>
                {
                    using var view = FirstOpen.View(path, settings, headless: Exporter.Normalize(req.Format) == "ki", lang);
                    using var job = ExportJob.Begin(progress, ct);
                    return (Exporter.Run(view, req), Key(view), EditHistory.Fingerprint(view.Edits));
                });
                // Stand merken: Ändert sich die Anleitung danach, bietet der Editor „Aktualisieren“ an
                AppState.Update(st => { var s = st.Session(key); s.ExportFile = result.Path; s.ExportState = state; s.Dismissed?.Remove(NextSteps.Update); });
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (ExportTargetException ex) { Msg.Show(ex.Message, Loc.L("Exportieren", "Export"), MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            catch (Exception ex) when (TargetLocked(ex, req.Target)) { if (!AskRetryLocked(req)) return null; }
            catch (Exception ex) { UiApp.ShowError(ex); return null; }
        }
    }

    /// <summary>
    /// Ist das Ziel von einem anderen Programm gesperrt? Beim Ersetzen meldet Windows dann oft nur „Zugriff verweigert“ –
    /// deshalb wird bei dieser Meldung nachgesehen, ob sich die Zieldatei exklusiv öffnen lässt. Echte Rechteprobleme
    /// (schreibgeschützter Ordner) bleiben normale Fehler.
    /// </summary>
    static bool TargetLocked(Exception ex, string? target)
    {
        static bool Sharing(IOException io) => (io.HResult & 0xFFFF) is 32 or 33;   // Freigabe- bzw. Sperrverletzung
        if (ex is IOException io && Sharing(io)) return true;
        if (ex is not UnauthorizedAccessException || string.IsNullOrEmpty(target) || !File.Exists(target)) return false;
        try { using var f = File.Open(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (IOException probe) { return Sharing(probe); }
        catch { return false; }
    }

    /// <summary>
    /// Zieldatei ist noch geöffnet (z. B. in Word oder einem PDF-Programm): mit den Knöpfen „Wiederholen“ und „Abbrechen“
    /// fragen (seit .NET 10 eigene MessageBox-Schaltflächen) – nach dem Schließen genügt ein Klick.
    /// </summary>
    static bool AskRetryLocked(ExportRequest req)
    {
        string file = string.IsNullOrEmpty(req.Target) ? Loc.L("Die Datei", "The file") : Loc.F("„{0}“", "“{0}”", Path.GetFileName(req.Target.TrimEnd('\\', '/')));
        return Msg.Show(Loc.F("Die Zieldatei ist noch geöffnet\n\n{0} ist in einem anderen Programm geöffnet, zum Beispiel in Word oder einem PDF-Programm. Schließen Sie die Datei dort und wählen Sie „Wiederholen“.",
                "The target file is still open\n\n{0} is open in another program, for example Word or a PDF viewer. Close the file there and choose “Retry”.", file),
            Loc.L("Exportieren", "Export"), MessageBoxButton.RetryCancel, MessageBoxImage.Warning) == MessageBoxResult.Retry;
    }
}
