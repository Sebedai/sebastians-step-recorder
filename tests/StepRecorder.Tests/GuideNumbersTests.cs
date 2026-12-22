using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StepRecorder.Data;
using StepRecorder.Export;
using StepRecorder.Mcp;
using StepRecorder.ReadLayer;

namespace StepRecorder.Tests;

/// <summary>
/// Schrittnummern und -namen, wie der Leser sie sieht, und Unterbrechungen der Aufnahme, die in keiner Anleitung stehen (09 §4.1).
/// Die künstliche Aufnahme: Klick, Eingabe, Strg+1, Pause, Marker „So soll es sein“.
/// </summary>
[Collection("Loc")]
public class GuideNumbersTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "steprec-numbers-" + Guid.NewGuid().ToString("N")[..8]);
    readonly string _folder;
    public GuideNumbersTests() => _folder = SyntheticSession.Create(Path.Combine(_root, "a"), withHotkey: true);
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    static List<ViewStep> Guide(SessionView v) => v.GuideSteps().Where(s => s.Kind != "move").ToList();
    static ViewStep Pause(SessionView v) => v.All.Single(s => s.Kind == "gap");

    SessionView Open(Action<JsonObject, List<ViewStep>>? edit = null, string numbering = "chapter")
    {
        var v = SessionView.Open(_folder, headless: true);
        v.Edits["guide"] = new JsonObject { ["doc"] = new JsonObject { ["numbering"] = numbering } };
        edit?.Invoke(v.Edits, Guide(v));
        v.Rebuild();
        return v;
    }

    static JsonObject Step(ViewStep s, params (string key, JsonNode? value)[] set)
    {
        var o = new JsonObject { ["anchor"] = s.Anchor };
        foreach (var (k, x) in set) o[k] = x;
        return o;
    }

    static ViewStep Again(SessionView v, ViewStep s) => v.All.Concat(v.Manual).Single(x => x.Anchor == s.Anchor);

    // ---------------- Unterbrechungen ----------------

    [Fact]
    public void Pause_IsNotInTheGuide_ButStaysInTheRecording()
    {
        using var v = Open();
        var pause = Pause(v);
        Assert.True(SessionView.IsBreak(pause));
        Assert.True(SessionView.IsIntendedBreak(pause));
        foreach (var importance in new[] { "primary", "secondary", "all" })
            Assert.DoesNotContain(v.GuideSteps(importance), s => s.Kind == "gap");
        Assert.Contains(v.Effective(importance: "all"), s => s.Anchor == pause.Anchor);   // KI-Paket, MCP, Schrittliste
        Assert.Null(v.GuideNumber(pause));
        Assert.Null(v.PrintedNumber(pause));
        Assert.Equal("Pause", v.StepName(pause));
        // die Nummern laufen ohne sie durch
        var guide = Guide(v);
        Assert.Equal(4, guide.Count);
        Assert.Equal(new[] { "1", "2", "3", "4" }, guide.Select(v.GuideNumber));
        Assert.Equal(4, v.GuideStepCount);
        Assert.True(guide[^1].Number > 4);                                   // die Aufnahmenummer zählt die Pause weiter mit
    }

    [Theory]
    [InlineData("removedByAuthor", true)] [InlineData("secureDesktop", true)] [InlineData("elevatedWindow", true)]
    [InlineData("privacyMode", false)] [InlineData("sessionLocked", false)] [InlineData("crash", false)] [InlineData("diskFull", false)]
    public void Gap_IsInTheGuide_OnlyIfTheReaderMustKnow(string cause, bool shown)
    {
        using var v = Open();
        var gap = Pause(v);
        gap.Json["input"]!["cause"] = cause;
        Assert.Equal(shown, SessionView.GapInGuide(gap));
        Assert.Equal(shown, v.GuideSteps().Any(s => s.Kind == "gap"));
        Assert.Equal(cause is "privacyMode" or "sessionLocked", SessionView.IsIntendedBreak(gap));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Pause_TheAuthorWroteAbout_IsAStep(bool asNote)
    {
        using var v = Open((e, _) => { });
        long anchor = Pause(v).Anchor;
        if (asNote) SessionEdits.Append(v.Edits, "comments", "uc", new[] { new JsonObject { ["anchor"] = anchor, ["text"] = "Warten Sie auf die E-Mail.", ["by"] = "user" } });
        else StepSplit.SetText(v.Edits, anchor, "de", "Kurz warten", "Bis die E-Mail da ist.");
        v.Rebuild();
        Assert.False(SessionView.IsBreak(Pause(v)));
        Assert.Equal(5, v.GuideStepCount);
        Assert.Equal("Schritt 4", v.StepName(Pause(v)));
        Assert.Equal("Schritt 5", v.StepName(Guide(v)[^1]));
    }

    // ---------------- Nummern und Namen ----------------

    [Fact]
    public void Numbers_FollowChaptersOwnStepsAndHidden()
    {
        ViewStep click = null!, type = null!, key = null!, marker = null!;
        using var v = Open((e, s) =>
        {
            (click, type, key, marker) = (s[0], s[1], s[2], s[3]);
            e["steps"] = new JsonArray(
                Step(click, ("chapter", new JsonObject { ["title"] = "Öffnen" })), Step(type, ("chapter", new JsonObject { ["title"] = "Speichern" })),
                Step(key, ("hidden", true)));
            e["inserted"] = new JsonArray(
                new JsonObject { ["anchor"] = -1, ["after"] = type.Anchor, ["type"] = "step", ["title"] = "Eigener Schritt" },
                new JsonObject { ["anchor"] = -2, ["after"] = type.Anchor, ["type"] = "text", ["title"] = "Zwischentext" });
        });
        Assert.Equal("1.1", v.GuideNumber(Again(v, click)));
        Assert.Equal("Schritt 2.1", v.StepName(Again(v, type)));
        Assert.Equal("Schritt 2.2", v.StepName(v.Manual.Single(m => m.Anchor == -1)));
        Assert.Equal("Textabschnitt", v.StepName(v.Manual.Single(m => m.Anchor == -2)));
        Assert.Equal("", v.GuideNumber(v.Manual.Single(m => m.Anchor == -2)));
        Assert.Equal("Ausgeblendeter Schritt", v.StepName(Again(v, key)));
        Assert.Equal("2.3", v.PrintedNumber(Again(v, marker)));
        Assert.Equal(4, v.GuideStepCount);                                   // der Textabschnitt ist kein Schritt
        // dieselben Nummern stehen in der Ausgabe
        var md = File.ReadAllText(GuideExport.Export(v, new GuideOptions { Format = "md", OutPath = Path.Combine(_root, "o", "g.md") }).Path!);
        Assert.Contains("Umfang: **4 Schritte · 2 Kapitel**", md);
    }

    [Fact]
    public void Numbers_SecondaryAndMerged()
    {
        ViewStep click = null!, type = null!, key = null!, marker = null!;
        using var v = Open((e, s) =>
        {
            (click, type, key, marker) = (s[0], s[1], s[2], s[3]);
            e["merges"] = new JsonArray(new JsonObject { ["id"] = "mg1", ["anchors"] = new JsonArray(type.Anchor, key.Anchor) });
            e["steps"] = new JsonArray(Step(marker, ("importance", "secondary")));
        });
        Assert.Equal("Schritt 1", v.StepName(Again(v, click)));
        Assert.Equal("Schritt 2", v.StepName(Again(v, type)));
        Assert.Null(v.GuideNumber(Again(v, key)));
        Assert.Equal("Teil von Schritt 2", v.StepName(Again(v, key)));
        Assert.Equal("Nebenschritt", v.StepName(Again(v, marker)));
        Assert.Equal(2, v.GuideStepCount);
    }

    [Fact]
    public void Numbers_GuideWithoutNumbers_StillCountsInTheEditor()
    {
        using var v = Open(numbering: "none");
        var second = Guide(v)[1];
        Assert.Equal("", v.PrintedNumber(second));
        Assert.Equal("2", v.GuideNumber(second));
        Assert.Equal("Schritt 2", v.StepName(second));
        Assert.Equal(4, v.GuideStepCount);
        Assert.StartsWith("**", GuideExport.StepMarkdown(v, second));        // im kopierten Text steht keine Nummer, die es dort nicht gibt
    }

    [Fact]
    public void Numbers_AreRecountedAfterChanges()
    {
        using var v = Open();
        var last = Guide(v)[^1];
        Assert.Equal("4", v.GuideNumber(last));
        v.Edits["steps"] = new JsonArray(Step(Guide(v)[0], ("hidden", true)));
        v.Rebuild();
        Assert.Equal("3", v.GuideNumber(Again(v, last)));
        int from = Guide(v)[1].Number;
        v.Range = (from, last.Number);                                       // nur ein Bereich: die Zählung beginnt dort
        Assert.Equal("1", v.GuideNumber(Guide(v)[0]));
        Assert.Equal(2, v.GuideStepCount);
        v.Range = null;
        Assert.Equal(3, v.GuideStepCount);
    }

    [Fact]
    public void StepMarkdown_NumbersOnlyWhatTheGuideNumbers()
    {
        ViewStep key = null!;
        using var v = Open((e, s) => { key = s[2]; e["steps"] = new JsonArray(Step(s[2], ("hidden", true))); });
        Assert.StartsWith("**", GuideExport.StepMarkdown(v, Again(v, key)));
        Assert.StartsWith("3. **", GuideExport.StepMarkdown(v, Guide(v)[^1]));
    }

    // ---------------- Prüfung ----------------

    [Fact]
    public void Quality_GapSaysAfterWhichStep_AndStandsInItsPlace()
    {
        using var v = Open();
        var list = QualityCheck.Run(v);
        var gap = list.Single(f => f.Rule == "Q04");
        Assert.Null(gap.GuideNumber);
        Assert.Equal("nach Schritt 3", gap.Where("de"));
        Assert.Equal("after step 3", gap.Where("en"));
        Assert.Contains("nach Schritt 3:", gap.Line("de"));
        Assert.Equal(list.Select(f => f.Place).OrderBy(p => p), list.Select(f => f.Place));
        Assert.All(list.Where(f => f.GuideNumber != null), f => Assert.True(f.GuideNumber <= 3 == f.Place < gap.Place));
    }

    [Fact]
    public void Quality_PauseIsNoIdleTime()
    {
        using var v = Open();
        var guide = Guide(v);
        var pause = Pause(v);
        var (before, after) = (guide[^2], guide[^1]);
        var o = new QualityOptions { LongIdleUs = after.TFrom - pause.TTo + 1 };
        Assert.True(after.TFrom - before.TTo > o.LongIdleUs);                // mit der Pause wäre es zu lang
        Assert.DoesNotContain(QualityCheck.Run(v, o), f => f.Rule == "Q06" && f.Anchor == after.Anchor);
        o.LongIdleUs = after.TFrom - pause.TTo - 1;
        Assert.Contains(QualityCheck.Run(v, o), f => f.Rule == "Q06" && f.Anchor == after.Anchor);
    }

    // ---------------- Listen, Suche, Weitergabe ----------------

    [Fact]
    public void Catalog_CountsLikeTheGuide()
    {
        var first = SessionCatalog.Read(_folder);
        Assert.Null(first.GuideSteps);                                       // noch nicht gezählt
        Assert.Equal(first.PrimarySteps, first.ShownSteps);
        Assert.Equal(4, SessionCatalog.Details(_folder)!.GuideSteps);
        Assert.Equal(4, SessionCatalog.Read(_folder).ShownSteps);
        // Angaben einer früheren Zählweise gelten nicht mehr
        string file = Path.Combine(_folder, "cache", "catalog.json");
        var c = Json.ReadObject(file)!;
        c["stamp"] = c.Str("stamp")!.Replace("|2|", "|"); c["guideSteps"] = 9;
        File.WriteAllText(file, c.ToJsonString());
        Assert.Null(SessionCatalog.Read(_folder).GuideSteps);
        Assert.Equal(4, SessionCatalog.Details(_folder)!.GuideSteps);
    }

    [Fact]
    public void Search_KnowsTheGuideNumber()
    {
        for (int run = 0; run < 2; run++)                                    // beim zweiten Mal aus dem Index
        {
            var entries = SessionSearch.LoadOrBuild(_folder);
            var typed = entries.First(e => e.Text.Contains("notiz.txt"));
            Assert.Equal("2", typed.GuideNumber);
            var marker = entries.First(e => e.Text.Contains("So soll es sein"));
            Assert.Equal("4", marker.GuideNumber);
            Assert.NotEqual("4", marker.Number.ToString());
        }
        Assert.True(SessionSearch.IndexValid(_folder, "de"));
    }

    [Fact]
    public void KiPackageAndMcp_KeepRecordingNumbers_AndNameTheGuideNumber()
    {
        int number;
        using (var v = SessionView.Open(_folder, headless: true))
        {
            var marker = Guide(v)[^1];
            number = marker.Number;
            Assert.NotEqual("4", number.ToString());
            var trace = File.ReadAllText(Path.Combine(KiPackage.Export(v, new KiOptions { OutDir = Path.Combine(_root, "ki") }).Path!, "trace.md"));
            Assert.Contains("- Anleitung: dort Schritt 4\n", trace.Replace("\r\n", "\n"));
        }
        var mcp = new StepRecorderMcp(new McpOptions { Root = _root });
        var server = new McpStdioServer("steprecorder", "test", StepRecorderMcp.Instructions, TextReader.Null, TextWriter.Null, TextWriter.Null);
        mcp.Register(server);
        JsonNode Call(string tool, JsonObject args)
        {
            var r = server.Handle(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call", ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = args } });
            return JsonNode.Parse(r!["result"]!["content"]![0]!["text"]!.GetValue<string>())!["data"]!;
        }
        string id = Call("list_sessions", new JsonObject())["sessions"]![0]!["id"]!.GetValue<string>();
        var steps = Call("get_steps", new JsonObject { ["sessionId"] = id, ["importance"] = "all" })["items"]!.AsArray().Where(s => s!["type"]!.GetValue<string>() == "step").ToList();
        Assert.Equal("4", steps.Single(s => s!["number"]!.GetValue<int>() == number)!["guideNumber"]!.GetValue<string>());
        Assert.All(steps.Where(s => s!["kind"]!.GetValue<string>() == "gap"), s => Assert.Null(s!["guideNumber"]));
    }

    [Fact]
    public void BugReport_RefersToItsOwnNumbers()
    {
        string folder = SyntheticSession.Create(Path.Combine(_root, "crash"), withCrash: true);
        string Report(SessionView v, string name) => File.ReadAllText(GuideExport.Export(v, new GuideOptions { Format = "bugreport", Language = "de", OutPath = Path.Combine(_root, name, "b.md") }).Path!);
        using var v = SessionView.Open(folder, headless: true);
        string text = Report(v, "b1");
        int last = Regex.Matches(text, @"(?m)^(\d+)\. \*\*").Select(m => int.Parse(m.Groups[1].Value)).Max();
        var refs = Regex.Matches(text, @"\(Schritt (\d+), beobachtet\)").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.All(refs, n => Assert.InRange(n, 1, last));
        // stehen die Beobachtungen nicht in den Schritten, nennt der Bericht den Zeitpunkt
        v.Edits["steps"] = new JsonArray(v.All.Where(s => s.Kind == "system").Select(s => (JsonNode)Step(s, ("hidden", true))).ToArray());
        v.Rebuild();
        text = Report(v, "b2");
        Assert.DoesNotMatch(@"\(Schritt \d+, beobachtet\)", text);
        Assert.Matches(@"\(bei \d\d:\d\d:\d\d, beobachtet\)", text);
    }
}
