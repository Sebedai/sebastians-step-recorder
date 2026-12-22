using System.Text;
using System.Text.RegularExpressions;

namespace StepRecorder.Data;

/// <summary>
/// Lizenztexte, die in der EXE stecken: Sie wird als einzelne Datei weitergegeben, ohne Installation und ohne Begleitdateien,
/// und trägt die Texte deshalb selbst bei sich. Quelle sind <c>LICENSE</c> und <c>THIRD-PARTY-NOTICES.md</c> im Projektordner.
/// </summary>
public static class Notices
{
    /// <summary>Lizenz dieses Programms im Wortlaut.</summary>
    public static string License => Read("LICENSE");

    /// <summary>Bestandteile Dritter mit ihren Lizenztexten, als reiner Text.</summary>
    public static string ThirdParty => Plain(Read("THIRD-PARTY-NOTICES.md"));

    static string Read(string name)
    {
        using var r = new StreamReader(typeof(Notices).Assembly.GetManifestResourceStream(name)!);
        return r.ReadToEnd().Replace("\r\n", "\n").Trim();
    }

    /// <summary>Markdown als reiner Text: Überschriften unterstrichen, Absätze in einer Zeile, Lizenztexte (Codeblöcke) unverändert.</summary>
    static string Plain(string md)
    {
        var sb = new StringBuilder();
        bool code = false, paragraph = false;
        foreach (var line in md.Split('\n'))
        {
            if (line.StartsWith("```")) { code = !code; continue; }
            if (code) { sb.Append(line).Append('\n'); continue; }
            string text = Regex.Replace(line, @"\[([^\]]+)\]\(([^)]+)\)", "$1 ($2)").Replace("`", "");
            bool heading = text.StartsWith('#');
            if (paragraph && text.Length > 0 && !heading && !text.StartsWith("- ")) sb.Length--;   // gehört noch zum Absatz darüber
            paragraph = text.Length > 0 && !heading;
            if (heading) { string t = text.TrimStart('#', ' '); text = t + "\n" + new string(text.StartsWith("##") ? '-' : '=', t.Length); }
            else if (paragraph && sb.Length > 0 && sb[^1] != '\n') text = " " + text;
            sb.Append(text).Append('\n');
        }
        return sb.ToString().Trim();
    }
}
