using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>Qualitätsprüfung im Editor: Befunde (zwischengespeichert bis zur nächsten Änderung), Sprung, Fenster.</summary>
sealed partial class ViewerWindow
{
    List<QualityFinding>? _findings;
    QualityWindow? _qualityWindow;
    int _findingPos = -1;

    /// <summary>Aktuelle Befunde (ohne ignorierte); werden bei jeder Änderung neu berechnet.</summary>
    List<QualityFinding> Findings()
    {
        if (_findings != null) return _findings;
        try { _findings = QualityCheck.Run(_view); }
        catch (Exception ex) { AppLog.Write("Qualitätsprüfung: " + ex.Message); _findings = new(); }
        return _findings;
    }

    /// <summary>Nach jeder Overlay-Änderung: Befunde verwerfen, offenes Fenster und Statuslink aktualisieren.</summary>
    void QualityInvalidate()
    {
        _findings = null;
        _qualityWindow?.Refresh();
        UpdateQualityLink();
    }

    string QualitySummary(List<QualityFinding> f)
    {
        int w = f.Count(x => x.Severity == "warning"), h = f.Count - w;
        if (f.Count == 0) return Loc.L("Keine Auffälligkeiten", "Nothing to improve");
        return string.Join(", ", new[] { w > 0 ? Loc.N(w, "1 Warnung", "{0} Warnungen", "1 warning", "{0} warnings") : null, h > 0 ? Loc.N(h, "1 Vorschlag", "{0} Vorschläge", "1 suggestion", "{0} suggestions") : null }.Where(x => x != null));
    }

    /// <summary>Statuszeile: Gibt es Warnungen, stehen nur sie da – die Vorschläge nennt der Tooltip, sonst sähe jede Aufnahme nach viel Arbeit aus.</summary>
    void UpdateQualityLink()
    {
        if (_qualityLink == null) return;
        var f = Findings();
        bool warn = f.Any(x => x.Severity == "warning");
        _qualityText.Text = QualitySummary(warn ? f.Where(x => x.Severity == "warning").ToList() : f);
        _qualityLink.ToolTip = QualitySummary(f) + "\n" + Loc.F("Qualitätsprüfung öffnen ({0}) · nächster Befund {1}", "Open quality check ({0}) · next finding {1}", Cmd("quality").Gesture, Cmd("nextFinding").Gesture);
        _qualityText.Foreground = _qualityIcon!.Foreground = warn ? Theme.Warn : Theme.Muted;
    }

    Button? _qualityLink;
    TextBlock? _qualityIcon;
    readonly TextBlock _qualityText = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };

    Button BuildQualityLink()
    {
        _qualityIcon = U.Icon(Theme.IChecklist, 12, Theme.Muted); _qualityIcon.VerticalAlignment = VerticalAlignment.Center;
        _qualityLink = new Button
        {
            Style = Theme.Style("Link"), Content = U.Row(_qualityIcon, _qualityText), Margin = new Thickness(0), Padding = new Thickness(4, 0, 0, 0)
        };
        _qualityLink.Click += (_, _) => ShowQuality();
        return _qualityLink;
    }

    void ShowQuality()
    {
        if (_qualityWindow == null || !_qualityWindow.IsLoaded)
        {
            _qualityWindow = new QualityWindow(this) { Owner = this };
            _qualityWindow.Closed += (_, _) => _qualityWindow = null;
            _qualityWindow.Show();
        }
        else _qualityWindow.Activate();
    }

    /// <summary>F4 / Umschalt+F4: zum nächsten bzw. vorherigen Befund mit Schritt.</summary>
    void NextFinding(int dir)
    {
        var f = Findings().Where(x => x.Anchor != null).ToList();
        if (f.Count == 0) { _status.Text = Loc.L("Keine Befunde der Qualitätsprüfung.", "No quality findings."); return; }
        _findingPos = ((_findingPos + dir) % f.Count + f.Count) % f.Count;
        GoToFinding(f[_findingPos]);
    }

    internal void GoToFinding(QualityFinding f)
    {
        if (f.Anchor is long a) JumpTo(a, null);
        _status.Text = f.Line(Loc.Lang);
    }

    /// <summary>Aktion eines Befunds: erst zum Schritt, dann das passende Werkzeug.</summary>
    internal void RunFindingAction(QualityFinding f)
    {
        GoToFinding(f);
        switch (f.Action)
        {
            case "review": ShowReview(); break;
            case "editText" or "translate": FocusInlineTitle(); break;
            case "hide": ToggleHidden(); break;
            case "adjustCrop": SelectTool("crop"); break;
            case "insertNote": InsertNote(); break;
            case "scanImages": ScanImagesForPersonalData(); break;
            case "replaceImage": if (Sel is { } s) ReplaceImageMenu(s); break;
            case "merge": _status.Text = Loc.F("Schritte auswählen und mit {0} zusammenfassen.", "Select steps and merge them with {0}.", Cmd("merge").Gesture); break;
        }
        Activate();
    }

    internal void SetFindingsIgnored(IReadOnlyList<QualityFinding> list, bool ignored) => Change(e => { foreach (var f in list) QualityCheck.SetIgnored(e, f, ignored); }, refill: false);

    internal static string ActionLabel(string action) => action switch
    {
        "review" => Loc.L("Durchsicht …", "Review …"), "editText" => Loc.L("Text bearbeiten", "Edit text"), "translate" => Loc.L("Übersetzen", "Translate"),
        "hide" => Loc.L("Ausblenden", "Hide"), "adjustCrop" => Loc.L("Zuschneiden", "Crop"), "insertNote" => Loc.L("Hinweis einfügen", "Insert note"),
        "scanImages" => Loc.L("Bilder prüfen …", "Check images …"), "replaceImage" => Loc.L("Bild ersetzen …", "Replace image …"), "merge" => Loc.L("Zusammenfassen", "Merge"),
        _ => Loc.L("Zum Schritt", "Go to step")
    };

    internal SessionView View => _view;

    /// <summary>Für Entwickler-Schnappschüsse.</summary>
    internal void DevShowQuality() => ShowQuality();
}

/// <summary>Nicht modales Fenster der Qualitätsprüfung: Befunde mit Sprung, Aktion und „Ignorieren“.</summary>
sealed class QualityWindow : DialogWindow
{
    readonly ViewerWindow _owner;
    readonly StackPanel _list = new() { Margin = new Thickness(0, 0, 12, 0) };   // Platz für die Bildlaufleiste
    readonly TextBlock _summary = U.Text("", Theme.FsHint, fg: Theme.Muted);
    readonly CheckBox _showIgnored = new() { Content = Loc.L("Ignorierte zeigen", "Show ignored"), VerticalAlignment = VerticalAlignment.Center };

    public QualityWindow(ViewerWindow owner)
    {
        _owner = owner;
        Title = Loc.L("Qualitätsprüfung", "Quality check");
        Width = 560; Height = Math.Min(680, Theme.ActiveWorkArea().Height - 80); ShowInTaskbar = false; ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Theme.Prepare(this, Theme.Surface);
        Loaded += (_, _) =>
        {
            // rechts neben den Editor, sonst rechts im Editor
            var area = Theme.ActiveWorkArea();
            Left = Math.Min(owner.Left + owner.ActualWidth - Width - 24, area.Right - Width); Top = owner.Top + 90;
        };
        var again = U.Btn(Theme.IRedo, Loc.L("Erneut prüfen", "Check again"), Refresh, null, "Ghost");
        _showIgnored.Checked += (_, _) => Refresh(); _showIgnored.Unchecked += (_, _) => Refresh();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var right = U.Row(_showIgnored, again); DockPanel.SetDock(right, Dock.Right); head.Children.Add(right);
        head.Children.Add(_summary); _summary.VerticalAlignment = VerticalAlignment.Center;
        var body = new DockPanel();
        DockPanel.SetDock(head, Dock.Top); body.Children.Add(head);
        body.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var root = new DockPanel { Margin = new Thickness(24, 0, 16, 16) };
        var h = U.Heading(Loc.L("Qualitätsprüfung", "Quality check"), Theme.FsTitle, new Thickness(0, 0, 0, 6));
        DockPanel.SetDock(h, Dock.Top); root.Children.Add(h);
        root.Children.Add(body);
        Content = root;
        Refresh();
    }

    public void Refresh()
    {
        _list.Children.Clear();
        List<QualityFinding> all;
        try { all = QualityCheck.Run(_owner.View, new QualityOptions { IncludeIgnored = _showIgnored.IsChecked == true }); }
        catch (Exception ex) { _summary.Text = ex.Message; return; }
        int w = all.Count(x => x.Severity == "warning" && !x.Ignored), hcount = all.Count(x => x.Severity != "warning" && !x.Ignored);
        _summary.Text = all.Count == 0 ? Loc.L("Keine Befunde – die Anleitung ist bereit.", "No findings – the guide is ready.")
            : Loc.N(w, "1 Warnung", "{0} Warnungen", "1 warning", "{0} warnings") + " · " + Loc.N(hcount, "1 Vorschlag", "{0} Vorschläge", "1 suggestion", "{0} suggestions");
        // Gleiche Befunde stehen einmal da, mit den Nummern der betroffenen Schritte – dreizehnmal derselbe Satz hilft niemandem
        foreach (var g in all.GroupBy(x => (x.Rule, x.Severity, Text: x.Text(Loc.Lang), x.Ignored)).OrderBy(g => g.Key.Severity == "warning" ? 0 : 1).ThenBy(g => g.Min(x => x.Place)))
            _list.Children.Add(Card(g.OrderBy(x => x.Place).ToList()));
    }

    /// <summary>Aufgeklappte Gruppen (bleiben offen, wenn sich nach einer Änderung die Liste neu aufbaut).</summary>
    readonly HashSet<string> _open = new();

    Border Card(List<QualityFinding> list)
    {
        var f = list[0];
        bool warn = f.Severity == "warning", many = list.Count > 1;
        var icon = U.Icon(warn ? Theme.IWarn : Theme.IInfo, 14, warn ? Theme.Warn : Theme.Muted); icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 3, 12, 0);
        var text = U.Text(f.Text(Loc.Lang), Theme.FsBody, fg: f.Ignored ? Theme.Muted : Theme.Fg); text.TextWrapping = TextWrapping.Wrap;
        // Regelkürzel (Q07 …) nur im Tooltip – für Menschen zählt Schritt und Art
        string kind = (warn ? Loc.L("Warnung", "Warning") : Loc.L("Vorschlag", "Suggestion")) + (f.Ignored ? Loc.L(" · ignoriert", " · ignored") : "");
        string at = many ? Loc.F("{0} Schritte · ", "{0} steps · ", list.Count) : Where(f) is { Length: > 0 } at1 ? at1 + " · " : "";
        var where = U.Text(at + kind, Theme.FsCaption, fg: Theme.Muted, margin: new Thickness(0, 0, 0, 2));
        where.ToolTip = Loc.F("Regel {0}", "Rule {0}", f.Rule);
        var col = U.Col(where, text);
        if (!many) col.Children.Add(Actions(f));
        else
        {
            string key = f.Rule + (f.Ignored ? "i" : "") + f.De;
            var steps = new WrapPanel { Margin = new Thickness(-12, 4, 0, 0) };
            foreach (var x in list)
            {
                var one = x;
                var b = U.Btn(null, x.Printed is { Length: > 0 } p ? p : x.After is { Length: > 0 } a ? Loc.F("nach {0}", "after {0}", a) : "–", () => _owner.GoToFinding(one), TitleOf(x), "Link");
                b.MinWidth = 30; b.Named((Where(x) is { Length: > 0 } at2 ? at2 + ": " : "") + TitleOf(x));
                steps.Children.Add(b);
            }
            col.Children.Add(steps);
            var each = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Visibility = _open.Contains(key) ? Visibility.Visible : Visibility.Collapsed };
            foreach (var x in list)
            {
                var name = U.Text((x.Printed is { Length: > 0 } m ? m + "  " : "") + TitleOf(x), Theme.FsHint, fg: Theme.Fg2); name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap; name.VerticalAlignment = VerticalAlignment.Center;
                var line = new DockPanel(); var acts = Actions(x); acts.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(acts, Dock.Right); line.Children.Add(acts); line.Children.Add(name);
                each.Children.Add(line);
            }
            string Label() => _open.Contains(key) ? Loc.L("Weniger zeigen", "Show less") : Loc.L("Einzeln zeigen", "Show each");
            Button toggle = null!;
            toggle = U.Btn(null, Label(), () => { if (!_open.Remove(key)) _open.Add(key); each.Visibility = _open.Contains(key) ? Visibility.Visible : Visibility.Collapsed; toggle.Content = Label(); }, null, "Link");
            var all = U.Btn(null, f.Ignored ? Loc.L("Alle wieder berücksichtigen", "Consider all again") : Loc.L("Alle ignorieren", "Ignore all"), () => _owner.SetFindingsIgnored(list, !f.Ignored), IgnoreTip(f), "Link");
            var foot = new WrapPanel { Margin = new Thickness(-12, 2, 0, 0), Children = { toggle, all } };
            col.Children.Add(each); col.Children.Add(foot);
        }
        var row = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon); row.Children.Add(col);
        var card = new Border { Padding = new Thickness(14, 10, 12, 8), CornerRadius = new CornerRadius(Theme.RCard), Background = Theme.Surface, BorderBrush = Theme.CardLine, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 6), Child = row };
        if (!many && f.Anchor != null)
        {
            card.Cursor = Cursors.Hand; card.ToolTip = TitleOf(f);
            card.MouseLeftButtonUp += (_, _) => _owner.GoToFinding(f);
        }
        return card;
    }

    WrapPanel Actions(QualityFinding f)
    {
        var actions = new WrapPanel { Margin = new Thickness(-12, 4, 0, 0) };
        actions.Children.Add(U.Btn(null, ViewerWindow.ActionLabel(f.Action), () => _owner.RunFindingAction(f), null, "Link"));
        actions.Children.Add(U.Btn(null, f.Ignored ? Loc.L("Wieder berücksichtigen", "Consider again") : Loc.L("Ignorieren", "Ignore"), () => _owner.SetFindingsIgnored(new[] { f }, !f.Ignored), IgnoreTip(f), "Link"));
        return actions;
    }

    static string? IgnoreTip(QualityFinding f) => f.Rule == "Q12" ? Loc.L("Ignorieren hebt die Durchsichtspflicht nicht auf.", "Ignoring does not lift the review requirement.") : null;

    string TitleOf(QualityFinding f) => _owner.View.AllWithInactive.Concat(_owner.View.Manual).FirstOrDefault(s => s.Anchor == f.Anchor) is { } s ? s.AuthorTitle ?? s.Title : "";

    /// <summary>„Schritt 3“, „Nach Schritt 3“ oder leer (Befund zum ganzen Dokument).</summary>
    static string Where(QualityFinding f) => f.Where(Loc.Lang) is { Length: > 0 } w ? char.ToUpper(w[0]) + w[1..] : "";
}
