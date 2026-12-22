using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace StepRecorder.ReadLayer;

/// <summary>Bilder, die jemand von außen in eine Anleitung holt: aus Dateien oder aus der Zwischenablage.</summary>
public static class ImageInput
{
    static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

    /// <summary>Muster für Dateidialoge.</summary>
    public static string Pattern => string.Join(";", Extensions.Select(x => "*" + x));

    public static bool IsImage(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Längste Seite eines übernommenen Fotos. Bildschirmfotos bleiben unverändert, auch von großen Monitoren.</summary>
    public const int MaxPhotoSide = 2560;

    /// <summary>Bilddatei laden: Fotos aufrecht drehen (die Kamera vermerkt nur, wie sie gehalten wurde) und verkleinern.</summary>
    public static Bitmap Load(string path)
    {
        using var src = new Bitmap(path);
        bool photo = src.RawFormat.Equals(ImageFormat.Jpeg);
        const int orientation = 0x0112;
        if (src.PropertyIdList.Contains(orientation) && src.GetPropertyItem(orientation)?.Value is { Length: > 0 } v)
        {
            var turn = v[0] switch
            {
                2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone, 4 => RotateFlipType.Rotate180FlipX, 5 => RotateFlipType.Rotate90FlipX,
                6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX, 8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
            };
            if (turn != RotateFlipType.RotateNoneFlipNone) src.RotateFlip(turn);
        }
        return Flat(src, photo ? MaxPhotoSide : int.MaxValue);
    }

    /// <summary>Unabhängige Kopie ohne Transparenz (weißer Grund) und in Pixeln gemessen – so rechnet auch die Aufnahme.</summary>
    public static Bitmap Flat(Bitmap src, int maxSide = int.MaxValue)
    {
        double f = Math.Min(1.0, maxSide / (double)Math.Max(src.Width, src.Height));
        int w = Math.Max(1, (int)Math.Round(src.Width * f)), h = Math.Max(1, (int)Math.Round(src.Height * f));
        var dst = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        dst.SetResolution(96, 96);
        using var g = Graphics.FromImage(dst);
        g.Clear(Color.White);
        bool same = w == src.Width && h == src.Height;
        g.InterpolationMode = same ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = same ? PixelOffsetMode.Half : PixelOffsetMode.HighQuality;
        g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
        return dst;
    }
}
