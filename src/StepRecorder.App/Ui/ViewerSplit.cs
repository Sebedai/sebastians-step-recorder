using System.Windows;
using System.Windows.Controls;
using StepRecorder.Data;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>Schritt teilen und Ergebnis als eigenen Schritt (13, Paket 34).</summary>
sealed partial class ViewerWindow
{
    void SplitStep()
    {
        if (Sel is not { } s || _view.Session.ReadOnly || s.TextSection) return;
        InlineCommit();
        string title = s.AuthorTitle ?? s.Title;
        // Vorschlag: Mitte an einer Satzgrenze; die Formatierung bleibt erhalten
        var doc = s.BodyRich?.Doc ?? StepRecorder.Text.RichDoc.Parse(StepRecorder.Text.RichDoc.Escape(s.AuthorBody ?? s.Guide));
        var (b1, b2) = StepSplit.SplitRich(doc);
        var d = new SplitDialog(title, b1, title, b2, _view.Language) { Owner = this };
        if (d.ShowDialog() != true) return;
        var (t1, r1) = d.Body1; var (t2, r2) = d.Body2;
        long anchor = 0;
        var shown = StepSplit.Shown(_view);
        Change(e => anchor = StepSplit.Split(e, shown, s, _view.Language, d.Title1, t1.Trim(), d.Title2, t2.Trim(), r1, r2));
        JumpTo(anchor, null);
        _status.Text = Loc.L("Schritt geteilt – der neue Schritt zeigt das Bild nach der Aktion. Die Aufnahme selbst bleibt unverändert.", "Step split – the new step shows the image after the action. The recording itself stays unchanged.");
    }

    void ResultStep()
    {
        if (Sel is not { } s || _view.Session.ReadOnly) return;
        if (s.PostFrame == null && s.PreFrame == null) { _status.Text = Loc.L("Dieser Schritt hat kein Bild.", "This step has no image."); return; }
        long anchor = 0;
        var shown = StepSplit.Shown(_view);
        Change(e => anchor = StepSplit.Result(e, shown, s, Loc.For(_view.Language, "Ergebnis", "Result"), ""));
        JumpTo(anchor, null);
        _status.Text = Loc.L("Ergebnisschritt eingefügt – mit dem Bild nach der Aktion.", "Result step inserted – with the image after the action.");
    }
}

/// <summary>Zwei Hälften eines Schritts bearbeiten.</summary>
sealed class SplitDialog : DialogWindow
{
    readonly TextBox _t1 = new(), _t2 = new();
    readonly RichEdit _b1, _b2;
    public string Title1 => _t1.Text.Trim();
    public (string text, bool rich) Body1 => _b1.Value();
    public string Title2 => _t2.Text.Trim();
    public (string text, bool rich) Body2 => _b2.Value();

    /// <param name="b1">Auszeichnung der ersten Hälfte (<see cref="StepSplit.SplitRich"/>).</param>
    public SplitDialog(string t1, string b1, string t2, string b2, string lang)
    {
        _b1 = new RichEdit(null, 70, 8000, lang, barAlways: false) { AutoCommit = false }; _b2 = new RichEdit(null, 70, 8000, lang, barAlways: false) { AutoCommit = false };
        Title = AppInfo.DisplayName; Width = 620; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
        Theme.Prepare(this, Theme.Surface);
        _t1.Text = t1; _b1.Load(b1, true); _t2.Text = t2; _b2.Load(b2, true);
        var p = new StackPanel { Children =
        {
            U.Hint(Loc.L("Der erste Teil bleibt am Schritt (Bild vor der Aktion), der zweite wird ein neuer Schritt mit dem Bild danach.", "The first part stays with the step (image before the action), the second becomes a new step with the image after it."), new Thickness(0, 0, 0, 10)),
            U.Field(Loc.L("Teil 1 – Überschrift", "Part 1 – heading"), _t1), U.Field(Loc.L("Teil 1 – Text", "Part 1 – text"), _b1),
            U.Field(Loc.L("Teil 2 – Überschrift", "Part 2 – heading"), _t2), U.Field(Loc.L("Teil 2 – Text", "Part 2 – text"), _b2),
        } };
        U.Dialog(this, Loc.L("Schritt teilen", "Split step"), p, U.Primary(Loc.L("Teilen", "Split"), () => DialogResult = true).OnEnter(), U.Btn(Loc.L("Abbrechen", "Cancel"), () => DialogResult = false));
    }
}
