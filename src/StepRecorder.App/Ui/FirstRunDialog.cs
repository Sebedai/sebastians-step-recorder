using System.Windows;
using System.Windows.Controls;
using StepRecorder.Data;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Begrüßung beim allerersten Start (noch keine Einstellungsdatei): in drei Bildern, wie es geht, dazu nur, was man sofort sieht –
/// Sprache und Darstellung. Ein Wechsel wirkt sofort. Alles Übrige hat gute Vorgaben und steht unter „Einstellungen“.
/// </summary>
sealed class FirstRunDialog : DialogWindow
{
    /// <summary>Sprache oder Darstellung gewechselt: das Fenster neu aufbauen.</summary>
    bool _again;
    bool _more;

    FirstRunDialog(AppSettings s)
    {
        Title = AppInfo.DisplayName; Width = 660; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterScreen; ResizeMode = ResizeMode.NoResize;
        Theme.Prepare(this, Theme.Surface);

        // So geht es
        var steps = new Grid { Margin = new Thickness(0, 4, 0, 24) };
        int n = 0;
        foreach (var (glyph, head, text) in new[]
        {
            (Theme.IRecord, Loc.L("Aufnehmen", "Record"), Loc.L("Ein Klick, dann arbeiten Sie wie immer.", "One click, then work as usual.")),
            (Theme.IEdit, Loc.L("Überarbeiten", "Polish"), Loc.L("Jeder Klick steht als Schritt mit Bild und Text da.", "Every click is there as a step with image and text.")),
            (Theme.IExport, Loc.L("Weitergeben", "Share"), Loc.L("Als PDF, Word, HTML oder in eine E-Mail kopiert.", "As PDF, Word, HTML or copied into an e-mail.")),
        })
        {
            var badge = U.IconBadge(glyph, 44, Theme.AccentSoft, Theme.AccentText, 20); badge.HorizontalAlignment = HorizontalAlignment.Left;
            var card = U.Card(U.Col(badge, U.Text(head, Theme.FsBody, true, margin: new Thickness(0, 12, 0, 2)), U.Hint(text)), new Thickness(16, 16, 14, 16), new Thickness(n == 0 ? 0 : 6, 0, n == 2 ? 0 : 6, 0));
            steps.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(card, n++); steps.Children.Add(card);
        }

        void Again() { _again = true; DialogResult = false; }
        var ui = SettingsUi.Choice(s.UiLanguage, v => { s.UiLanguage = v; Again(); return true; }, ("system", Loc.L("Wie Windows", "Like Windows")), ("de", "Deutsch"), ("en", "English"));
        var theme = SettingsUi.Choice(s.Theme, v => { s.Theme = v; Again(); return true; }, ("dark", Loc.L("Dunkel", "Dark")), ("light", Loc.L("Hell", "Light")), ("system", Loc.L("Wie Windows", "Like Windows")));
        ui.MinWidth = theme.MinWidth = 0;
        var choice = new Grid();
        choice.ColumnDefinitions.Add(new ColumnDefinition()); choice.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); choice.ColumnDefinitions.Add(new ColumnDefinition());
        var right = U.Field(Loc.L("Darstellung", "Appearance"), theme); Grid.SetColumn(right, 2);
        choice.Children.Add(U.Field(Loc.L("Sprache", "Language"), ui)); choice.Children.Add(right);

        var shield = U.Icon(Theme.IShield, 14, Theme.Muted); shield.Margin = new Thickness(0, 3, 10, 0); shield.VerticalAlignment = VerticalAlignment.Top;
        var safe = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(shield, Dock.Left); safe.Children.Add(shield);
        safe.Children.Add(U.Hint(Loc.L("Alles bleibt auf diesem Computer. Passwortfelder werden maskiert, Passwortmanager nie aufgezeichnet.", "Everything stays on this computer. Password fields are masked, password managers are never recorded.")));

        var more = U.Btn(null, Loc.L("Weitere Einstellungen …", "More settings …"), () => { _more = true; DialogResult = true; }, null, "Ghost");
        U.Dialog(this, Loc.L("Willkommen! Einmal zeigen genügt.", "Welcome! Showing it once is enough."), U.Col(steps, choice, safe),
            more, U.Primary(Loc.L("Los geht’s", "Let’s go"), () => DialogResult = true).OnEnter());
    }

    /// <summary>
    /// Beim ersten Start zeigen (keine Einstellungsdatei; nicht für Kommandozeilenbefehle). Gespeichert wird immer, damit die
    /// Begrüßung nicht wiederkommt. Liefert die Seite, mit der es weitergeht, oder null, wenn nichts gezeigt wurde.
    /// </summary>
    public static string? ShowIfFirstRun(bool firstRun, Application app)
    {
        if (!firstRun && Environment.GetEnvironmentVariable("STEPRECORDER_FIRSTRUN") != "1") return null;
        var s = AppSettings.Load();
        FirstRunDialog d;
        do
        {
            string theme = s.Theme;
            d = new FirstRunDialog(s);
            d.ShowDialog();
            Loc.Init(s.UiLanguage, applyToThreads: true);
            if (s.Theme != theme) { app.Resources.MergedDictionaries.Clear(); Theme.Init(app); }
        } while (d._again);
        // Anleitungen in der Sprache, in der auch das Programm spricht – ändern unter Einstellungen › Anleitungen
        s.Language = Loc.IsGerman ? "de" : "en";
        s.Save();
        return d._more ? "settings" : "new";
    }
}
