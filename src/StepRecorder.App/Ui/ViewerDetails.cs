using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Detailspalte des gewählten Schritts. Oben steht, was fast immer gebraucht wird: Überschrift, Text und Hinweise, direkt beschreibbar.
/// Kapitel, Bildoptionen und technische Angaben sind eingeklappt und nennen in einer Zeile, was gerade gilt.
/// </summary>
sealed partial class ViewerWindow
{
    static readonly string[] ImportanceOrder = { "primary", "secondary", "trace" };
    const double InfoLabelWidth = 108;

    /// <summary>Wohin Angabenzeilen gerade geschrieben werden: Detailspalte oder ein aufgeklappter Abschnitt.</summary>
    Panel _infoHost = null!;
    /// <summary>Schritt, den die Detailspalte zeigt (bei einem neuen beginnt sie wieder oben).</summary>
    string? _detailsOf;

    // Direktbearbeitung von Überschrift und Text
    long? _editAnchor;
    TextBox? _editTitle;
    RichEdit? _editBody;
    Button? _resetText;
    string _editOrigTitle = "";

    /// <summary>Aktueller Stand eines Schritts – nach dem Speichern sind die Listeneinträge veraltet.</summary>
    ViewStep Fresh(ViewStep s) => _view.All.FirstOrDefault(x => x.Id == s.Id) ?? _view.Manual.FirstOrDefault(x => x.Id == s.Id) ?? s;

    void ShowDetails(ViewStep s)
    {
        s = Fresh(s);
        ResetDetails(s.Id);
        if (_list.SelectedItems.Count > 1) { ShowBulk(); return; }

        _details.Children.Add(DetailHead(s));
        if (SessionView.IsBreak(s))
        {
            BreakDetails(s);
            Fold("tech", Loc.L("Technische Angaben", "Technical details"), TechSummary(s), p => { _infoHost = p; try { TechDetails(s); } finally { _infoHost = _details; } });
            return;
        }
        DetailNotices(s);
        TextFields(s);
        NotesSection(s);
        _details.Children.Add(AddRow(s));

        Fold("place", Loc.L("Kapitel und Wichtigkeit", "Chapter and importance"), PlaceSummary(s), p => PlaceBlock(s, p));
        if (s.Kind != "gap") Fold("image", Loc.L("Bild in der Anleitung", "Image in the guide"), ImageSummary(s), p => ImageBlock(s, p));
        if (!s.Manual) Fold("tech", Loc.L("Technische Angaben", "Technical details"), TechSummary(s), p => { _infoHost = p; try { TechDetails(s); } finally { _infoHost = _details; } });
    }

    /// <summary>Detailspalte leeren; <paramref name="of"/> = was sie danach zeigt.</summary>
    void ResetDetails(string of)
    {
        if (_detailsOf != of) { _detailsOf = of; (_details.Parent as ScrollViewer)?.ScrollToHome(); }
        _details.Children.Clear();
        _infoHost = _details;
        _editTitle = null; _editBody = null; _editAnchor = null; _resetText = null;
    }

    /// <summary>Kopf: „Schritt 3 · Klick“, rechts Lesezeichen, Aus-/Einblenden und das Menü des Schritts.</summary>
    FrameworkElement DetailHead(ViewStep s)
    {
        bool ro = _view.Session.ReadOnly;
        var icon = U.Icon(KindIcon(s), 14, Theme.Muted); icon.Margin = new Thickness(0, 0, 8, 0); icon.VerticalAlignment = VerticalAlignment.Center;
        bool pause = SessionView.IsBreak(s);
        var name = U.Text(pause ? BreakText(s) : _view.StepName(s) + "  ·  " + KindLabel(s.Kind), Theme.FsHint, fg: Theme.Muted);
        name.VerticalAlignment = VerticalAlignment.Center; name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap;
        var left = U.Row(icon, name); left.Background = Brushes.Transparent;
        if (!s.Manual) left.ToolTip = Fmt.Time(s.TFrom, Loc.Lang) + "  ·  " + Evidence(s).tip;
        else left.ToolTip = Loc.L("Von Ihnen eingefügt, nicht aus der Aufnahme", "Inserted by you, not from the recording");

        Button B(string glyph, Action<Button> click, string tip, string label)
        {
            Button? b = null;
            b = U.Ghost(glyph, null, () => click(b!), tip);
            b.Named(label, tip); b.Margin = new Thickness(0); b.Padding = new Thickness(8, 5, 8, 5); b.MinHeight = 30;
            return b;
        }
        var acts = new StackPanel { Orientation = Orientation.Horizontal };
        if (!pause) acts.Children.Add(BookmarkButton(s));
        string hide = s.Hidden ? Loc.L("Einblenden", "Show") : Loc.L("Ausblenden", "Hide");
        if (!pause) acts.Children.Add(B(s.Hidden ? Theme.IEye : Theme.IHide, _ => Run("hide"), Loc.F(s.Hidden ? "{0} – der Schritt erscheint wieder in der Anleitung ({1})" : "{0} – der Schritt fehlt dann in der Anleitung ({1})", s.Hidden ? "{0} – the step appears in the guide again ({1})" : "{0} – the step is then left out of the guide ({1})", hide, Cmd("hide").Gesture), hide).Set(b => b.IsEnabled = !ro));
        acts.Children.Add(B(Theme.IMore, b => StepMenu(b), Loc.L("Mehr zu diesem Schritt", "More for this step"), Loc.L("Mehr zu diesem Schritt", "More for this step")));
        var head = U.LeftRight(left, acts);
        head.Margin = new Thickness(0, -4, -8, 8);
        return head;
    }

    /// <summary>Hinweiszeile mit höchstens einem Knopf – nur, wenn es zu diesem Schritt etwas zu wissen gibt.</summary>
    void Notice(string glyph, bool warn, string text, string? action = null, Action? run = null)
    {
        var icon = U.Icon(glyph, 14, warn ? Theme.Warn : Theme.Muted); icon.Margin = new Thickness(0, 2, 10, 0); icon.VerticalAlignment = VerticalAlignment.Top;
        var row = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
        var col = U.Col(U.Text(text, Theme.FsHint, fg: warn ? Theme.Fg : Theme.Fg2));
        if (action != null && run != null)
        {
            var b = U.Btn(null, action, run, null, "Link");
            b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(-8, 2, 0, -2); b.IsEnabled = !_view.Session.ReadOnly;
            col.Children.Add(b);
        }
        row.Children.Add(col);
        _details.Children.Add(new Border { Background = warn ? Theme.WarnSoft : Theme.Surface2, CornerRadius = new CornerRadius(Theme.RSmall), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 10), Child = row });
    }

    /// <summary>
    /// Unterbrechung der Aufnahme: was war und was sich tun lässt. Überschrift und Text braucht sie nicht, denn in der Anleitung steht sie
    /// erst, wenn jemand einen Hinweis dazu schreibt.
    /// </summary>
    void BreakDetails(ViewStep s)
    {
        string cause = Steps.TextTemplates.CauseText(s.Json.Obj("input")?.Str("cause") ?? "", Loc.Lang);
        _details.Children.Add(U.Para(cause + " " + Loc.L("In der Anleitung steht davon nichts.", "The guide does not mention it."), margin: new Thickness(0, 0, 0, 8)));
        if (_view.Session.ReadOnly) return;
        _details.Children.Add(U.Hint(Loc.L("Fehlt hier etwas? Dann einen eigenen Schritt einfügen. Mit einem Hinweis erscheint die Unterbrechung selbst in der Anleitung.", "Is something missing here? Then insert your own step. With a note, the interruption itself appears in the guide."), new Thickness(0, 0, 0, 4)));
        _details.Children.Add(AddRow(s));
    }

    void DetailNotices(ViewStep s)
    {
        if (s.Unreviewed)
            Notice(Theme.IShield, true, Loc.F("Könnte vertraulich sein: {0}. Bitte ansehen, bevor Sie die Anleitung weitergeben.", "May be confidential: {0}. Please look at it before you share the guide.", Patterns.KindName(s.FlagReason ?? "", Loc.Lang)), Loc.L("Jetzt ansehen", "Review now"), () => Run("review"));
        if (s.Hidden)
            Notice(Theme.IHide, false, s.CleanupReason is { } why ? Loc.F("Beim Aufräumen ausgeblendet: {0}", "Hidden while cleaning up: {0}", why) : Loc.L("Ausgeblendet – fehlt in der Anleitung.", "Hidden – not part of the guide."), Loc.L("Einblenden", "Show"), () => Run("hide"));

        // Zusammengefasste Schritte: der führende Schritt zeigt und bearbeitet den Text der Gruppe
        var merge = s.Manual ? null : _view.MergeOf(s.Anchor);
        if (merge is { lead: true } ml)
            Notice(Theme.ICompare, false, Loc.F("In der Anleitung sind diese {0} Schritte ein einziger mit diesem Text: Bild vorher vom ersten, nachher vom letzten.", "In the guide, these {0} steps are a single one with this text: before image from the first, after image from the last.", ml.count), Cmd("unmerge").Label, () => Run("unmerge"));
        else if (merge is { lead: false } mm && _view.ByNumber(mm.leadNumber) is { } lead)
            Notice(Theme.ICompare, false, Loc.L("Mit einem anderen Schritt zusammengefasst – dort steht auch der Text.", "Merged with another step – the text is there as well."),
                _view.GuideNumber(lead) is { Length: > 0 } ln ? Loc.F("Zu Schritt {0}", "Go to step {0}", ln) : Loc.L("Zum zusammengefassten Schritt", "Go to the merged step"), () => JumpTo(lead.Anchor, null));
        else if (!s.Manual && !s.Hidden && s.State == "active" && s.Importance != "primary")
            Notice(Theme.IInfo, false, s.Importance == "trace" ? Loc.L("Reine Spur – fehlt in der Anleitung.", "Trace only – not part of the guide.") : Loc.L("Nebensächlich – fehlt in der Anleitung.", "Incidental – not part of the guide."),
                Loc.L("In die Anleitung aufnehmen", "Include in the guide"), () => Change(e => StepEdit(e, s.Anchor)["importance"] = "primary"));

        // Während der Aufnahme geschriebener Kommentar: als intern markieren (erscheint dann in keiner Ausgabe)
        if (s.Kind == "comment" && !s.Manual)
        {
            long src = s.Json.Obj("input")?.Long("refSeq") ?? 0;
            if (s.CommentHidden && _view.OriginalCommentText(s) is { Length: > 0 } orig) Notice(Theme.ILock, false, Loc.F("Nur hier sichtbar: {0}", "Visible only here: {0}", orig));
            var box = new CheckBox { Content = Loc.L("Interner Kommentar – erscheint in keiner Ausgabe", "Internal comment – appears in no output"), IsChecked = s.CommentHidden, IsEnabled = !_view.Session.ReadOnly && src > 0, Margin = new Thickness(0, 0, 0, 12), ToolTip = Loc.F("Der Text dieses Kommentars wird in Anleitung, KI-Paket, MCP und Kommandozeilen-Export durch „{0}“ ersetzt; der Schritt wird ausgeblendet.", "The text of this comment is replaced by “{0}” in the guide, AI package, MCP and command-line export; the step is hidden.", _view.RedactedText) };
            box.Checked += (_, _) => SetRecordedCommentHidden(src, true);
            box.Unchecked += (_, _) => SetRecordedCommentHidden(src, false);
            _details.Children.Add(box);
        }
    }

    /// <summary>Überschrift und Anleitungstext zum direkten Überschreiben; gespeichert wird beim Verlassen.</summary>
    void TextFields(ViewStep s)
    {
        bool ro = _view.Session.ReadOnly;
        var merge = s.Manual ? null : _view.MergeOf(s.Anchor);
        var composite = merge is { lead: true } ? _view.GuideStepFor(s) : null;
        _editAnchor = s.Anchor;
        _editOrigTitle = composite != null ? composite.AuthorTitle ?? composite.Title : s.AuthorTitle ?? s.Title;
        // formatierter Autorentext wird als Auszeichnung geladen, sonst als reiner Text (13, Paket 21)
        var src = composite ?? s;
        string body = src.BodyRich != null ? src.BodyRich.Doc.ToMarkup() : src.AuthorBody ?? src.Guide;
        var title = _editTitle = new TextBox { Text = _editOrigTitle, FontSize = Theme.FsSub, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, IsReadOnly = ro, MaxLength = 300, Margin = new Thickness(0, 0, 0, 8) };
        title.Named(Loc.L("Überschrift", "Heading"), Loc.L("Überschrift des Schritts – einfach überschreiben", "Heading of the step – just overwrite it"));
        var text = _editBody = new RichEdit(Loc.L("Text zu diesem Schritt", "Text for this step"), 96, 8000, _view.Language, barAlways: false) { IsReadOnly = ro, AutoCommit = false };
        text.Load(body, src.BodyRich != null);
        Spell(title);
        title.KeyDown += (_, e) => { if (e.Key == Key.Enter) { text.FocusEnd(); e.Handled = true; } };
        title.LostKeyboardFocus += (_, e) => { if (!FocusStays(e.NewFocus, title, text)) InlineCommit(); };
        text.LostKeyboardFocus += (_, e) => { if (!FocusStays(e.NewFocus, title, text)) InlineCommit(); };
        title.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { title.Text = _editOrigTitle; text.Revert(); _list.Focus(); e.Handled = true; }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { _list.Focus(); e.Handled = true; }
        };
        text.Left += () => { title.Text = _editOrigTitle; _list.Focus(); };
        _details.Children.Add(title); _details.Children.Add(text);

        bool edited = composite?.MergeId is { } mid ? MergeTextEdited(mid) : s.AuthorTitle != null || s.AuthorBody != null;
        _resetText = U.Btn(Theme.IUndo, Loc.L("Automatischer Text", "Automatic text"), () => ResetText(s), Loc.L("Eigenen Text verwerfen und den automatisch erzeugten wiederherstellen", "Discard your text and restore the automatically generated one"), "Ghost");
        _resetText.Visibility = edited && !ro && !s.Manual ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Bleibt der Fokus bei diesen Feldern – auch in einem Menü, das eines davon geöffnet hat (Querverweis, Rechtschreibung)? Dann ist
    /// die Eingabe noch nicht zu Ende.
    /// </summary>
    static bool FocusStays(object? focus, params DependencyObject[] fields)
    {
        for (var d = focus as DependencyObject; d != null;)
        {
            if (fields.Contains(d)) return true;
            d = d is ContextMenu { PlacementTarget: { } owner } ? owner
                : (d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : null) ?? LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    /// <summary>Unter dem Text: Hinweis hinzufügen und – nur bei eigenem Text – zurück zum automatischen.</summary>
    FrameworkElement AddRow(ViewStep s)
    {
        var row = new WrapPanel { Margin = new Thickness(-3, 4, 0, 14) };
        if (_view.Session.ReadOnly) return row;
        long anchor = s.Anchor;
        if (SessionView.IsBreak(s))
        {
            Button? step = null;
            step = U.Btn(Theme.IAdd, Loc.L("Schritt", "Step"), () => OpenMenu(step!, InsertItems()), Loc.L("Eigenen Schritt an dieser Stelle einfügen: Text, Bild oder Bildschirmfoto", "Insert your own step here: text, image or screenshot"), "Ghost");
            step.Named(Loc.L("Schritt einfügen", "Insert step"));
            row.Children.Add(step);
        }
        Button? note = null;
        note = U.Btn(Theme.IAdd, Loc.L("Hinweis", "Note"), () => OpenMenu(note!, NoteKindsUi.Where(k => k.kind != "agent").Select(k => (object)U.Mi(k.name + (k.kind == "internal" ? Loc.L(" (erscheint in keiner Ausgabe)", " (appears in no output)") : ""), null, () => AddNoteBox(anchor, k.kind), k.glyph))),
            Loc.L("Farbiger Kasten unter dem Text: Tipp, Achtung, Ergebnis oder eine interne Notiz (K)", "Coloured box below the text: tip, caution, result or an internal note (K)"), "Ghost");
        note.Named(Loc.L("Hinweis hinzufügen", "Add note"));
        row.Children.Add(note);
        if (_resetText != null) row.Children.Add(_resetText);
        return row;
    }

    // =====================================================================================
    // Eingeklappte Abschnitte
    // =====================================================================================

    static string PlaceSummary(ViewStep s)
    {
        var parts = new List<string>();
        if (s.ChapterTitle != null) parts.Add(Loc.F("Kapitel „{0}“ beginnt hier", "Chapter “{0}” starts here", s.ChapterTitle));
        if (!s.Manual) parts.Add(ImportanceLabel(s.Importance));
        if (s.PageBreak) parts.Add(Loc.L("neue Seite", "new page"));
        return parts.Count > 0 ? string.Join("  ·  ", parts) : Loc.L("Kein Kapitelbeginn", "No chapter start");
    }

    string ImageSummary(ViewStep s)
    {
        if (s.PreFrame == null && s.PostFrame == null) return Loc.L("kein Bild", "no image");
        if (s.ShowImage == false) return Loc.L("wird weggelassen", "left out");
        var parts = new List<string> { s.ImageSize is { } size ? Loc.F("Größe {0}", "Size {0}", DocSettings.Sizes.FirstOrDefault(x => x.id == size).name) : Loc.L("Größe wie im Dokument", "Size as in document") };
        if (_view.CropFor(s) != null) parts.Add(Loc.L("zugeschnitten", "cropped"));
        if (s.ImageReplaced) parts.Add(Loc.L("ersetzt", "replaced"));
        if (s.Caption != null) parts.Add(Loc.L("eigene Unterschrift", "custom caption"));
        return string.Join("  ·  ", parts);
    }

    static string TechSummary(ViewStep s)
    {
        var parts = new[] { s.Json.Obj("ctx")?.Str("process"), s.Json.Obj("target") is not null ? Steps.TextTemplates.TargetLabel(s.Json, Loc.Lang, false) : null }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        return parts.Count > 0 ? string.Join("  ·  ", parts) : Loc.L("Fenster, Ziel, Belege, Protokoll", "Window, target, evidence, log");
    }

    /// <summary>Wichtigkeit, Kapitelbeginn und Seitenwechsel.</summary>
    void PlaceBlock(ViewStep s, StackPanel p)
    {
        bool ro = _view.Session.ReadOnly;
        long anchor = s.Anchor;
        ChapterBlock(s, p);
        if (!s.Manual)
        {
            var pick = new ComboBox { IsEnabled = !ro };
            foreach (var name in new[] { Loc.L("Hauptschritt", "Main step"), Loc.L("Nebenschritt", "Secondary step"), Loc.L("Spur", "Trace") }) pick.Items.Add(name);
            pick.SelectedIndex = Math.Max(0, Array.IndexOf(ImportanceOrder, s.Importance));
            pick.SelectionChanged += (_, _) => { string to = ImportanceOrder[pick.SelectedIndex]; if (to != s.Importance) Change(e => StepEdit(e, anchor)["importance"] = to); };
            p.Children.Add(U.Field(Loc.L("Wichtigkeit", "Importance"), pick, ImportanceHint(s.Importance)));
        }
        var brk = new CheckBox { Content = Loc.L("Neue Seite vor diesem Schritt (PDF, Word, Druck)", "New page before this step (PDF, Word, print)"), IsChecked = s.PageBreak, IsEnabled = !ro, Margin = new Thickness(0, 0, 0, 4) };
        brk.Checked += (_, _) => Change(e => StepEdit(e, anchor)["pageBreak"] = true, refill: false);
        brk.Unchecked += (_, _) => Change(e => StepEdit(e, anchor).Remove("pageBreak"), refill: false);
        p.Children.Add(brk);
    }

    /// <summary>Wie sicher ist belegt, was dieser Schritt bewirkt hat?</summary>
    static (string text, string tip, Brush bg, Brush fg, string? glyph) Evidence(ViewStep s) => s.EvidenceLevel switch
    {
        "confirmed" => (Loc.L("belegt", "confirmed"), Loc.L("Die Wirkung der Aktion wurde beobachtet.", "The effect of the action was observed."), Theme.SuccessSoft, Theme.Success, Theme.ICheck),
        "inputOnly" => (Loc.L("nur Eingabe", "input only"), Loc.L("Nur die Eingabe ist bekannt, eine Wirkung wurde nicht beobachtet.", "Only the input is known; no effect was observed."), Theme.WarnSoft, Theme.Warn, null),
        _ => (Loc.L("unbekannt", "unknown"), Loc.L("Für diesen Schritt liegen keine Belege vor.", "There is no evidence for this step."), Theme.Surface2, Theme.Muted, null)
    };

    static string ImportanceHint(string imp) => imp switch
    {
        "primary" => Loc.L("Erscheint in der Anleitung und im Export.", "Appears in the guide and in the export."),
        "secondary" => Loc.L("Begleitender Schritt – im Export nur, wenn „Haupt- und Nebenschritte“ gewählt ist.", "Supporting step – in the export only if “Main and secondary steps” is selected."),
        _ => Loc.L("Reine Spur (z. B. Mausbewegung) – nur sichtbar, wenn die Liste Nebensächliches zeigt.", "Trace only (e.g. mouse movement) – visible only when the list shows incidental steps.")
    };

    void InfoRow(string label, UIElement value)
    {
        var g = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(InfoLabelWidth) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var l = U.Text(label, Theme.FsHint, fg: Theme.Muted, margin: new Thickness(0, 1, 10, 0)); l.TextTrimming = TextTrimming.CharacterEllipsis; l.TextWrapping = TextWrapping.NoWrap; l.ToolTip = label;
        g.Children.Add(l);
        Grid.SetColumn(value, 1); g.Children.Add(value);
        _infoHost.Children.Add(g);
    }

    void TechDetails(ViewStep s)
    {
        var j = s.Json;
        var id = ReadOnlyText(Loc.F("Nr. {0} der Aufnahme · {1}", "No. {0} of the recording · {1}", s.Number, s.Id));
        id.ToolTip = Loc.L("So heißt der Schritt in KI-Paket, MCP und Kommandozeile", "How the step is called in the AI package, MCP and command line");
        InfoRow(Loc.L("Kennung", "Identifier"), id);
        InfoRow(Loc.L("Zeitpunkt", "Time"), ReadOnlyText(Fmt.Time(s.TFrom, Loc.Lang) + (Timing.Of(j) is { } timing && !s.Redacted ? "\n" + Timing.Text(timing, Loc.Lang) : "")));
        if (j.Obj("ctx") is { } ctx) InfoRow(Loc.L("Fenster", "Window"), ReadOnlyText(Loc.F("„{0}“\n{1}", "“{0}”\n{1}", ctx.Str("title"), ctx.Str("process"))));
        if (j.Obj("target") is { } t)
        {
            var v = U.Col(ReadOnlyText(Steps.TextTemplates.TargetLabel(j, Loc.Lang, false)));
            if (t.Str("status") is { } st) { var chip = U.Chip(st switch { "agreed" => Loc.L("übereinstimmend", "agreed"), "corroborated" => Loc.L("bestätigt", "corroborated"), "single" => Loc.L("eine Quelle", "single source"), "conflict" => Loc.L("widersprüchlich", "conflicting"), "position" => Loc.L("nur Position", "position only"), _ => st }, Theme.Surface2, Theme.Muted); chip.HorizontalAlignment = HorizontalAlignment.Left; chip.Margin = new Thickness(0, 4, 0, 0); v.Children.Add(chip); }
            InfoRow(Loc.L("Ziel", "Target"), v);
        }
        if (s.Kind == "type" && j.Obj("input") is { } inp)
        {
            var v = U.Col(ReadOnlyText(s.Unreviewed ? Loc.L("(ungeprüft)", "(unreviewed)") : Steps.TextTemplates.TokensNotation(inp), font: Theme.Mono, size: Theme.FsHint));
            if (inp.Str("valueAfter") is { } va && !s.Unreviewed) v.Children.Add(ReadOnlyText(Loc.F("Feldinhalt danach: {0}", "Field content afterwards: {0}", va), Theme.Muted, Theme.FsHint));
            InfoRow(Loc.L("Eingabe", "Input"), v);
        }
        if (s.Kind is "click" or "doubleClick" or "tripleClick" or "rightClick" or "drag" && j.Obj("input") is { } mi) InfoRow(Loc.L("Maus", "Mouse"), ReadOnlyText(MouseSummary(s.Kind, mi)));
        if (j.Obj("effect") is { } eff && eff.Bool("observed")) InfoRow(Loc.L("Wirkung", "Effect"), ReadOnlyText(EffectSummary(eff)));
        var ev = Evidence(s);
        var evChip = U.Chip(ev.text, ev.bg, ev.fg, ev.glyph); evChip.HorizontalAlignment = HorizontalAlignment.Left; evChip.ToolTip = ev.tip;
        var reasons = string.Join(", ", j.Obj("evidence")?.StrList("reasons") ?? new());
        InfoRow(Loc.L("Beleg", "Evidence"), reasons.Length > 0 ? U.Col(evChip, ReadOnlyText(reasons, Theme.Muted, Theme.FsHint)) : evChip);

        if (j.Obj("target")?.Obj("win32") is { } w32) Win32Section(s, w32, InfoRow);
        AppContextSection(j);

        _infoHost.Children.Add(U.SectionLabel(Loc.L("Protokoll für KI", "Log for AI")));
        _infoHost.Children.Add(U.Inset(ReadOnlyText(s.Protocol, Theme.Fg2, Theme.FsCaption, Theme.Mono), new Thickness(14, 12, 14, 12)));
        _infoHost.Children.Add(Anim.Calm(new Expander
        {
            Header = Loc.L("Rohdaten (JSON)", "Raw data (JSON)"), Margin = new Thickness(0, 20, 0, 0),
            Content = U.Inset(new ScrollViewer { MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = ReadOnlyText(Json.Pretty(j), Theme.Fg2, Theme.FsCaption, Theme.Mono) }, new Thickness(14, 12, 14, 12))
        }));
    }

    /// <summary>Programmkontext für Automatisierung: Menübefehl, Liste, Explorer, Browser, Office, Statusleiste, Schreibmarke, MSAA.</summary>
    void AppContextSection(JsonObject j)
    {
        var rows = new List<(string label, string value)>();
        string Q(string? t) => Loc.F("„{0}“", "“{0}”", t);
        if (j.Obj("menuPath") is { } mp && (mp.LongN("commandId") != null || mp.Str("source") != null))
            rows.Add((Loc.L("Menübefehl", "Menu command"), string.Join(" › ", (mp.Arr("items") ?? new JsonArray()).Select(x => x?.ToString())) + (mp.LongN("commandId") is long id ? Loc.F("\nBefehls-ID {0} (WM_COMMAND)", "\nCommand ID {0} (WM_COMMAND)", id) : "") + (mp.Bool("disabled") ? Loc.L("\ndeaktiviert", "\ndisabled") : "")));
        if (j.Obj("choose")?.Obj("win32") is { } cw)
            rows.Add((Loc.L("Liste", "List"), $"{cw.Str("kind")} {cw.Str("classNN")}" + (cw.Str("text") is { } ct ? Loc.F("\nEintrag {0}", "\nItem {0}", Q(ct)) : "") + (cw.LongN("index") is long ix ? Loc.F(" · Nr. {0}", " · No. {0}", ix) + (cw.LongN("count") is long cn ? Loc.F(" von {0}", " of {0}", cn) : "") : "") + (cw.Str("path") is { } pth ? Loc.F("\nPfad {0}", "\nPath {0}", pth) : "")));
        if (j.Obj("explorer") is { } ex)
            rows.Add(("Explorer", (ex.Str("folder") ?? ex.Str("location") ?? "") + (ex.Str("folderAfter") is { } fa && fa != ex.Str("folder") ? $"\n→ {fa}" : "") + (ex.LongN("selectedCount") is long sc && sc > 0 ? Loc.F("\n{0} ausgewählt", "\n{0} selected", sc) : "")));
        if (j.Obj("data")?.Obj("fileDialog") is { } fd && fd.Str("folder") is { } fdf)
            rows.Add((Loc.L("Dateidialog", "File dialog"), fdf + (fd.Str("fileNameControl") is { } fnc ? Loc.F("\nDateiname-Feld {0}", "\nFile name field {0}", fnc) : "")));
        if (j.Obj("browser") is { } br)
            rows.Add(("Browser", $"{br.Str("browser")}\n{br.Str("url")}" + (br.Str("urlAfter") is { } ua && ua != br.Str("url") ? $"\n→ {ua}" : "")));
        if (j.Obj("office") is { } of)
            rows.Add(("Office", string.Join("\n", new[] { of.Str("app"), of.Str("workbookName") ?? of.Str("documentName"), of.Str("sheet") is { } sh ? Loc.F("Blatt {0}", "Sheet {0}", sh) + (of.Str("cell") is { } cell ? Loc.F(" · Zelle {0}", " · Cell {0}", cell) : "") : null }.Where(x => x != null))));
        if (j.Obj("verify")?.Obj("statusBar") is { } sb)
            rows.Add((Loc.L("Statusleiste", "Status bar"), string.Join(" | ", (sb.Arr("parts") ?? new JsonArray()).Select(x => x?.ToString())) + ((sb.Arr("changed")?.Count ?? 0) > 0 ? Loc.L("\n(nach der Aktion geändert)", "\n(changed after the action)") : "")));
        if (j.Obj("target")?.Obj("win32")?.Obj("control")?.Obj("caret") is { } ca)
            rows.Add((Loc.L("Schreibmarke", "Caret"), Loc.F("Zeile {0}, Spalte {1}", "Line {0}, column {1}", ca.LongN("line"), ca.LongN("col")) + (ca.Long("selLen") > 0 ? Loc.F(" · {0} Zeichen markiert", " · {0} characters selected", ca.Long("selLen")) : "") + (ca.Bool("readOnly") ? Loc.L(" · schreibgeschützt", " · read-only") : "")));
        if (j.Obj("target")?.Obj("win32")?.Obj("msaa") is { } ms)
            rows.Add(("MSAA", $"{ms.Str("roleText") ?? ms.Str("role")}" + (ms.Str("defaultAction") is { } da ? Loc.F(" · Standardaktion {0}", " · Default action {0}", Q(da)) : "")));
        if (rows.Count == 0) return;
        _infoHost.Children.Add(U.SectionLabel(Loc.L("Programmkontext", "Application context"), new Thickness(0, 24, 0, 2)));
        foreach (var (label, value) in rows) InfoRow(label, ReadOnlyText(value.Trim(), Theme.Fg, Theme.FsHint));
    }

    // =====================================================================================
    // Direktbearbeitung
    // =====================================================================================

    void FocusInlineTitle()
    {
        if (Sel == null) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { _editTitle?.Focus(); _editTitle?.SelectAll(); });
    }

    /// <summary>Übernimmt geänderte Überschrift und geänderten Text sofort.</summary>
    void InlineCommit()
    {
        if (_editAnchor is not long anchor || _editTitle == null || _editBody == null || _editTitle.IsReadOnly) return;
        string t = _editTitle.Text.Trim();
        bool bodyChanged = _editBody.Changed(out var b, out var rich);
        if (t == _editOrigTitle.Trim() && !bodyChanged) return;
        if (t.Length == 0) { _editTitle.Text = _editOrigTitle; return; }
        b = b.TrimEnd();
        _editOrigTitle = t; _editBody.MarkSaved(b, rich);
        SaveText(anchor, t, b, rich);
    }

    /// <summary>
    /// Speichert ohne Neuaufbau: Felder, Liste und Bild bleiben stehen – Schreibmarke, Bildlauf und offene Menüs also auch. Nur die Zeile
    /// in der Liste und der Knopf „Automatischer Text“ ziehen nach.
    /// </summary>
    void SaveText(long anchor, string title, string body, bool rich = false)
    {
        // führender Schritt einer Gruppe: der Text gehört dem zusammengefassten Schritt
        if (anchor >= 0 && _view.MergeOf(anchor) is { lead: true } mg) SaveMergeText(mg.id, title, body, rich);
        else QuietChange(e =>
        {
            var se = StepEdit(e, anchor);
            var text = se["text"] as JsonObject ?? new JsonObject();
            var o = new JsonObject { ["title"] = title, ["body"] = body, ["by"] = "user", ["atUtc"] = Json.UtcNow() };
            if (rich) o["fmt"] = 1;
            text[_view.Language] = o;
            se["text"] = text;
        });
        RefreshRow(anchor);
        if (_editAnchor == anchor && anchor >= 0 && _resetText != null) _resetText.Visibility = Visibility.Visible;
    }

    void ResetText(ViewStep s)
    {
        if (!s.Manual && _view.MergeOf(s.Anchor) is { lead: true } mg) { ResetMergeText(mg.id); return; }
        Change(e =>
        {
            var se = StepEdit(e, s.Anchor);
            if (se["text"] is JsonObject t) { t.Remove(_view.Language); if (t.Count == 0) se.Remove("text"); }
        });
    }
}
