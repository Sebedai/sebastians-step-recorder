using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Exportieren aus dem Editor: Dialog mit gemerkten Optionen, Export im Hintergrund (eigene Leseansicht, Fortschritt,
/// „Abbrechen“), Ergebnisfenster; Strg+Umschalt+E wiederholt den letzten Export dieser Aufnahme ohne Rückfrage.
/// </summary>
sealed partial class ViewerWindow
{
    bool _exporting;

    /// <summary>Fehlerbericht als Markdown in die Zwischenablage (Bilder bleiben weg – dafür den Export „Fehlerbericht“ nutzen).</summary>
    async void CopyBugReport()
    {
        if (!ReviewedFor("bugreport")) return;
        string tmp = Path.Combine(_view.Session.ReadOnly ? Path.GetTempPath() : Path.Combine(_view.Session.Path, "export", ".tmp"), "bug-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string path = _path, lang = _view.Language;
            var settings = AppSettings.Load();
            var r = await ExportProgressWindow.Run(this, Loc.L("Fehlerbericht wird erstellt …", "Creating bug report …"), (_, ct) =>
            {
                using var v = FirstOpen.View(path, settings, headless: false, lang);
                return GuideExport.Export(v, new GuideOptions { Format = "bugreport", OutPath = Path.Combine(tmp, "bericht.md"), Language = lang, Importance = "secondary" });
            });
            var text = System.Text.RegularExpressions.Regex.Replace(r.Text ?? "", @"(?m)^\s*!\[[^\]]*\]\(bilder/[^)]*\)\s*$\n?", "");
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^## [^\n]+\n\n(?:- bilder/[^\n]*\n)+\n?", "");
            var d = new DataObject(); d.SetText(text);
            SetClipboard(d, Loc.L("Fehlerbericht kopiert – zum Einfügen in ein Ticket", "Bug report copied – paste it into a ticket"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { UiApp.ShowError(ex); }
        catch (OperationCanceledException) { }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }

    /// <summary>Ausgaben ohne Platzhalter für ungeprüfte Eingaben verlangen vorher die Durchsicht.</summary>
    bool ReviewedFor(string format)
    {
        if (_view.UnreviewedCount == 0 || Exporter.Normalize(format) == "ki") return true;
        if (Msg.Show(Loc.N(_view.UnreviewedCount,
                "1 auffällige Eingabe ist noch nicht durchgesehen. Die Ausgabe kann erst nach der Durchsicht erstellt werden.\n\nJetzt prüfen?",
                "{0} auffällige Eingaben sind noch nicht durchgesehen. Die Ausgabe kann erst nach der Durchsicht erstellt werden.\n\nJetzt prüfen?",
                "1 conspicuous input has not been reviewed yet. The output can only be created after the review.\n\nReview now?",
                "{0} conspicuous inputs have not been reviewed yet. The output can only be created after the review.\n\nReview now?"),
                Loc.L("Durchsicht", "Review"), MessageBoxButton.YesNo, MessageBoxImage.Information, yes: Loc.L("Jetzt ansehen", "Review now"), no: Loc.L("Abbrechen", "Cancel")) == MessageBoxResult.Yes)
            ShowReview();
        return _view.UnreviewedCount == 0;
    }

    public void ShowExportDialog(string format)
    {
        if (_exporting) return;
        format = Exporter.Normalize(format);
        if (!ReviewedFor(format)) return;
        var st = AppState.Load();
        var initial = ExportRunner.Initial(_view, format, st);
        var last = st.PeekSession(SessionKey)?.Export;
        string? lastTarget = last != null && Exporter.Normalize(last.Str("format") ?? "") == format ? last.Str("target") : null;
        var d = new ExportDialog(initial, (r, folder) => ExportRunner.Target(_view, r, folder), lastTarget) { Owner = this };
        var findings = Findings();
        if (findings.Count > 0) d.ShowQuality(QualitySummary(findings), findings.Any(f => f.Severity == "warning"), ShowQuality);
        string estPath = _path, estLang = _view.Language;
        d.Estimator = (r, ct) =>
        {
            using var v = SessionView.Open(estPath, headless: true, lang: r.Language ?? estLang);
            var e = KiPackage.Estimate(v, new KiOptions { Detail = r.Detail ?? "standard", ImageProfile = r.ImageProfile ?? "compatible", Language = r.Language, View = r.View ?? "screen" }, ct);
            string text = Loc.F("Geschätzt: ≈ {0} Tokens ({1} Text, {2} Bilder) · {3}", "Estimated: ≈ {0} tokens ({1} text, {2} images) · {3}",
                e.Total.ToString("N0", Loc.Culture), e.TextTokens.ToString("N0", Loc.Culture), e.ImageTokens.ToString("N0", Loc.Culture),
                Loc.N(e.Images, "1 Bild", "{0} Bilder", "1 image", "{0} images"));
            var lang = Loc.Lang;
            var hints = KiPackage.SizeHints(e.Images, e.Total, lang).Select(h => h.text);
            return (string.Join(" ", new[] { text }.Concat(hints)), e.Hints.Any(h => h.warning));
        };
        if (d.ShowDialog() != true) return;
        var req = d.Request;
        ExportRunner.Remember(_view, req, d.FolderChoice);
        if (req.Format is "ki" or "ahk" or "ahk-ki")
        {
            var prefs = AppSettings.Load();
            if (prefs.ExportReadable != req.Readable) { prefs.ExportReadable = req.Readable; prefs.Save(); }
        }
        RunExport(req);
    }

    /// <summary>Strg+Umschalt+E: letzten Export dieser Aufnahme mit denselben Optionen und demselben Ziel wiederholen.</summary>
    void RepeatLastExport()
    {
        if (_exporting) return;
        var o = AppState.Load().PeekSession(SessionKey)?.Export;
        if (o == null) { ShowExportDialog(AppState.Load().Export.LastFormat ?? "html"); return; }
        var r = ExportRequest.FromJson(o);
        if (!ReviewedFor(r.Format)) return;
        if (string.IsNullOrWhiteSpace(r.Target)) r.Target = null;
        RunExport(r);
    }

    /// <summary>Export im Hintergrund, danach das Ergebnis mit „Öffnen“; ein Abbruch hinterlässt nichts am Ziel.</summary>
    async void RunExport(ExportRequest req)
    {
        if (_exporting) return;
        _exporting = true;
        ExportResult? r = null;
        try { r = await ExportRunner.Run(this, _path, req, req.Language ?? _view.Language); }
        catch (OperationCanceledException) { _status.Text = Loc.L("Export abgebrochen – am Ziel wurde nichts verändert.", "Export cancelled – nothing was changed at the target."); }
        catch (Exception ex) { UiApp.ShowError(ex); }
        finally { _exporting = false; }
        if (r == null) return;
        _status.Text = Loc.F("Exportiert: {0}", "Exported: {0}", r.Path);
        _staleExport = null;
        UpdateHint();
        ExportResultDialog.Show(this, r, req.Format);
    }
}
