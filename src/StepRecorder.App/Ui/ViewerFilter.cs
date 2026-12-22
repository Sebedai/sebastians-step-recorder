using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StepRecorder.Data;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Filter der Schrittliste: ein Knopf neben der Suche statt mehrerer Umschalter. Er bietet nur an, was es in dieser Aufnahme gibt;
/// was gerade gilt, steht unter der Suche und lässt sich dort mit einem Klick aufheben.
/// </summary>
sealed partial class ViewerWindow
{
    bool _withTrace, _onlyBookmarks, _onlySlow, _onlyUnreviewed;
    Button _filterBtn = null!;
    readonly WrapPanel _filterChips = new() { Margin = new Thickness(13, 0, 16, 8), Visibility = Visibility.Collapsed };
    Border _langTrack = null!;
    readonly StackPanel _listEmpty = new() { Margin = new Thickness(18, 20, 18, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };

    FrameworkElement BuildListTop()
    {
        var search = new Grid { Margin = new Thickness(16, 14, 16, 10) };
        search.ColumnDefinitions.Add(new ColumnDefinition()); search.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        search.Children.Add(_search);
        _search.TextChanged += (_, _) => Fill();
        _search.PreviewKeyDown += (_, e) =>
        {
            // Esc leert die Suche (beim zweiten Mal zurück in die Liste), Eingabe und Pfeil nach unten springen zu den Treffern
            if (Keyboard.Modifiers != ModifierKeys.None || e.Key is not (Key.Escape or Key.Enter or Key.Down)) return;
            if (e.Key == Key.Escape && _search.Text.Length > 0) _search.Clear();
            else if (_list.SelectedItem is ListBoxItem hit) { _list.ScrollIntoView(hit); hit.Focus(); }
            else if (e.Key == Key.Escape) _list.Focus();
            e.Handled = true;
        };
        _filterBtn = U.Btn(Theme.IFilter, null, () => { }, Loc.L("Liste filtern: mit Spur, nur Lesezeichen, langsame oder ungeprüfte Schritte", "Filter the list: with trace, only bookmarks, slow or unreviewed steps"));
        _filterBtn.Named(Loc.L("Liste filtern", "Filter list"));
        _filterBtn.Margin = new Thickness(8, 0, 0, 0); _filterBtn.Padding = new Thickness(10, 5, 10, 5); _filterBtn.VerticalAlignment = VerticalAlignment.Stretch;
        _filterBtn.Click += (_, _) => OpenMenu(_filterBtn, FilterItems());
        Grid.SetColumn(_filterBtn, 1); search.Children.Add(_filterBtn);

        // Sprache der Texte: nur sichtbar, wenn es wirklich eine zweite Fassung gibt (sonst unter Ansicht › Textsprache)
        var (langTrack, langs) = U.Segmented("tlang", _view.Language == "en" ? 1 : 0, (null, "Deutsch"), (null, "English"));
        _langBtns = langs; _langTrack = langTrack;
        langTrack.ToolTip = Loc.L("Sprache der Texte: Überschriften, Anleitungstexte, Kapitel und Titelseite gibt es je Sprache", "Language of the texts: headings, guide texts, chapters and title page exist per language");
        langTrack.Margin = new Thickness(8, 0, 16, 8);
        langs[0].Checked += (_, _) => { if (IsLoaded) SetTextLanguage("de"); }; langs[1].Checked += (_, _) => { if (IsLoaded) SetTextLanguage("en"); };
        return U.Col(search, _filterChips, langTrack);
    }

    /// <summary>Gibt es Texte in einer anderen Sprache als der Oberfläche – oder wird gerade eine andere gezeigt?</summary>
    bool TwoLanguages()
    {
        if (_view.Language != Loc.Lang) return true;
        string other = Loc.Lang == "de" ? "en" : "de";
        return (_view.Edits.Arr("steps") ?? new()).OfType<System.Text.Json.Nodes.JsonObject>().Any(s => s.Obj("text")?.Obj(other) != null)
            || _view.Edits.Obj("guide")?.Obj("i18n")?.Obj(other) is { Count: > 0 };
    }

    /// <summary>Filter ändern; nicht genannte bleiben, wie sie sind.</summary>
    void SetFilter(bool? trace = null, bool? bookmarks = null, bool? slow = null, bool? unreviewed = null)
    {
        _withTrace = trace ?? _withTrace; _onlyBookmarks = bookmarks ?? _onlyBookmarks; _onlySlow = slow ?? _onlySlow; _onlyUnreviewed = unreviewed ?? _onlyUnreviewed;
        Fill();
    }

    static bool IsSlow(ViewStep s) => !s.Redacted && !s.Manual && (Timing.WaitMsOf(s.Json) ?? 0) >= Timing.SlowMs;

    bool PassesFilter(ViewStep s) => (!_onlyBookmarks || s.Bookmarked) && (!_onlyUnreviewed || s.Unreviewed) && (!_onlySlow || IsSlow(s));

    /// <summary>Einträge des Filtermenüs (auch unter Ansicht › Liste filtern) – mit Anzahl, damit man vorher sieht, ob es sich lohnt.</summary>
    List<object> FilterItems()
    {
        var all = _view.All.Concat(_view.Manual).ToList();
        int trace = _view.All.Count(s => s.Importance == "trace"), marked = all.Count(s => s.Bookmarked), slow = all.Count(IsSlow), open = all.Count(s => s.Unreviewed);
        MenuItem F(string name, int n, bool on, Action toggle, string? tip = null)
        {
            var mi = Check($"{name} ({n})", on, toggle);
            mi.IsEnabled = n > 0 || on; mi.ToolTip = tip;
            return mi;
        }
        return new()
        {
            F(Loc.L("Nebensächliches einblenden", "Show incidental steps"), trace, _withTrace, () => SetFilter(trace: !_withTrace), Loc.L("Auch die Spur zeigen: Mausbewegungen, Fensterwechsel und Ähnliches", "Also show the trace: mouse movements, window switches and the like")), Sep(),
            F(Loc.L("Nur Lesezeichen", "Bookmarks only"), marked, _onlyBookmarks, () => SetFilter(bookmarks: !_onlyBookmarks)),
            F(Loc.L("Nur ungeprüfte Eingaben", "Unreviewed input only"), open, _onlyUnreviewed, () => SetFilter(unreviewed: !_onlyUnreviewed)),
            F(Loc.L("Nur langsame Schritte", "Slow steps only"), slow, _onlySlow, () => SetFilter(slow: !_onlySlow), Loc.F("Schritte, nach denen die Anwendung mindestens {0} brauchte, bis sie bereit war", "Steps after which the application needed at least {0} to be ready", Timing.Ms(Timing.SlowMs, Loc.Lang == "de"))),
        };
    }

    /// <summary>Eine leere Liste erklärt sich: was gerade gilt und der eine Klick, der wieder etwas zeigt.</summary>
    void UpdateListEmpty(SearchQuery query)
    {
        _listEmpty.Children.Clear();
        _listEmpty.Visibility = _list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_list.Items.Count > 0) return;
        void Say(string head, string? hint)
        {
            var h = U.Text(head, Theme.FsBody, true); h.TextWrapping = TextWrapping.Wrap; _listEmpty.Children.Add(h);
            if (hint != null) _listEmpty.Children.Add(U.Hint(hint, new Thickness(0, 4, 0, 0)));
        }
        void Link(string text, Action run)
        {
            var b = U.Btn(null, text, run, null, "Link"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 0);
            _listEmpty.Children.Add(b);
        }
        var all = WithInactive(_view.Effective(guide: false, importance: "all", includeManual: true, ordered: true)).ToList();
        if (all.Count == 0)
            Say(Loc.L("Diese Aufnahme hat keine Schritte", "This recording has no steps"), Loc.L("Es wurde nichts geklickt oder getippt – oder nur außerhalb des Aufnahmebereichs. Mit „Einfügen“ lässt sich die Anleitung auch aus eigenen Bildern und Texten bauen.",
                "Nothing was clicked or typed – or only outside the recording area. With “Insert” you can also build the guide from your own images and texts."));
        else if (!query.IsEmpty)
        {
            int more = all.Count(s => StepSearch.Matches(s, query));
            Say(Loc.F("Kein Schritt passt zu „{0}“", "No step matches “{0}”", _search.Text.Trim()), more == 0 ? null : Loc.N(more, "1 Treffer ist gerade ausgeblendet.", "{0} Treffer sind gerade ausgeblendet.", "1 match is currently hidden.", "{0} matches are currently hidden."));
            if (more > 0) Link(Loc.L("Alle Treffer zeigen", "Show all matches"), () => SetFilter(trace: true, bookmarks: false, slow: false, unreviewed: false));
            Link(Loc.L("Suche löschen", "Clear search"), () => { _search.Clear(); _search.Focus(); });
        }
        else if (_onlyBookmarks || _onlySlow || _onlyUnreviewed)
        {
            Say(_onlyUnreviewed ? Loc.L("Alle Eingaben sind geprüft", "All input has been reviewed") : Loc.L("Kein Schritt passt zum Filter", "No step matches the filter"), null);
            Link(Loc.L("Alle Schritte zeigen", "Show all steps"), () => SetFilter(bookmarks: false, slow: false, unreviewed: false));
        }
        else
        {
            Say(Loc.L("Nur Nebensächliches aufgezeichnet", "Only incidental steps were recorded"), Loc.L("Zum Beispiel Mausbewegungen und Fensterwechsel, aber kein Klick und keine Eingabe.", "For example mouse movements and window changes, but no click and no input."));
            Link(Loc.L("Trotzdem zeigen", "Show them anyway"), () => SetFilter(trace: true));
        }
    }

    /// <summary>Zeigt aktive Filter als kleine Schaltflächen zum Aufheben.</summary>
    void UpdateFilterChips()
    {
        _filterChips.Children.Clear();
        void Chip(bool on, string text, Action off)
        {
            if (!on) return;
            var b = U.Btn(Theme.IClose, text, off, Loc.F("Filter „{0}“ aufheben", "Remove filter “{0}”", text));
            b.Padding = new Thickness(8, 2, 10, 3); b.MinHeight = 26; b.FontSize = Theme.FsCaption;
            if (b.Content is StackPanel { Children: [TextBlock g, ..] }) g.FontSize = 10;
            _filterChips.Children.Add(b);
        }
        Chip(_withTrace, Loc.L("Mit Nebensächlichem", "With incidental steps"), () => SetFilter(trace: false));
        Chip(_onlyBookmarks, Loc.L("Nur Lesezeichen", "Bookmarks only"), () => SetFilter(bookmarks: false));
        Chip(_onlyUnreviewed, Loc.L("Nur ungeprüfte", "Unreviewed only"), () => SetFilter(unreviewed: false));
        Chip(_onlySlow, Loc.L("Nur langsame", "Slow only"), () => SetFilter(slow: false));
        _filterChips.Visibility = _filterChips.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _filterBtn.Foreground = _filterChips.Children.Count > 0 ? Theme.AccentText : Theme.Fg;
        _langTrack.Visibility = TwoLanguages() ? Visibility.Visible : Visibility.Collapsed;
    }
}
