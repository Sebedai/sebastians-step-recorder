using System.Text.RegularExpressions;
using StepRecorder.Data;

namespace StepRecorder.Tests;

/// <summary>Die EXE wird ohne Begleitdateien weitergegeben: Sie muss die Lizenztexte vollständig selbst enthalten.</summary>
public class NoticesTests
{
    static string Root => DeveloperBasicsTests.FindRepoRoot();
    static string Source(string name) => File.ReadAllText(Path.Combine(Root, name)).Replace("\r\n", "\n").Trim();

    [Fact]
    public void License_IsEmbeddedWordForWord() => Assert.Equal(Source("LICENSE"), Notices.License);

    [Fact]
    public void ThirdParty_IsPlainText_WithEveryLicenseTextUnchanged()
    {
        string text = Notices.ThirdParty;
        Assert.DoesNotContain("`", text);
        Assert.DoesNotContain("](", text);
        Assert.DoesNotMatch("(?m)^#", text);
        var licenses = Regex.Matches(Source("THIRD-PARTY-NOTICES.md"), "(?s)```\n(.*?)\n```").Select(m => m.Groups[1].Value).ToList();
        Assert.True(licenses.Count >= 2);
        Assert.All(licenses, l => Assert.Contains(l, text));
        Assert.Contains("(Mica, Titelleiste) kommen aus der Bibliothek WPF UI (https://github.com/lepoco/wpfui)", text);   // Absatz ohne harte Umbrüche
    }

    [Fact]
    public void ThirdParty_NamesEveryPackageOfTheProgram()
    {
        var packages = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "PackageReference Include=\"([^\"]+)\"").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.NotEmpty(packages);
        Assert.All(packages, p => Assert.Contains(p, Notices.ThirdParty));
    }
}
