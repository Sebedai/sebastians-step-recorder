using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Lesezeichen (08 §12): Schritte mit einem Stern merken (<c>edits.steps[].bookmark</c>); der Filter der Liste zeigt nur diese.
/// Arbeitsnotiz des Autors – erscheint in keiner Ausgabe. Kürzel Strg+Umschalt+L. Dazu Textbausteine im Editor (Strg+Umschalt+B).
/// </summary>
sealed partial class ViewerWindow
{
    /// <summary>Lesezeichen am gewählten Schritt setzen oder entfernen (bei Mehrfachauswahl: alle wie der erste umgekehrt).</summary>
    void ToggleBookmark()
    {
        var steps = SelSteps; if (steps.Count == 0) return;
        bool on = !steps[0].Bookmarked;
        if (steps.Count > 1) { BulkEdit(steps, se => SetBookmark(se, on)); return; }
        Change(e => SetBookmark(StepEdit(e, steps[0].Anchor), on));
        _status.Text = on ? Loc.F("Lesezeichen gesetzt – nur diese zeigt der Filter über der Liste, entfernen mit {0}", "Bookmark set – the filter above the list shows only these, remove with {0}", Cmd("bookmark").Gesture) : Loc.L("Lesezeichen entfernt", "Bookmark removed");
    }

    static void SetBookmark(JsonObject se, bool on) { if (on) se["bookmark"] = true; else se.Remove("bookmark"); }

    /// <summary>Stern im Detailbereich: zeigt und schaltet das Lesezeichen des Schritts.</summary>
    FrameworkElement BookmarkButton(ViewStep s)
    {
        string label = s.Bookmarked ? Loc.L("Lesezeichen entfernen", "Remove bookmark") : Loc.L("Lesezeichen setzen", "Set bookmark");
        var b = U.Ghost(s.Bookmarked ? Theme.IStarFill : Theme.IStar, null, ToggleBookmark, $"{label} ({Cmd("bookmark").Gesture})");
        b.Named(label, Loc.L("Nur für Sie: erscheint in keiner Ausgabe", "Just for you: appears in no output"));
        if (s.Bookmarked) b.Foreground = Theme.Warn;
        b.Margin = new Thickness(0); b.Padding = new Thickness(8, 5, 8, 5); b.MinHeight = 30;
        b.IsEnabled = !_view.Session.ReadOnly;
        return b;
    }

    // ---------------- Textbausteine ----------------

    /// <summary>
    /// Strg+Umschalt+B: Textbaustein an der Schreibmarke einfügen – in das gerade bearbeitete Feld, sonst in den Anleitungstext des
    /// Schritts. In formatierten Feldern steht der Befehl auch im Menü „+“ der Formatleiste.
    /// </summary>
    void InsertSnippet()
    {
        var focused = Keyboard.FocusedElement;
        if (focused != null && Up<RichEdit>(focused) is { IsReadOnly: false } rich) { SnippetUi.ShowMenu(this, rich, rich.InsertText); return; }
        if (focused is TextBox { IsReadOnly: false } tb && tb != _search) { SnippetUi.ShowMenu(this, tb, () => tb, null); return; }
        if (Sel == null || _view.Session.ReadOnly) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (_editBody is { } body) { body.FocusEnd(); SnippetUi.ShowMenu(this, body, body.InsertText); } });
    }
}
