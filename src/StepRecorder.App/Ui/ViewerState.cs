using System.Windows;
using System.Windows.Controls;
using StepRecorder.Data;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Was sich der Editor merkt (<see cref="AppState"/>): Spaltenbreiten und aufgeklappte Abschnitte für alle Aufnahmen,
/// je Aufnahme den zuletzt gewählten Schritt, ob Nebensächliches eingeblendet ist, und den Bildausschnitt.
/// </summary>
sealed partial class ViewerWindow
{
    double _prefLeft = LeftWide, _prefRight = RightWide;

    string SessionKey => _view.Session.SessionId is { Length: > 0 } id ? id : _path;

    /// <summary>Vor dem ersten Füllen der Liste: Breiten, Abschnitte, Filter, Ansicht.</summary>
    void RestoreLayoutState()
    {
        try
        {
            var st = AppState.Load();
            if (st.Viewer.Left is double l && l >= _leftCol.MinWidth) _prefLeft = l;
            if (st.Viewer.Right is double r && r >= _rightCol.MinWidth) _prefRight = r;
            _leftCol.Width = new GridLength(_prefLeft); _rightCol.Width = new GridLength(_prefRight);
            _folds = st.Viewer.Folds is { } f ? new(f) : new();
            if (st.PeekSession(SessionKey) is { } ss) { _withTrace = ss.All; _display = ss.Display is "window" or "crop" ? ss.Display : "screen"; }
        }
        catch (Exception ex) { AppLog.Write("Editorzustand: " + ex.Message); }
    }

    /// <summary>Nach dem ersten Füllen: zuletzt gewählten Schritt wieder auswählen.</summary>
    void RestoreStep()
    {
        if (AppState.Load().PeekSession(SessionKey)?.Step is long a) SelectAnchor(a);
    }

    public string SessionPath => _path;

    /// <summary>Ersten Schritt auswählen (Sofort-Bildschirmfoto: gleich die Zeichenwerkzeuge).</summary>
    public void SelectFirstStep()
    {
        if (_view.Manual.FirstOrDefault() is { } m) JumpTo(m.Anchor, null);
        else if (_view.All.FirstOrDefault() is { } s) JumpTo(s.Anchor, null);
    }

    /// <summary>Modus „Fehler nachstellen“: zum ersten Marker „Fehler“, sonst zum ersten Absturz oder Hänger springen.</summary>
    public void JumpToFailure()
    {
        var s = _view.All.FirstOrDefault(x => !x.Redacted && x.Kind == "marker" && x.Json.Obj("input")?.Str("markerKind") == "error")
             ?? _view.All.FirstOrDefault(x => !x.Redacted && x.Kind == "system" && x.Json.Obj("input")?.Str("event") is "appExit" or "appHang" or "appEventLog" && x.Json.Obj("input")?.Str("class") != "normal");
        if (s != null) JumpTo(s.Anchor, null);
    }

    /// <summary>Zum Schritt springen (Bibliothek, Prüfungen); mit Suchbegriff wird die Liste darauf gefiltert. Verdeckt ihn ein Filter, fällt der weg.</summary>
    public void JumpTo(long anchor, string? search)
    {
        if (!string.IsNullOrWhiteSpace(search)) _search.Text = search;
        if (SelectAnchor(anchor)) return;
        if (search == null) _search.Text = "";
        SetFilter(trace: _view.All.FirstOrDefault(s => s.Anchor == anchor)?.Importance == "trace" || _withTrace, bookmarks: false, slow: false, unreviewed: false);
        SelectAnchor(anchor);
    }

    /// <summary>Umbenennen von außen (Bibliothek) – über das Overlay mit Rückgängig.</summary>
    public void RenameTo(string title)
    {
        Change(e => { var g = e.Obj("guide") ?? new System.Text.Json.Nodes.JsonObject(); g["title"] = title; e["guide"] = g; });
        UpdateTitle();
    }

    public bool SelectAnchor(long anchor)
    {
        var it = _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag is ViewStep s && s.Anchor == anchor);
        if (it == null) return false;
        SelectOnly(it);
        _list.ScrollIntoView(it);
        return true;
    }

    void SaveUiState()
    {
        try
        {
            AppState.Update(st =>
            {
                st.Viewer.Left = Math.Round(_prefLeft); st.Viewer.Right = Math.Round(_prefRight);
                var ss = st.Session(SessionKey);
                ss.Step = Sel?.Anchor; ss.All = _withTrace; ss.Display = _display;
            });
        }
        catch (Exception ex) { AppLog.Write("Editorzustand: " + ex.Message); }
    }
}
