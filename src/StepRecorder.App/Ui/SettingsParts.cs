using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Bausteine der Einstellungen im Aufbau der Windows-Einstellungen: Karten mit Zeilen (links Name und Erklärung, rechts das
/// Bedienelement) und aufklappbare Karten für Seltenes. Jede Änderung gilt sofort.
/// </summary>
static class SettingsUi
{
    /// <summary>
    /// Eine Änderung sofort speichern. Lässt sie sich nicht speichern (Datei schreibgeschützt, Laufwerk weg), gilt sie bis zum
    /// Beenden – das wird einmal deutlich gesagt.
    /// </summary>
    public static void Apply(Action<AppSettings> change)
    {
        var s = AppSettings.Load();
        change(s); s.LoadNotice = null;
        if (!s.Save()) Msg.Show(Loc.L("Einstellungen nicht gespeichert\n\nDie Änderung gilt nur, bis das Programm beendet wird.\n\n", "Settings not saved\n\nThe change only applies until the program is closed.\n\n") + s.LastSaveError, Loc.L("Einstellungen", "Settings"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>Rückfrage, bevor weniger geschützt wird als bisher.</summary>
    public static bool ConfirmWeaker(string what)
        => Msg.Show(Loc.L("Schutz abschwächen?\n\n", "Weaken protection?\n\n") + what, Loc.L("Einstellungen", "Settings"), MessageBoxButton.YesNo, MessageBoxImage.Warning,
            yes: Loc.L("Schutz abschwächen", "Weaken protection"), no: Loc.L("Abbrechen", "Cancel")) == MessageBoxResult.Yes;

    /// <summary>Zeile einer Karte; ist wenig Platz, rutscht das Bedienelement unter den Text.</summary>
    public static FrameworkElement Row(string label, string? hint, FrameworkElement control)
    {
        var caption = U.Text(label);
        var text = U.Col(caption); text.VerticalAlignment = VerticalAlignment.Center; text.Margin = new Thickness(0, 0, 20, 0);
        if (hint != null) text.Children.Add(U.Hint(hint, new Thickness(0, 2, 0, 0)));
        AutomationProperties.SetLabeledBy(control, caption);
        if (string.IsNullOrEmpty(AutomationProperties.GetName(control))) control.Named(label, hint);
        control.VerticalAlignment = VerticalAlignment.Center;
        var g = new Grid { MinHeight = 40, Margin = new Thickness(18, 10, 18, 10) };
        g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(control, 1); g.Children.Add(text); g.Children.Add(control);
        g.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool below = e.NewSize.Width < 520 && control is not ToggleButton;
            Grid.SetColumn(control, below ? 0 : 1); Grid.SetRow(control, below ? 1 : 0); Grid.SetColumnSpan(control, below ? 2 : 1); Grid.SetColumnSpan(text, below ? 2 : 1);
            control.HorizontalAlignment = below ? HorizontalAlignment.Left : HorizontalAlignment.Right; control.Margin = new Thickness(0, below ? 8 : 0, 0, 0);
        };
        return g;
    }

    /// <summary>Karte mit Zeilen und feinen Linien dazwischen.</summary>
    public static Border Group(params FrameworkElement?[] rows)
    {
        var col = new StackPanel();
        foreach (var r in rows)
        {
            if (r == null) continue;
            if (col.Children.Count > 0) col.Children.Add(new Border { Height = 1, Background = Theme.Line, Opacity = 0.6 });
            col.Children.Add(r);
        }
        return U.Card(col, new Thickness(0, 2, 0, 2), new Thickness(0, 0, 0, 12));
    }

    /// <summary>Inhalt über die ganze Breite einer Karte.</summary>
    public static FrameworkElement Wide(FrameworkElement content) { content.Margin = new Thickness(18, 14, 18, 16); return content; }

    /// <summary>Aufklappbare Karte: Seltenes steht hier eingeklappt; der Inhalt entsteht erst beim Öffnen.</summary>
    public static FrameworkElement Fold(string glyph, string label, string hint, Func<FrameworkElement> content, bool open = false)
    {
        var icon = U.Icon(glyph, 16, Theme.Fg2); icon.Margin = new Thickness(0, 0, 14, 0);
        var arrow = U.Icon(Theme.IDown, 12, Theme.Muted);
        var text = U.Col(U.Text(label), U.Hint(hint, new Thickness(0, 2, 0, 0)));
        var line = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left); DockPanel.SetDock(arrow, Dock.Right); line.Children.Add(icon); line.Children.Add(arrow); line.Children.Add(text);
        var head = new Button { Style = Theme.Style("RowButton"), Content = line, Padding = new Thickness(17, 10, 18, 10), MinHeight = 58 }.Named(label, hint);
        var host = new ContentControl { Focusable = false, Visibility = Visibility.Collapsed };
        void Toggle()
        {
            bool show = host.Visibility != Visibility.Visible;
            if (show && host.Content == null) host.Content = U.Col(new Border { Height = 1, Background = Theme.Line, Opacity = 0.6 }, content());
            host.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            arrow.Text = show ? Theme.IUp : Theme.IDown;
            AutomationProperties.SetItemStatus(head, show ? Loc.L("aufgeklappt", "expanded") : Loc.L("zugeklappt", "collapsed"));
        }
        head.Click += (_, _) => Toggle();
        if (open) Toggle();
        return U.Card(U.Col(head, host), new Thickness(0), new Thickness(0, 0, 0, 12));
    }

    /// <summary>Schalter; liefert <paramref name="changed"/> false, springt er zurück.</summary>
    public static Wpf.Ui.Controls.ToggleSwitch Switch(bool on, Func<bool, bool> changed)
    {
        var t = new Wpf.Ui.Controls.ToggleSwitch { IsChecked = on };
        bool busy = false;
        // nicht „Click“: Sprachausgabe und andere Bedienungshilfen schalten um, ohne zu klicken
        void Toggled(bool want)
        {
            if (busy || changed(want)) return;
            busy = true; t.IsChecked = !want; busy = false;
        }
        t.Checked += (_, _) => Toggled(true); t.Unchecked += (_, _) => Toggled(false);
        return t;
    }

    public static Wpf.Ui.Controls.ToggleSwitch Switch(bool on, Action<AppSettings, bool> set) => Switch(on, v => { Apply(s => set(s, v)); return true; });

    /// <summary>Auswahlliste; liefert <paramref name="changed"/> false, springt sie zurück.</summary>
    public static ComboBox Choice<T>(T current, Func<T, bool> changed, params (T value, string text)[] items)
    {
        var c = new ComboBox { MinWidth = 240 };
        foreach (var i in items) c.Items.Add(i.text);
        int index = Math.Max(0, Array.FindIndex(items, i => EqualityComparer<T>.Default.Equals(i.value, current)));
        c.SelectedIndex = index;
        bool busy = false;
        c.SelectionChanged += (_, _) =>
        {
            if (busy || c.SelectedIndex < 0 || c.SelectedIndex == index) return;
            if (changed(items[c.SelectedIndex].value)) { index = c.SelectedIndex; return; }
            busy = true; c.SelectedIndex = index; busy = false;
        };
        return c;
    }

    public static ComboBox Choice<T>(T current, Action<AppSettings, T> set, params (T value, string text)[] items) => Choice(current, v => { Apply(s => set(s, v)); return true; }, items);
}

/// <summary>
/// Liste kurzer Einträge (Programme, Dateien): jeder eine Marke mit ✕, darunter ein Feld zum Hinzufügen und auf Wunsch ein Knopf,
/// der Vorschläge anbietet.
/// </summary>
sealed class EntryList : StackPanel
{
    readonly List<string> _items;
    readonly WrapPanel _chips = new() { Margin = new Thickness(0, 0, 0, 6) };
    readonly string _none;
    readonly Func<string, bool> _mayAdd, _mayRemove;
    readonly Action<List<string>> _changed;

    public IReadOnlyList<string> Items => _items;

    /// <param name="mayAdd">Rückfrage vor dem Hinzufügen (false = nicht übernehmen).</param>
    /// <param name="mayRemove">Rückfrage vor dem Entfernen (false = behalten).</param>
    public EntryList(IEnumerable<string> items, string name, string placeholder, string none, Func<string, string> tidy, Func<string, bool> mayAdd, Func<string, bool> mayRemove, Action<List<string>> changed, Button? pick = null)
    {
        _items = items.ToList(); _none = none; _mayAdd = mayAdd; _mayRemove = mayRemove; _changed = changed;
        var input = U.Input(placeholder).Named(Loc.F("{0}: Eintrag hinzufügen", "{0}: add entry", name));
        void Take() { if (Add(tidy(input.Text.Trim()))) { input.Clear(); input.Focus(); } }
        var add = U.Btn(Theme.IAdd, Loc.L("Hinzufügen", "Add"), Take); add.Margin = new Thickness(8, 0, 0, 0); add.IsEnabled = false;
        input.TextChanged += (_, _) => add.IsEnabled = input.Text.Trim().Length > 0;
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Take(); e.Handled = true; } };
        var row = new DockPanel();
        if (pick != null) { pick.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(pick, Dock.Right); row.Children.Add(pick); }
        DockPanel.SetDock(add, Dock.Right); row.Children.Add(add); row.Children.Add(input);
        Children.Add(_chips); Children.Add(row);
        Show();
    }

    /// <summary>Eintrag aufnehmen; Doppeltes wird übergangen.</summary>
    public bool Add(string entry)
    {
        if (entry.Length == 0) return false;
        if (_items.Contains(entry, StringComparer.OrdinalIgnoreCase)) return true;
        if (!_mayAdd(entry)) return false;
        _items.Add(entry); Show(); _changed(_items.ToList());
        return true;
    }

    void Remove(string entry)
    {
        if (!_mayRemove(entry)) return;
        _items.Remove(entry); Show(); _changed(_items.ToList());
    }

    void Show()
    {
        _chips.Children.Clear();
        if (_items.Count == 0) { _chips.Children.Add(U.Hint(_none, new Thickness(0, 0, 0, 4))); return; }
        foreach (var e in _items)
        {
            string entry = e;
            var x = U.Btn(Theme.IClose, null, () => Remove(entry), Loc.F("„{0}“ entfernen", "Remove “{0}”", entry), "Ghost");
            x.Margin = new Thickness(4, 0, 0, 0); x.Padding = new Thickness(5, 4, 5, 4); x.MinHeight = 0;
            if (x.Content is TextBlock t) t.FontSize = 9;
            ((x.Content as Panel)?.Children[0] as TextBlock)?.SetValue(TextBlock.FontSizeProperty, 9.0);
            var label = U.Text(entry, Theme.FsHint); label.VerticalAlignment = VerticalAlignment.Center; label.TextTrimming = TextTrimming.CharacterEllipsis; label.TextWrapping = TextWrapping.NoWrap; label.MaxWidth = 460;
            _chips.Children.Add(new Border { Background = Theme.Surface2, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(9, 2, 3, 2), Margin = new Thickness(0, 0, 6, 6), Child = U.Row(label, x) });
        }
    }
}

/// <summary>Begriffe ersetzen: je Zeile „Steht da“ → „Soll heißen“. Gespeichert wird beim Verlassen eines Felds.</summary>
sealed class TermList : StackPanel
{
    readonly StackPanel _rows = new();
    readonly Action<List<string>> _changed;
    string _last = "";

    /// <param name="terms">Einträge in der Form „Fundstelle=Ersatz“.</param>
    public TermList(IEnumerable<string> terms, Action<List<string>> changed)
    {
        _changed = changed;
        foreach (var t in terms) { int i = t.IndexOf('='); if (i > 0) AddRow(t[..i].Trim(), t[(i + 1)..].Trim()); }
        _last = string.Join("\n", Terms());
        var add = U.Btn(Theme.IAdd, Loc.L("Begriff hinzufügen", "Add term"), () => AddRow("", "").Focus(), null, "Ghost");
        add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(-8, 2, 0, 0);
        Children.Add(_rows); Children.Add(add);
    }

    List<string> Terms() => _rows.Children.OfType<Grid>().Select(g => g.Children.OfType<TextBox>().Select(b => b.Text.Trim()).ToArray()).Where(p => p[0].Length > 0 && p[1].Length > 0).Select(p => p[0].Replace("=", "") + "=" + p[1]).ToList();

    void Commit()
    {
        var t = Terms(); string now = string.Join("\n", t);
        if (now == _last) return;
        _last = now; _changed(t);
    }

    TextBox AddRow(string from, string to)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var a = U.Input(Loc.L("steht im Programm, z. B. SAP Easy Access", "shown in the program, e.g. SAP Easy Access"), from).Named(Loc.L("Begriff im Programm", "Term in the program"));
        var b = U.Input(Loc.L("soll in der Anleitung heißen, z. B. SAP-Startseite", "called in the guide, e.g. SAP home page"), to).Named(Loc.L("Begriff in der Anleitung", "Term in the guide"));
        var arrow = U.Icon(Theme.IRight, 11, Theme.Muted); arrow.Margin = new Thickness(10, 0, 10, 0);
        var x = U.Btn(Theme.IClose, null, () => { _rows.Children.Remove(g); Commit(); }, Loc.L("Begriff entfernen", "Remove term"), "Ghost"); x.Margin = new Thickness(4, 0, -6, 0);
        int c = 0; foreach (var e in new FrameworkElement[] { a, arrow, b, x }) { Grid.SetColumn(e, c++); g.Children.Add(e); }
        a.LostKeyboardFocus += (_, _) => Commit(); b.LostKeyboardFocus += (_, _) => Commit();
        _rows.Children.Add(g);
        return a;
    }
}
