using System.Windows;
using System.Windows.Controls;
using StepRecorder.Data;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>
/// Lizenztexte dieses Programms und der Bestandteile Dritter (Hilfe › Über). Sie stehen im Programm selbst, weil die EXE ohne
/// Installation und ohne Begleitdateien weitergegeben wird (<see cref="Notices"/>).
/// </summary>
static class LicenseDialog
{
    public static void Show(Window owner)
    {
        var w = new DialogWindow { Title = Loc.L("Lizenztexte", "Licence texts"), Width = 660, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        Theme.Prepare(w, Theme.Surface);
        var frame = U.CodeBox(Notices.License);
        var text = ((TextBox)frame.Child).Named(w.Title);
        text.Height = Math.Clamp(Theme.ActiveWorkArea().Height - 300, 160, 460);   // feste Höhe, damit beim Umschalten nichts springt
        var (track, parts) = U.Segmented("licence", 0, (null, AppInfo.DisplayName), (null, Loc.L("Bestandteile Dritter", "Third-party components")));
        track.Margin = new Thickness(-4, 0, 0, 10);
        void Fill(string s) { text.Text = s; text.ScrollToHome(); }
        parts[0].Checked += (_, _) => Fill(Notices.License);
        parts[1].Checked += (_, _) => Fill(Notices.ThirdParty);
        U.Dialog(w, w.Title, U.Col(track, frame), U.Primary(Loc.L("Schließen", "Close"), () => w.Close()));
        w.ShowDialog();
    }
}
