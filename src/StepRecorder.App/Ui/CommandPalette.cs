using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using StepRecorder.ReadLayer;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>Treffer neben den Befehlen, z. B. ein Schritt der Anleitung.</summary>
sealed record PaletteExtra(string Glyph, string Name, string Info, Action Run);

/// <summary>
/// Befehlssuche des Editors (Strg+Umschalt+P; 08 §12, Paket 15): findet jeden Befehl der Befehlstabelle über Namen, Gruppe und
/// Alltagswörter („löschen“, „anonymisieren“) – auch die ohne Tastenkürzel –, dazu Schritte der Anleitung über ihren Text. Ohne Eingabe
/// stehen oben die zuletzt benutzten und die gerade passenden Befehle. Pfeiltasten wählen, Eingabe oder ein Klick führt aus, Esc schließt.
/// Ändernde Befehle (<see cref="ViewerCmd.Edits"/>) sind bei schreibgeschützten Aufnahmen gesperrt: gedämpft angezeigt, beim Ausführen gemeldet.
/// </summary>
static class CommandPalette
{
    /// <summary>Zuletzt ausgeführte Befehle (für diese Programmsitzung).</summary>
    static readonly List<string> Recent = new();

    /// <summary>Alltagswörter, unter denen ein Befehl auch gefunden wird.</summary>
    static string Words(string id) => id switch
    {
        "hide" or "deleteInserted" => Loc.L("löschen entfernen weg", "delete remove"),
        "undo" => Loc.L("zurück rückgängig", "back revert"),
        "export" => Loc.L("speichern als erstellen teilen weitergeben PDF Word HTML PowerPoint", "save as create share PDF Word HTML PowerPoint"),
        "export:html" => Loc.L("Browser Webseite speichern", "browser web page save"),
        "export:docx" => Loc.L("Microsoft DOCX speichern", "Microsoft DOCX save"),
        "export:pdf" => Loc.L("drucken speichern", "print save"),
        "export:md" => Loc.L("Wiki Git", "wiki Git"),
        "export:pptx" => Loc.L("Folien Schulung Präsentation", "slides training presentation"),
        "export:tour" => Loc.L("interaktiv durchklicken Demo", "interactive demo"),
        "export:gif" => Loc.L("animiert Chat", "animated chat"),
        "export:mp4" => Loc.L("Film MP4 Teams", "movie MP4 Teams"),
        "export:bugreport" => Loc.L("Ticket Issue Jira", "ticket issue Jira"),
        "export:ki" => Loc.L("ChatGPT Claude Copilot KI", "ChatGPT Claude Copilot AI"),
        "export:ahk" => Loc.L("Makro Skript automatisieren", "macro script automate"),
        "export:uitest" or "testability" => "FlaUI pywinauto Playwright AutomationId",
        "publish" => Loc.L("exportieren stapel", "export batch"),
        "copyGuide" => Loc.L("E-Mail Teams Word einfügen teilen", "e-mail Teams Word paste share"),
        "copyBugReport" => Loc.L("Ticket Jira Bug", "ticket Jira"),
        "support" => Loc.L("Helpdesk Ticket ZIP", "help desk ticket ZIP"),
        "pack" => Loc.L("steprec packen Kollege Archiv senden", "steprec pack colleague archive send"),
        "review" => Loc.L("Passwort vertraulich Datenschutz prüfen", "password confidential privacy check"),
        "piiScan" => Loc.L("Datenschutz DSGVO E-Mail Name anonymisieren", "privacy GDPR e-mail name anonymize"),
        "redactText" or "redactStep" or "toolRedact" => Loc.L("anonymisieren verbergen Datenschutz schwarzer Balken", "anonymize hide privacy black bar"),
        "finalRedact" => Loc.L("anonymisieren Datenschutz unwiderruflich", "anonymize privacy irreversible"),
        "toolBlur" or "toolPixelate" => Loc.L("unkenntlich anonymisieren Unschärfe", "obscure anonymize"),
        "toolBadge" => Loc.L("nummerieren Zahl Kreis", "numbering digit circle"),
        "toolRect" => Loc.L("Rechteck Kasten markieren", "box frame mark"),
        "toolHighlight" => Loc.L("Textmarker gelb markieren", "marker yellow mark"),
        "toolCrop" => Loc.L("Ausschnitt beschneiden", "trim section"),
        "toolText" or "toolCallout" => Loc.L("beschriften", "label caption"),
        "comment" => Loc.L("Kommentar Tipp Warnung Achtung Kasten Notiz", "comment tip warning caution box"),
        "editText" => Loc.L("Titel ändern umbenennen", "title change rename"),
        "rename" => Loc.L("Titel ändern Name", "title change name"),
        "insertStep" => Loc.L("neuer Schritt hinzufügen", "new step add"),
        "insertFile" or "insertClip" or "insertShot" => Loc.L("neuer Schritt hinzufügen Screenshot", "new step add screenshot"),
        "replaceShot" or "replaceFile" or "replaceClip" => Loc.L("austauschen Screenshot", "swap screenshot"),
        "chapter" or "suggestChapters" => Loc.L("Abschnitt Überschrift gliedern", "section heading structure"),
        "merge" => Loc.L("verbinden zusammenführen vereinen", "join combine"),
        "splitStep" => Loc.L("aufteilen trennen", "divide separate"),
        "rerecord" or "continueRec" or "append" => Loc.L("aufnehmen weiter nachträglich", "record again later"),
        "cleanup" => Loc.L("überflüssig doppelt bereinigen", "unnecessary duplicate tidy"),
        "quality" => Loc.L("Fehler prüfen Rechtschreibung", "errors check"),
        "translations" => Loc.L("Englisch Sprache übersetzen", "language translate"),
        "find" or "replace" => Loc.L("finden Suche", "search"),
        "present" or "play" => Loc.L("Vollbild vorführen Diashow", "full screen show slideshow"),
        "lightbox" => Loc.L("Vollbild vergrößern", "full screen enlarge"),
        "history" => Loc.L("frühere Version wiederherstellen", "earlier version restore"),
        "pageView" => Loc.L("Dokument Druckansicht", "document print layout"),
        "settings" => Loc.L("Optionen dunkel hell Sprache", "options preferences dark light language"),
        "shortcuts" or "help" => Loc.L("Tasten Hilfe", "keys help"),
        "generalize" => Loc.L("Platzhalter ersetzen", "placeholder replace"),
        _ => ""
    };

    public static void Show(Window owner, IReadOnlyList<ViewerCmd> commands, Func<string, string?> gestureOf, bool readOnly, Action readOnlyNotice,
        IReadOnlyList<string> suggested, Func<string, IEnumerable<PaletteExtra>> extras)
    {
        var groups = ViewerCommands.Groups().ToDictionary(g => g.id, g => g.label);
        var all = commands.Where(c => c.Palette).GroupBy(c => c.Id).Select(g => g.First()).ToList();
        bool Locked(ViewerCmd c) => readOnly && c.Edits;
        var w = new Window { Title = Loc.L("Befehlssuche", "Command search"), WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = owner, SizeToContent = SizeToContent.Height };
        Theme.Prepare(w, Theme.Surface);
        // unter dem Suchfeld der Kopfzeile, wie die Suche in Office
        w.Width = Math.Min(600, Math.Max(400, owner.ActualWidth - 80));
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        var origin = owner.PointToScreen(new Point(0, 0));
        var src = PresentationSource.FromVisual(owner)?.CompositionTarget;
        if (src != null) origin = src.TransformFromDevice.Transform(origin);
        w.Left = origin.X + (owner.ActualWidth - w.Width) / 2; w.Top = origin.Y + 44;

        var search = new Wpf.Ui.Controls.TextBox
        {
            PlaceholderText = Loc.L("Was möchten Sie tun? Befehl, Schrittnummer oder Text aus einem Schritt", "What do you want to do? Command, step number or text from a step"),
            Icon = new Wpf.Ui.Controls.FontIcon { Glyph = Theme.ISearch, FontFamily = Theme.Icons, FontSize = 15 }, FontSize = Theme.FsSub, Padding = new Thickness(10, 9, 8, 9), Margin = new Thickness(12, 12, 12, 6)
        };
        System.Windows.Automation.AutomationProperties.SetName(search, Loc.L("Befehl suchen", "Search command"));
        var list = new ListBox { Margin = new Thickness(6, 0, 6, 8), BorderThickness = new Thickness(0), Background = Brushes.Transparent, MaxHeight = 420, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        list.ItemContainerStyle = Theme.Style("StepItem");   // Auswahl zart hinterlegt – der Text bleibt gut lesbar
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        bool closing = false;
        w.Closing += (_, _) => closing = true;

        void Head(string text) => list.Items.Add(new ListBoxItem { Content = U.Text(text, Theme.FsCaption, true, Theme.Muted), IsEnabled = false, Focusable = false, Padding = new Thickness(12, 8, 8, 2) });
        void Row(string? glyph, string name, string info, string? gesture, bool locked, object tag)
        {
            var row = new DockPanel { LastChildFill = true };
            var icon = U.Icon(glyph ?? "", 15, Theme.Fg2); icon.Width = 28; icon.TextAlignment = TextAlignment.Left;
            DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
            if (gesture is { Length: > 0 }) { var k = Shortcuts.Keycap(gesture); k.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(k, Dock.Right); row.Children.Add(k); }
            if (info.Length > 0)
            {
                var sub = U.Text(info, Theme.FsCaption, fg: Theme.Muted, margin: new Thickness(12, 0, 8, 0)); sub.VerticalAlignment = VerticalAlignment.Center; sub.TextWrapping = TextWrapping.NoWrap;
                DockPanel.SetDock(sub, Dock.Right); row.Children.Add(sub);
            }
            row.Children.Add(new TextBlock { Text = name, FontSize = Theme.FsBody, Foreground = locked ? Theme.Muted : Theme.Fg, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            if (locked) row.ToolTip = Loc.L("Schreibgeschützte Aufnahme – ändernde Befehle sind gesperrt.", "Read-only recording – commands that change it are locked.");
            var item = new ListBoxItem { Content = row, Tag = tag, Padding = new Thickness(12, 6, 8, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(item, name + (gesture is { Length: > 0 } ? ", " + gesture : ""));
            list.Items.Add(item);
        }
        void Command(ViewerCmd c, bool group = true) => Row(ViewerWindow.GlyphOf(c.Id), c.PaletteName, group ? groups.GetValueOrDefault(c.Group) ?? "" : "", gestureOf(c.Id), Locked(c), c);

        void Fill()
        {
            list.Items.Clear();
            string q = search.Text.Trim();
            if (q.Length == 0)
            {
                var recent = Recent.Select(id => all.FirstOrDefault(c => c.Id == id)).OfType<ViewerCmd>().Take(4).ToList();
                if (recent.Count > 0) { Head(Loc.L("Zuletzt benutzt", "Recently used")); recent.ForEach(c => Command(c)); }
                var fit = suggested.Select(id => all.FirstOrDefault(c => c.Id == id)).OfType<ViewerCmd>().Where(c => !recent.Contains(c) && !Locked(c)).Take(6).ToList();
                if (fit.Count > 0) { Head(Loc.L("Passt gerade", "Fits right now")); fit.ForEach(c => Command(c)); }
                foreach (var (gid, label) in ViewerCommands.Groups())
                {
                    var rest = all.Where(c => c.Group == gid && !recent.Contains(c) && !fit.Contains(c)).OrderBy(c => c.PaletteName, StringComparer.CurrentCultureIgnoreCase).ToList();
                    if (rest.Count == 0) continue;
                    Head(label); rest.ForEach(c => Command(c, group: false));
                }
            }
            else
            {
                var hits = all.Select(c => (c, score: CommandSearch.Score(q, c.PaletteName, c.Label + " " + Words(c.Id) + " " + (groups.GetValueOrDefault(c.Group) ?? "") + " " + c.Id)))
                    .Where(x => x.score >= 0).OrderBy(x => x.score).ThenBy(x => Recent.IndexOf(x.c.Id) is int i && i >= 0 ? i : int.MaxValue).ThenBy(x => x.c.PaletteName, StringComparer.CurrentCultureIgnoreCase).ToList();
                foreach (var (c, _) in hits) Command(c);
                var found = q.Length >= 2 || char.IsDigit(q[0]) ? extras(q).Take(8).ToList() : new List<PaletteExtra>();
                if (found.Count > 0) { Head(Loc.L("Schritte", "Steps")); foreach (var x in found) Row(x.Glyph, x.Name, x.Info, null, false, x); }
                if (list.Items.Count == 0) Head(Loc.F("Nichts gefunden zu „{0}“.", "Nothing found for “{0}”.", q));
            }
            list.SelectedIndex = list.Items.OfType<ListBoxItem>().ToList().FindIndex(i => i.IsEnabled);
            if (list.Items.Count > 0) list.ScrollIntoView(list.Items[0]);
        }
        void RunSelected()
        {
            if (closing || list.SelectedItem is not ListBoxItem { Tag: { } tag }) return;
            w.Close();
            owner.Dispatcher.BeginInvoke(() =>
            {
                if (tag is PaletteExtra x) { x.Run(); return; }
                if (tag is not ViewerCmd c) return;
                Recent.Remove(c.Id); Recent.Insert(0, c.Id);
                if (Recent.Count > 12) Recent.RemoveAt(Recent.Count - 1);
                if (Locked(c)) { readOnlyNotice(); return; }   // wie die Menüs (enabled: !ro), aber mit Begründung
                if (c.When == null || c.When()) try { c.Run(); } catch (Exception ex) { UiApp.ShowError(ex); }
            });
        }
        void Step(int dir)
        {
            for (int i = list.SelectedIndex + dir; i >= 0 && i < list.Items.Count; i += dir)
                if (list.Items[i] is ListBoxItem { IsEnabled: true }) { list.SelectedIndex = i; list.ScrollIntoView(list.Items[i]); return; }
            if (dir < 0 && list.Items.Count > 0) list.ScrollIntoView(list.Items[0]);
        }
        search.TextChanged += (_, _) => Fill();
        w.PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Escape: w.Close(); break;
                case Key.Down: Step(+1); break;
                case Key.Up: Step(-1); break;
                case Key.PageDown: for (int i = 0; i < 8; i++) Step(+1); break;
                case Key.PageUp: for (int i = 0; i < 8; i++) Step(-1); break;
                case Key.Enter: RunSelected(); break;
                default: return;
            }
            e.Handled = true;
        };
        // ein Klick genügt; Klicks auf die Bildlaufleiste oder Zwischenüberschriften tun nichts
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(list, d) is ListBoxItem { IsEnabled: true } hit) { list.SelectedItem = hit; RunSelected(); e.Handled = true; }
        };
        // daneben klicken schließt, wie bei einem Menü
        w.Deactivated += (_, _) => { if (!closing && !DevSnapshots.Requested) w.Close(); };
        w.Content = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(1), Child = U.Col(search, list) };
        Fill();
        w.Loaded += (_, _) => search.Focus();
        w.ShowDialog();
    }
}
