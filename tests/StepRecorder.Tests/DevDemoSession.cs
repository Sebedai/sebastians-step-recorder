namespace StepRecorder.Tests;

/// <summary>
/// Nur für die Entwicklung: legt mit STEPRECORDER_DEMO_SESSION=&lt;Ordner&gt; eine Vorführaufnahme an (<see cref="DemoRecording"/>),
/// die man dann für Oberflächen-Schnappschüsse öffnen kann; STEPRECORDER_DEMO_PAUSE=&lt;Sekunden&gt; hält sie zwischendurch an.
/// Ohne die Variable tut der Test nichts.
/// </summary>
public class DevDemoSession
{
    [Fact]
    public void CreateDemoSessionIfRequested()
    {
        var target = Environment.GetEnvironmentVariable("STEPRECORDER_DEMO_SESSION");
        if (string.IsNullOrWhiteSpace(target)) return;
        DemoRecording.Create(target, int.TryParse(Environment.GetEnvironmentVariable("STEPRECORDER_DEMO_PAUSE"), out int pause) ? pause : 0);
        Assert.True(File.Exists(Path.Combine(target, "manifest.json")));
    }
}
