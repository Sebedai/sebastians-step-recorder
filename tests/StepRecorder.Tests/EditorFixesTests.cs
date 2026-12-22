using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StepRecorder.Data;
using StepRecorder.ReadLayer;
using StepRecorder.Text;

namespace StepRecorder.Tests;

/// <summary>Behobene Mängel aus der Durchsicht für 0.16: Bildauflösung, Suchen und Ersetzen, Teilen formatierter Texte, eindeutige Kennungen.</summary>
[Collection("Loc")]
public class EditorFixesTests : IDisposable
{
    readonly string _folder = SyntheticSession.Create();
    public void Dispose() { try { Directory.Delete(_folder, true); } catch { } }

    /// <summary>
    /// Ein Bild trägt die Auflösung des Bildschirms, auf dem es entstand. Auf einem anderen Rechner darf das weder vergrößern noch abschneiden:
    /// der rote Rand rechts unten muss nach dem Laden an derselben Stelle stehen.
    /// </summary>
    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    [InlineData(72)]
    [InlineData(192)]
    public void Frame_IsRestoredPixelByPixel_WhateverResolutionTheFileStates(int dpi)
    {
        using var src = new Bitmap(120, 80, PixelFormat.Format24bppRgb);
        src.SetResolution(dpi, dpi);
        for (int y = 0; y < 80; y++) for (int x = 0; x < 120; x++) src.SetPixel(x, y, x >= 110 && y >= 70 ? Color.Red : Color.FromArgb(x, y, 40));
        using var copy = FrameBlobs.CopyPixels(src, PixelFormat.Format32bppRgb);
        for (int y = 0; y < 80; y += 3) for (int x = 0; x < 120; x += 3) Assert.Equal(src.GetPixel(x, y).ToArgb(), copy.GetPixel(x, y).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), copy.GetPixel(119, 79).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), copy.GetPixel(110, 70).ToArgb());
        // über die Aufnahme: Bilddatei mit fremder Auflösung
        using var ms = new MemoryStream(); src.Save(ms, ImageFormat.Png);
        string blob;
        using (var s = Session.Open(_folder)) blob = s.Frame("f000002")!.Obj("store").Str("blob")![7..];
        File.WriteAllBytes(Path.Combine(_folder, "frames", blob[..2], blob + ".png"), ms.ToArray());
        using var s2 = Session.Open(_folder);
        var b = s2.RestoreFrame("f000002")!;
        Assert.Equal(new Size(120, 80), b.Size);
        Assert.Equal(Color.Red.ToArgb(), b.GetPixel(119, 79).ToArgb());
        Assert.Equal(src.GetPixel(60, 40).ToArgb(), b.GetPixel(60, 40).ToArgb());
    }

    static JsonObject Text(string title, string body, bool rich = false)
    {
        var o = new JsonObject { ["title"] = title, ["body"] = body };
        if (rich) o["fmt"] = 1;
        return o;
    }

    [Fact]
    public void Replace_KeepsFormattingAndLinkTargets()
    {
        using var v = SessionView.Open(_folder, headless: true, lang: "de");
        var st = v.GuideSteps().First(s => s.Kind == "click");
        v.Edits["steps"] = new JsonArray(new JsonObject { ["anchor"] = st.Anchor, ["text"] = new JsonObject { ["de"] = Text("Datei öffnen", "Öffnen Sie die **Datei** mit [[Strg+O]] ([Datei-Hilfe](https://example.org/Datei)).", true) } });
        v.Rebuild();
        int n = TextReplacer.Apply(v.Edits, v, new Regex("Datei"), "Akte", TextReplacer.Scope.Steps);
        v.Rebuild();
        var after = v.All.First(s => s.Anchor == st.Anchor);
        Assert.Equal("Akte öffnen", after.AuthorTitle);
        Assert.NotNull(after.BodyRich);
        Assert.Equal("Öffnen Sie die **Akte** mit [[Strg+O]] ([Akte-Hilfe](https://example.org/Datei)).", after.BodyRich!.Doc.ToMarkup());
        Assert.True(n >= 3);
    }

    [Fact]
    public void Replace_CountEqualsReplacements_AndDollarStaysLiteral()
    {
        using var v = SessionView.Open(_folder, headless: true, lang: "de");
        var copy = (JsonObject)v.Edits.DeepClone();
        int counted = TextReplacer.Apply(copy, v, new Regex("Datei"), "$0$&", TextReplacer.Scope.All);
        int replaced = TextReplacer.Apply(v.Edits, v, new Regex("Datei"), "$0$&", TextReplacer.Scope.All);
        Assert.True(counted > 0);
        Assert.Equal(counted, replaced);
        v.Rebuild();
        Assert.Contains(v.All, s => (s.AuthorTitle ?? "").Contains("$0$&"));
    }

    [Fact]
    public void Replace_InEnglishView_LeavesGermanNoteAlone()
    {
        using var v = SessionView.Open(_folder, headless: true, lang: "en");
        var st = v.GuideSteps().First(s => s.Kind == "click");
        v.Edits["comments"] = new JsonArray(
            new JsonObject { ["id"] = "uc1", ["anchor"] = st.Anchor, ["kind"] = "tip", ["text"] = "Test auf Deutsch", ["i18n"] = new JsonObject { ["en"] = new JsonObject { ["text"] = "Test in *English*", ["fmt"] = 1 } } },
            new JsonObject { ["id"] = "uc2", ["anchor"] = st.Anchor, ["kind"] = "tip", ["text"] = "Test ohne Übersetzung" });
        Assert.Equal(2, TextReplacer.Apply(v.Edits, v, new Regex("Test"), "Check", TextReplacer.Scope.Notes));
        var c = v.Edits.Arr("comments")!;
        Assert.Equal("Test auf Deutsch", c[0].Str("text"));
        Assert.Equal("Check in *English*", c[0].Obj("i18n")!.Obj("en").Str("text"));
        Assert.Equal("Check ohne Übersetzung", c[1].Str("text"));   // ohne eigenen Text zeigt die Ansicht den Grundtext
    }

    [Fact]
    public void Split_KeepsFormattingInBothHalves()
    {
        var (a, b) = StepSplit.SplitRich(RichDoc.Parse("Öffnen Sie **Datei**. Wählen Sie [[ui:Speichern]] aus."));
        Assert.Equal("Öffnen Sie **Datei**.", a);
        Assert.Equal("Wählen Sie [[ui:Speichern]] aus.", b);
        Assert.Equal(("1. eins\n2. zwei", "3. drei"), StepSplit.SplitRich(RichDoc.Parse("1. eins\n2. zwei\n3. drei")));
        Assert.Equal(("**Oben**", "Unten"), StepSplit.SplitRich(RichDoc.Parse("**Oben**\n\nUnten")));
        Assert.Equal(("Kein Satzende", ""), StepSplit.SplitRich(RichDoc.Parse("Kein Satzende")));

        using var v = SessionView.Open(_folder, headless: true, lang: "de");
        var st = v.GuideSteps().First(s => s.Kind == "type");
        long anchor = StepSplit.Split(v.Edits, StepSplit.Shown(v), st, "de", "Eins", a, "Zwei", b, true, true);
        v.Rebuild();
        Assert.Equal(a, v.All.First(s => s.Anchor == st.Anchor).BodyRich!.Doc.ToMarkup());
        Assert.Equal(b, v.GuideSteps().Single(s => s.Anchor == anchor).BodyRich!.Doc.ToMarkup());
    }

    [Fact]
    public void Append_GivesEveryEntryItsOwnId()
    {
        var e = new JsonObject { ["comments"] = new JsonArray(new JsonObject { ["id"] = "uc4" }, new JsonObject { ["id"] = "rc9" }) };
        SessionEdits.Append(e, "comments", "uc", Enumerable.Range(0, 3).Select(i => new JsonObject { ["id"] = "", ["n"] = i }));
        Assert.Equal(new[] { "uc4", "rc9", "uc5", "uc6", "uc7" }, e.Arr("comments")!.Select(x => x.Str("id")));
        SessionEdits.Append(e, "redactions", "r", new[] { new JsonObject(), new JsonObject() });
        Assert.Equal(new[] { "r1", "r2" }, e.Arr("redactions")!.Select(x => x.Str("id")));
    }

    /// <summary>Exportierte Bilder dürfen nicht verraten, mit welcher Bildschirmskalierung exportiert wurde (sonst wären sie nicht wiederholbar).</summary>
    [Fact]
    public void ExportedImage_IsTheSame_OnEveryDisplayScale()
    {
        using var a = new Bitmap(40, 30, PixelFormat.Format24bppRgb); using var b = new Bitmap(40, 30, PixelFormat.Format24bppRgb);
        a.SetResolution(96, 96); b.SetResolution(144, 144);
        Assert.Equal(StepRecorder.Export.StepImages.Png(a), StepRecorder.Export.StepImages.Png(b));
        Assert.Equal(StepRecorder.Export.StepImages.Jpeg(a), StepRecorder.Export.StepImages.Jpeg(b));
    }
}
