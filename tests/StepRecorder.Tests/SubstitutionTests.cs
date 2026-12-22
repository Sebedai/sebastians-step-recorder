using System.Text.Json.Nodes;
using StepRecorder.Data;
using StepRecorder.ReadLayer;

namespace StepRecorder.Tests;

/// <summary>Verallgemeinern (10, P4 und V8): Ein Wert bleibt nie im Klartext stehen, nur weil die Suche danach zu lange dauert.</summary>
[Collection("Loc")]
public class SubstitutionTests : IDisposable
{
    readonly string _folder = SyntheticSession.Create();
    public void Dispose() { try { Directory.Delete(_folder, true); } catch { } }

    SessionView With(JsonObject match)
    {
        var v = SessionView.Open(_folder, headless: true);
        v.Edits["substitutions"] = new JsonArray(new JsonObject { ["id"] = "s1", ["match"] = match, ["placeholder"] = "Wert" });
        v.Rebuild();
        return v;
    }

    [Fact]
    public void PatternOverTimeLimit_ReplacesTheWholeText()
    {
        // Die Vorausschau erzwingt die normale Engine, und die verrennt sich in der Wiederholung
        using var v = With(new JsonObject { ["pattern"] = @"^(?=a)(a|aa)+$" });
        string text = new string('a', 80) + " Geheim";
        Assert.Equal("{Wert}", v.Clean(text));
        Assert.DoesNotContain("Geheim", v.SealRich("**" + text + "**").Doc.Projection());
        Assert.Equal("Datei speichern", v.Clean("Datei speichern"));   // was das Muster schnell entscheidet, bleibt unberührt
    }

    [Fact]
    public void LiteralValue_IsReplacedAsWholeWord_EvenInVeryLongText()
    {
        using var v = With(new JsonObject { ["literal"] = "mmuster" });
        string clean = v.Clean(string.Concat(Enumerable.Repeat(@"C:\Users\MMuster\Dokumente, mmusterfrau; ", 60_000)));
        Assert.DoesNotContain(@"\mmuster\", clean, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("mmusterfrau", clean);
        Assert.Contains(@"C:\Users\{Wert}\Dokumente", clean);
    }
}
