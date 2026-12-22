using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StepRecorder.Settings;

namespace StepRecorder.App.Ui;

/// <summary>Explorer und Standardprogramme – Pfade immer in Anführungszeichen.</summary>
static class Shell
{
    /// <summary>Datei mit dem Standardprogramm öffnen (nie für Skripte verwenden).</summary>
    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { UiApp.ShowError(ex); }
    }

    /// <summary>Im Explorer zeigen: Datei markiert, Ordner geöffnet.</summary>
    public static void Reveal(string path)
    {
        try
        {
            if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
            else if (Directory.Exists(path)) Process.Start("explorer.exe", $"\"{path}\"");
            else if (Path.GetDirectoryName(path) is { } dir && Directory.Exists(dir)) Process.Start("explorer.exe", $"\"{dir}\"");
        }
        catch (Exception ex) { UiApp.ShowError(ex); }
    }

    public static void CopyPath(string path)
    {
        for (int i = 0; i < 5; i++)
        {
            try { Clipboard.SetText(path); return; }
            catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(60); }
        }
    }

    static DataObject Files(params string[] paths) { var d = new DataObject(); var l = new StringCollection(); l.AddRange(paths); d.SetFileDropList(l); return d; }

    /// <summary>Dateien in die Zwischenablage legen wie „Kopieren“ im Explorer: einfügen in E-Mail, Chat oder Ordner.</summary>
    public static bool CopyFiles(params string[] paths)
    {
        for (int i = 0; i < 5; i++)
        {
            try { Clipboard.SetDataObject(Files(paths), true); return true; }
            catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(60); }
        }
        return false;
    }

    /// <summary>
    /// Fertige Datei als Kachel: lässt sich direkt in eine E-Mail, einen Chat oder einen Ordner ziehen; Doppelklick öffnet sie, Rechtsklick
    /// bietet Pfad und Ordner an.
    /// </summary>
    public static FrameworkElement FileTile(string path, Action? open)
    {
        bool folder = Directory.Exists(path);
        string dir = Path.GetDirectoryName(path.TrimEnd('\\', '/')) ?? "";
        var name = new TextBlock { Text = Path.GetFileName(path.TrimEnd('\\', '/')), FontSize = Theme.FsBody, FontWeight = FontWeights.SemiBold, Foreground = Theme.Fg, TextTrimming = TextTrimming.CharacterEllipsis };
        var where = new TextBlock { Text = (File.Exists(path) ? Loc.Bytes(new FileInfo(path).Length) + " · " : "") + dir, FontSize = Theme.FsCaption, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
        var badge = U.IconBadge(folder ? Theme.IFolder : Theme.IDoc, 40, Theme.AccentSoft, Theme.AccentText, 18); badge.Margin = new Thickness(0, 0, 14, 0);
        var text = U.Col(name, where); text.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel(); DockPanel.SetDock(badge, Dock.Left); line.Children.Add(badge); line.Children.Add(text);
        var tile = U.Card(line, new Thickness(14, 12, 16, 12));
        tile.Cursor = Cursors.Hand;
        tile.ToolTip = path + "\n" + Loc.L("In eine E-Mail, einen Chat oder einen Ordner ziehen", "Drag into an e-mail, a chat or a folder");
        Point? down = null;
        tile.MouseLeftButtonDown += (_, e) => { down = e.GetPosition(tile); if (e.ClickCount == 2) { down = null; open?.Invoke(); } };
        tile.MouseLeftButtonUp += (_, _) => down = null;
        tile.MouseMove += (_, e) =>
        {
            if (down is not { } p || e.LeftButton != MouseButtonState.Pressed) return;
            var d = e.GetPosition(tile) - p;
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            down = null;
            DragDrop.DoDragDrop(tile, Files(path), DragDropEffects.Copy);
        };
        var menu = U.MenuScope(new ContextMenu());
        menu.Items.Add(U.Mi(Loc.L("Pfad kopieren", "Copy path"), null, () => CopyPath(path), Theme.ICopy));
        menu.Items.Add(U.Mi(Loc.L("Im Ordner zeigen", "Show in folder"), null, () => Reveal(path), Theme.IFolder));
        tile.ContextMenu = menu;
        return tile;
    }
}
