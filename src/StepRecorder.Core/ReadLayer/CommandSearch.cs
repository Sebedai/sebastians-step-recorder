using System.Globalization;
using System.Text;

namespace StepRecorder.ReadLayer;

/// <summary>
/// Trefferbewertung der Befehlssuche: Jeder Suchbegriff muss im Namen oder in den Stichwörtern vorkommen. Wer so anfängt wie der Name,
/// steht oben; Umlaute, Akzente und Groß-/Kleinschreibung spielen keine Rolle („schwarzen“ findet „Schwärzen“).
/// </summary>
public static class CommandSearch
{
    /// <summary>Kein Treffer: −1, sonst je kleiner, desto besser (0 = Name beginnt mit der ganzen Eingabe).</summary>
    public static int Score(string? query, string name, string? keywords = null)
    {
        string q = Fold(query ?? "");
        if (q.Length == 0) return 0;
        string n = Fold(name);
        if (n.StartsWith(q, StringComparison.Ordinal)) return 0;
        if (WordStart(n, q)) return 1;
        string k = Fold(keywords ?? "");
        int worst = 2;
        foreach (var t in q.Split(' '))
        {
            int s = WordStart(n, t) ? 2 : WordStart(k, t) ? 3 : n.Contains(t, StringComparison.Ordinal) ? 4 : k.Contains(t, StringComparison.Ordinal) ? 5 : -1;
            if (s < 0) return -1;
            worst = Math.Max(worst, s);
        }
        return worst;
    }

    static bool WordStart(string text, string part)
    {
        for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal))
            if (i == 0 || text[i - 1] == ' ') return true;
        return false;
    }

    /// <summary>Kleinbuchstaben ohne Akzente; alles außer Buchstaben und Ziffern wird zu einem Leerzeichen.</summary>
    internal static string Fold(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Replace("ß", "ss").ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }
        return sb.ToString().TrimEnd();
    }
}
