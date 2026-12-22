using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using StepRecorder.Data;
using StepRecorder.ReadLayer;

namespace StepRecorder.Tests;

/// <summary>Eigene Schritte: genau an der gewählten Stelle – mit und ohne eigene Reihenfolge – und Bilder von außen.</summary>
[Collection("Loc")]
public class OwnStepsTests : IDisposable
{
    readonly string _folder = SyntheticSession.Create();
    public void Dispose() { try { Directory.Delete(_folder, true); } catch { } }

    static List<long> Order(SessionView v) => StepSplit.Shown(v).Select(s => s.Anchor).ToList();

    /// <summary>Fügt ein und prüft, dass die neuen Schritte direkt hinter <paramref name="prev"/> stehen und sonst alles bleibt, wie es war.</summary>
    static List<long> Insert(SessionView v, ViewStep? prev, params string[] titles)
    {
        var before = Order(v);
        var added = StepSplit.InsertAfter(v.Edits, StepSplit.Shown(v), prev, titles.Select(t => new NewStep(t)).ToArray());
        v.Rebuild();
        before.InsertRange(prev == null ? 0 : before.IndexOf(prev.Anchor) + 1, added);
        Assert.Equal(before, Order(v));
        return added;
    }

    static ViewStep Step(SessionView v, long anchor) => StepSplit.Shown(v).Single(s => s.Anchor == anchor);

    [Fact]
    public void Insert_AfterRecordedStep_NeedsNoOwnOrder()
    {
        using var v = SessionView.Open(_folder, headless: true);
        var st = v.GuideSteps()[1];
        var a = Insert(v, st, "Eins", "Zwei", "Drei");
        Assert.Equal(3, a.Distinct().Count());
        Assert.Null(v.Edits["order"]);                                      // neue Aufnahmen (Neuaufnahme eines Abschnitts) reihen sich weiter von selbst ein
        Assert.Equal(new[] { "Eins", "Zwei", "Drei" }, a.Select(x => Step(v, x).Title));
    }

    [Fact]
    public void Insert_BetweenOwnSteps_LandsBetweenThem()
    {
        using var v = SessionView.Open(_folder, headless: true);
        var st = v.GuideSteps()[1];
        var a = Insert(v, st, "Eins", "Zwei");
        Insert(v, Step(v, a[0]), "Dazwischen");
        Insert(v, st, "Ganz vorn dabei");                                   // direkt hinter dem aufgezeichneten, vor allen eigenen
        Insert(v, Step(v, a[1]), "Letzter");
    }

    [Fact]
    public void Insert_AtTheFront()
    {
        using var v = SessionView.Open(_folder, headless: true);
        Insert(v, null, "Vorwort");
        Insert(v, null, "Noch davor", "Danach");
    }

    [Fact]
    public void Insert_IntoReorderedGuide()
    {
        using var v = SessionView.Open(_folder, headless: true);
        var order = Order(v);
        order.Reverse();
        v.Edits["order"] = new JsonArray(order.Select(x => (JsonNode)x).ToArray());
        v.Rebuild();
        Assert.Equal(order, Order(v));
        Insert(v, Step(v, order[2]), "Eins", "Zwei");
        Insert(v, null, "Vorwort");
        Insert(v, Step(v, order[^1]), "Schluss");
    }

    /// <summary>
    /// Früher rutschte ein Schritt, der in der Reihenfolge fehlte, ans Ende, und ein dahinter eingefügter an die zweite Stelle.
    /// So etwas entsteht, wenn eine Neuaufnahme erst nach dem Umsortieren zurückgenommen wird.
    /// </summary>
    [Fact]
    public void StepMissingFromOrder_StaysBehindItsPredecessor()
    {
        using var v = SessionView.Open(_folder, headless: true);
        var recorded = v.All.Select(s => s.Anchor).ToList();
        Assert.True(recorded.Count >= 4);
        long missing = recorded[1], late = recorded[^1];
        // letzter Schritt nach vorn; der zweite steht nicht in der Liste
        var order = new List<long> { late };
        order.AddRange(recorded.Where(x => x != late && x != missing));
        v.Edits["order"] = new JsonArray(order.Select(x => (JsonNode)x).ToArray());
        v.Rebuild();
        order.Insert(order.IndexOf(recorded[0]) + 1, missing);
        Assert.Equal(order, Order(v));
        Insert(v, Step(v, missing), "Dahinter");
    }

    /// <summary>Schritte, die erst nach dem Umsortieren aufgenommen wurden, stehen am Ende.</summary>
    [Fact]
    public void StepsRecordedAfterReordering_ComeLast()
    {
        using var v = SessionView.Open(_folder, headless: true);
        var recorded = v.All.Select(s => s.Anchor).ToList();
        var order = recorded.Take(recorded.Count - 2).Reverse().ToList();
        v.Edits["order"] = new JsonArray(order.Select(x => (JsonNode)x).ToArray());
        v.Rebuild();
        Assert.Equal(order.Concat(recorded.TakeLast(2)), Order(v));
    }

    [Fact]
    public void Assets_OfTheSameMoment_KeepTheirOwnNames()
    {
        using var v = SessionView.Open(_folder, headless: true);
        using var b = new Bitmap(4, 4);
        var ids = Enumerable.Range(0, 25).Select(_ => v.AddAsset(b, "schritt")).ToList();
        Assert.Equal(25, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(File.Exists(Path.Combine(v.AssetsDir, id[2..]))));
    }

    // ---------- Bilder von außen ----------

    string Temp(string name) => Path.Combine(_folder, name);

    static PropertyItem Orientation(byte value)
    {
        var p = (PropertyItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PropertyItem));
        p.Id = 0x0112; p.Type = 3; p.Len = 2; p.Value = new byte[] { value, 0 };
        return p;
    }

    /// <summary>Handyfotos liegen oft quer in der Datei und tragen nur den Vermerk, wie sie zu drehen sind.</summary>
    [Fact]
    public void Photo_IsTurnedUpright_AndMadeSmaller()
    {
        using (var src = new Bitmap(3000, 600, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(src)) { g.Clear(Color.White); g.FillRectangle(Brushes.Red, 0, 0, 600, 600); }
            src.SetPropertyItem(Orientation(6));                            // 90° im Uhrzeigersinn: links wird oben
            src.Save(Temp("foto.jpg"), ImageFormat.Jpeg);
        }
        using var b = ImageInput.Load(Temp("foto.jpg"));
        Assert.Equal(new Size(512, ImageInput.MaxPhotoSide), b.Size);
        Assert.True(b.GetPixel(256, 200) is { R: > 200, G: < 60 });
        Assert.True(b.GetPixel(256, 2400) is { R: > 200, G: > 200 });
    }

    [Fact]
    public void Screenshot_StaysAsItIs_TransparencyBecomesWhite()
    {
        using (var src = new Bitmap(3840, 100, PixelFormat.Format32bppArgb))
        {
            src.SetResolution(144, 144);
            for (int x = 0; x < 100; x++) src.SetPixel(x, 50, Color.Blue);
            src.Save(Temp("schirm.png"), ImageFormat.Png);
        }
        using var b = ImageInput.Load(Temp("schirm.png"));
        Assert.Equal(new Size(3840, 100), b.Size);
        Assert.Equal(Color.Blue.ToArgb(), b.GetPixel(99, 50).ToArgb());
        Assert.Equal(Color.White.ToArgb(), b.GetPixel(100, 50).ToArgb());
        Assert.Equal(Color.White.ToArgb(), b.GetPixel(3839, 99).ToArgb());
        // die Datei ist danach wieder frei
        File.Delete(Temp("schirm.png"));
    }

    [Theory]
    [InlineData("a.PNG", true)]
    [InlineData("b.jpeg", true)]
    [InlineData("c.pdf", false)]
    [InlineData("ohne", false)]
    public void ImageFiles_AreRecognisedByExtension(string name, bool image) => Assert.Equal(image, ImageInput.IsImage(name));
}
