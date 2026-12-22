using System.Drawing;
using System.Drawing.Imaging;

namespace StepRecorder.Data;

/// <summary>
/// Bilder speichern. System.Drawing legt seine Liste der Bildformate beim ersten Speichern an und zeigt sie anderen Threads schon, bevor
/// sie gefüllt ist: Entstehen die ersten Bilder gleichzeitig – Vorschaubilder der Startseite, Einzelbilder einer Aufnahme –, scheitert
/// eines davon mit „encoder“. Der statische Konstruktor füllt die Liste einmal, während alle anderen warten.
/// </summary>
public static class ImageCodecs
{
    static ImageCodecs() { using var b = new Bitmap(1, 1); b.Save(Stream.Null, ImageFormat.Png); }

    public static void SavePng(this Bitmap b, Stream s) => b.Save(s, ImageFormat.Png);
    public static void SavePng(this Bitmap b, string path) => b.Save(path, ImageFormat.Png);
    public static void SaveBmp(this Bitmap b, Stream s) => b.Save(s, ImageFormat.Bmp);
}
