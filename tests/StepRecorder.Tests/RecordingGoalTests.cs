using System.Text.Json.Nodes;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.ReadLayer;

namespace StepRecorder.Tests;

/// <summary>Ziel-Angaben nachträglich ändern (04 §13.12) und die Angaben im Fenster „Über diese Aufnahme“.</summary>
[Collection("Loc")]
public class RecordingGoalTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "steprec-goal-" + Guid.NewGuid().ToString("N")[..8]);
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    static JsonObject Recorded() => new() { ["description"] = "Rechnung speichern", ["expected"] = "Die PDF liegt im Ordner" };

    /// <summary>Aufnahme mit Ziel im Manifest.</summary>
    string Create(JsonObject? goal)
    {
        string folder = SyntheticSession.Create(Path.Combine(_root, Guid.NewGuid().ToString("N")[..6]));
        string path = Path.Combine(folder, "manifest.json");
        var m = (JsonObject)JsonNode.Parse(File.ReadAllText(path))!;
        m["goal"] = goal;
        File.WriteAllText(path, m.ToJsonString());
        return folder;
    }

    [Fact]
    public void SetGoal_OverlaysOnlyWhatDiffers()
    {
        var recorded = Recorded();
        var e = new JsonObject();
        SessionEdits.SetGoal(e, recorded, "description", "Rechnung speichern");
        Assert.False(e.ContainsKey("goal"));                       // nichts geändert, nichts gespeichert

        SessionEdits.SetGoal(e, recorded, "expected", "  Die E-Mail ist gesendet ");
        Assert.Equal("Die E-Mail ist gesendet", e.Obj("goal").Str("expected"));
        Assert.False(e.Obj("goal")!.ContainsKey("description"));
        Assert.Equal("user", e.Obj("goal").Str("by"));
        Assert.NotNull(e.Obj("goal").Str("atUtc"));

        SessionEdits.SetGoal(e, recorded, "description", "");      // Angabe der Aufnahme aus allen Ausgaben nehmen
        Assert.Equal("", e.Obj("goal").Str("description"));
        SessionEdits.SetGoal(e, recorded, "reference", "");        // gab es nie: kein leeres Feld
        Assert.False(e.Obj("goal")!.ContainsKey("reference"));

        SessionEdits.SetGoal(e, recorded, "description", "Rechnung speichern");
        SessionEdits.SetGoal(e, recorded, "expected", "Die PDF liegt im Ordner");
        Assert.False(e.ContainsKey("goal"));                       // wieder wie aufgenommen
        Assert.Throws<ArgumentException>(() => SessionEdits.SetGoal(e, recorded, "statedBy", "x"));
    }

    [Fact]
    public void SetGoal_ChangedTextMustBeReviewedAgain()
    {
        var e = new JsonObject { ["review"] = new JsonObject { ["inputs"] = new JsonArray(
            new JsonObject { ["key"] = "goal:reference", ["status"] = "ok" }, new JsonObject { ["key"] = "goal:expected", ["status"] = "ok" }, new JsonObject { ["seq"] = 7, ["status"] = "ok" }) } };
        SessionEdits.SetGoal(e, null, "reference", "Ticket 4712");
        Assert.Equal(new[] { "goal:expected", null }, e.Obj("review").Arr("inputs")!.Select(x => x.Str("key")));
    }

    [Theory]
    [InlineData("md")]
    [InlineData("html")]
    [InlineData("bugreport")]
    public void ChangedGoal_IsInTheOutput(string format)
    {
        string folder = Create(Recorded());
        using var v = SessionView.Open(folder, headless: true, lang: "de");
        SessionEdits.SetGoal(v.Edits, v.Session.Manifest.Obj("goal"), "description", "Mahnung verschicken");
        SessionEdits.SetGoal(v.Edits, v.Session.Manifest.Obj("goal"), "reference", "Ticket 4712");
        v.Rebuild();
        string text = File.ReadAllText(GuideExport.Export(v, new GuideOptions { Format = format, Language = "de", OutPath = Path.Combine(_root, "out-" + format, "a." + (format == "html" ? "html" : "md")) }).Path);
        Assert.Contains("Mahnung verschicken", text);
        Assert.DoesNotContain("Rechnung speichern", text);
        Assert.Contains("Die PDF liegt im Ordner", text);
        // Der Bezug hilft beim Fehlerbericht; in der Anleitung stört er
        Assert.Equal(format == "bugreport", text.Contains("Bezug: Ticket 4712"));
    }

    [Fact]
    public void Programs_AreReadable_AndNumberBeforeNamesTheStep()
    {
        string folder = DemoRecording.Create(Path.Combine(_root, "demo"), pauseSeconds: 190);
        using var v = SessionView.Open(folder, headless: true, lang: "de");
        var programs = ChapterSuggest.Programs(v);
        Assert.Equal(2, programs.Count);
        Assert.Equal("Personalportal", programs[0]);
        Assert.DoesNotContain(programs, p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        var pause = v.All.Single(s => s.Kind == "gap");
        Assert.Equal("2", v.NumberBefore(pause));
        Assert.Null(v.NumberBefore(v.All[0]));
        Assert.InRange(pause.TTo - pause.TFrom, 189_000_000, 191_000_000);
    }
}
