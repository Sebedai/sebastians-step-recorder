using System.Globalization;
using StepRecorder.Settings;

namespace StepRecorder.ReadLayer;

/// <summary>Zeitliche Gliederung einer Liste: „Heute“, „Gestern“, „Diese Woche“, danach Monate – mit Jahr, sobald es nicht das laufende ist.</summary>
public static class DateGroups
{
    /// <param name="local">Zeitpunkt in Ortszeit; <see cref="DateTime.MinValue"/> = unbekannt.</param>
    public static string Name(DateTime local, DateTime now)
    {
        if (local <= DateTime.MinValue.AddDays(2)) return Loc.L("Ohne Datum", "No date");
        var day = local.Date; var today = now.Date;
        if (day >= today) return Loc.L("Heute", "Today");
        if (day == today.AddDays(-1)) return Loc.L("Gestern", "Yesterday");
        // Woche beginnt am Montag
        if (day >= today.AddDays(-(((int)today.DayOfWeek + 6) % 7))) return Loc.L("Diese Woche", "This week");
        if (day.Year == today.Year && day.Month == today.Month) return Loc.L("Dieser Monat", "This month");
        return day.ToString(day.Year == today.Year ? "MMMM" : "MMMM yyyy", CultureInfo.GetCultureInfo(Loc.IsGerman ? "de-DE" : "en-GB"));
    }
}
