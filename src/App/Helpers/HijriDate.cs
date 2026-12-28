using System.Globalization;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Helpers;

/// <summary>
/// Hijri (Umm al-Qura) date for the panel, with the parity -2..+2 day adjustment.
/// Month names come from the language pack (hijri.month.1..12), era from hijri.era.
/// </summary>
public static class HijriDate
{
    private static readonly UmAlQuraCalendar Calendar = new();

    public static string Format(DateTimeOffset dateAtLocation, int adjustmentDays, LocalizationService loc)
    {
        try
        {
            var adjusted = dateAtLocation.Date.AddDays(Math.Clamp(adjustmentDays, -2, 2));
            var day = Calendar.GetDayOfMonth(adjusted);
            var month = Calendar.GetMonth(adjusted);
            var year = Calendar.GetYear(adjusted);
            var monthName = loc.Get($"hijri.month.{month}");
            if (monthName.StartsWith("hijri.", StringComparison.Ordinal))
                monthName = month.ToString(CultureInfo.InvariantCulture);
            return $"{day} {monthName} {year} {loc.Get("hijri.era")}";
        }
        catch
        {
            return ""; // outside UmAlQuraCalendar's supported range
        }
    }
}
