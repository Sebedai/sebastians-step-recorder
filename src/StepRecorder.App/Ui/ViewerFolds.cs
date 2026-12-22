using System.Windows;
using System.Windows.Controls;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Aufklappbare Abschnitte des Detailbereichs: Selteneres bleibt zugeklappt, der Untertitel sagt aber schon, was darin gilt.
/// Auf- und Zuklappen merkt sich der Editor für alle Aufnahmen.
/// </summary>
sealed partial class ViewerWindow
{
    Dictionary<string, bool> _folds = new();

    bool FoldOpen(string id, bool byDefault = false) => _folds.TryGetValue(id, out var v) ? v : byDefault;

    void SetFold(string id, bool open)
    {
        if (FoldOpen(id) == open && _folds.ContainsKey(id)) return;
        _folds[id] = open;
        try { AppState.Update(st => st.Viewer.Folds = new(_folds)); } catch (Exception ex) { AppLog.Write("Abschnitte: " + ex.Message); }
    }

    /// <summary>
    /// Abschnitt mit Überschrift und kurzer Angabe, was darin eingestellt ist. <paramref name="build"/> läuft erst beim Aufklappen –
    /// umfangreiche Angaben kosten so nichts, solange sie niemand ansieht.
    /// </summary>
    Expander Fold(string id, string title, string? summary, Action<StackPanel> build, bool open = false)
    {
        var head = U.Col(U.Text(title, Theme.FsBody, true));
        if (!string.IsNullOrEmpty(summary))
        {
            var sub = U.Text(summary, Theme.FsCaption, fg: Theme.Muted, margin: new Thickness(0, 2, 0, 0));
            sub.TextWrapping = TextWrapping.NoWrap; sub.TextTrimming = TextTrimming.CharacterEllipsis;
            head.Children.Add(sub);
        }
        var inner = new StackPanel();
        bool built = false;
        void Build() { if (built) return; built = true; build(inner); }
        var ex = Anim.Calm(new Expander { Header = head, Content = inner, IsExpanded = FoldOpen(id, open), Margin = new Thickness(0, 0, 0, 8) });
        ex.Named(title, summary);
        if (ex.IsExpanded) Build();
        // Die Ereignisse steigen auf: ein Aufklapper IN diesem Abschnitt meldet sich auch hier
        ex.Expanded += (_, e) => { if (!ReferenceEquals(e.OriginalSource, ex)) return; Build(); SetFold(id, true); };
        ex.Collapsed += (_, e) => { if (ReferenceEquals(e.OriginalSource, ex)) SetFold(id, false); };
        _details.Children.Add(ex);
        return ex;
    }

    /// <summary>Aufklappbarer Abschnitt, dessen Inhalt gleich aufgebaut wird (Titelseite und Einleitung).</summary>
    StackPanel FoldSection(string id, string title, string? summary = null, string? hint = null, bool open = false)
    {
        StackPanel? box = null;
        var ex = Fold(id, title, summary, p => box = p, open);
        if (box == null) { box = (StackPanel)ex.Content; }
        if (hint != null) box.Children.Add(U.Hint(hint, new Thickness(0, 0, 0, 12)));
        return box;
    }
}
