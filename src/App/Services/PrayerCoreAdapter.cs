using PrayerTimes.App.Models;

// =====================================================================================
//  PrayerCore ADAPTER — the ONLY file in the App that touches PrayerCore.
//
//  PrayerCore (src/PrayerCore, net8.0) API as read from its source on 2026-12-29:
//    namespace PrayerCore;
//    public readonly record struct Coordinates(double Latitude, double Longitude);
//    public enum Prayer { Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha }
//    public enum CalculationMethod { Diyanet, MuslimWorldLeague, Isna, UmmAlQura,
//                                    Egyptian, Karachi, MoonsightingCommittee,
//                                    Jakim, Kemenag, Manual }
//    public enum Madhab { Standard, Hanafi }
//    public enum HighLatitudeRule { None, AngleBased, MiddleOfNight, OneSeventh }
//    public sealed record PrayerCalculationOptions {
//        CalculationMethod Method; Madhab Madhab; HighLatitudeRule HighLatitudeRule;
//        PrayerAdjustments ManualAdjustments; int PrecautionMinutes; bool IsRamadan;
//        ManualMethodParameters? ManualParameters; }
//    public readonly record struct PrayerAdjustments(int Fajr, int Sunrise, int Dhuhr,
//                                                    int Asr, int Maghrib, int Isha);
//    public sealed record ManualMethodParameters {  // via factory methods
//        static FromAngles(double fajrAngle, double ishaAngle);
//        static FromFajrAngleAndIshaInterval(double fajrAngle, int ishaIntervalMinutes); }
//    public sealed record PrayerDayTimes(DateOnly Date, DateTimeOffset Fajr, ... Isha)
//        { DateTimeOffset this[Prayer]; IReadOnlyList<(Prayer, DateTimeOffset)> All; }
//
//  PrayerCalculator (read from source after it landed, signature confirmed):
//    public static class PrayerCalculator {
//        public static PrayerDayTimes Calculate(
//            Coordinates coordinates, DateOnly date, TimeSpan utcOffset,
//            PrayerCalculationOptions? options = null);
//        public static NextPrayerResult GetNextPrayer(
//            Coordinates coordinates, DateTimeOffset now, TimeSpan utcOffset,
//            PrayerCalculationOptions? options = null, bool includeSunrise = true);
//    }
//  Manual-method horizon angle / Asr shadow factor and the location elevation
//  are passed through below (PrayerCore applies horizon + elevation dip to
//  sunrise/sunset and the shadow factor to Asr). Ramadan for the Umm al-Qura
//  method comes from PrayerCore's Umm al-Qura Hijri calendar, with the user's
//  Hijri adjustment applied, matching the panel's displayed date.
// =====================================================================================

namespace PrayerTimes.App.Services;

/// <summary>One day's prayer times in App-side terms.</summary>
public sealed record PrayerDay(DateOnly Date, IReadOnlyDictionary<PrayerName, DateTimeOffset> Times)
{
    public DateTimeOffset this[PrayerName prayer] => Times[prayer];
}

/// <summary>Thin adapter over PrayerCore (see the API contract at the top).</summary>
public static class PrayerCoreAdapter
{
    /// <summary>
    /// Calculates one day. <paramref name="timeZone"/> is the location's timezone; the UTC
    /// offset for that specific date (DST-aware) is what PrayerCore receives.
    /// </summary>
    public static PrayerDay CalculateDay(AppSettings settings, DateOnly date, TimeZoneInfo timeZone)
    {
        var coordinates = new PrayerCore.Coordinates(settings.Latitude, settings.Longitude);
        var utcOffset = timeZone.GetUtcOffset(date.ToDateTime(new TimeOnly(12, 0)));

        var isManual = string.Equals(settings.CalculationMethodId, "Manual", StringComparison.OrdinalIgnoreCase);
        var options = new PrayerCore.PrayerCalculationOptions
        {
            Method = ToCoreMethod(settings.CalculationMethodId),
            Madhab = settings.Madhab == Madhab.Hanafi
                ? PrayerCore.Madhab.Hanafi
                : PrayerCore.Madhab.Standard,
            HighLatitudeRule = ToCore(settings.HighLatitudeRule),
            ManualAdjustments = new PrayerCore.PrayerAdjustments(
                Fajr: settings.AdjustmentFor(PrayerName.Fajr),
                Sunrise: settings.AdjustmentFor(PrayerName.Sunrise),
                Dhuhr: settings.AdjustmentFor(PrayerName.Dhuhr),
                Asr: settings.AdjustmentFor(PrayerName.Asr),
                Maghrib: settings.AdjustmentFor(PrayerName.Maghrib),
                Isha: settings.AdjustmentFor(PrayerName.Isha)),
            PrecautionMinutes = settings.PrecautionMinutes,
            // Umm al-Qura Isha is Maghrib +120 in Ramadan, +90 otherwise;
            // Ramadan follows the displayed (adjustment-applied) Hijri date.
            IsRamadan = PrayerCore.HijriCalendar
                .FromGregorian(date, Math.Clamp(settings.HijriAdjustmentDays, -2, 2))
                .Month == 9,
            ElevationMeters = Sanitize(settings.ElevationMeters, -500.0, 9000.0, 0.0),
            ManualParameters = !isManual
                ? null
                : (settings.ManualIshaIntervalMinutes > 0
                    ? PrayerCore.ManualMethodParameters.FromFajrAngleAndIshaInterval(
                        settings.ManualFajrAngle, settings.ManualIshaIntervalMinutes)
                    : PrayerCore.ManualMethodParameters.FromAngles(
                        settings.ManualFajrAngle, settings.ManualIshaAngle))
                  with
                  {
                      HorizonAngleDegrees =
                          Sanitize(settings.ManualHorizonAngle, 0.0, 5.0, 0.833),
                      AsrShadowFactor =
                          Math.Clamp(settings.ManualAsrShadowFactor, 1, 2),
                  },
        };

        var result = PrayerCore.PrayerCalculator.Calculate(coordinates, date, utcOffset, options);

        var times = new Dictionary<PrayerName, DateTimeOffset>
        {
            [PrayerName.Fajr] = result.Fajr,
            [PrayerName.Sunrise] = result.Sunrise,
            [PrayerName.Dhuhr] = result.Dhuhr,
            [PrayerName.Asr] = result.Asr,
            [PrayerName.Maghrib] = result.Maghrib,
            [PrayerName.Isha] = result.Isha,
        };
        return new PrayerDay(result.Date, times);
    }

    /// <summary>NumberBox fields can hold NaN (empty box); PrayerCore rejects
    /// non-finite values, so fall back to the field's default and clamp.</summary>
    private static double Sanitize(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    private static PrayerCore.HighLatitudeRule ToCore(HighLatitudeRule rule) => rule switch
    {
        HighLatitudeRule.None => PrayerCore.HighLatitudeRule.None,
        HighLatitudeRule.MiddleOfNight => PrayerCore.HighLatitudeRule.MiddleOfNight,
        HighLatitudeRule.OneSeventh => PrayerCore.HighLatitudeRule.OneSeventh,
        HighLatitudeRule.AngleBased => PrayerCore.HighLatitudeRule.AngleBased,
        // Automatic = method's recommended rule; PrayerCore applies Moonsighting's
        // own seasonal rule internally regardless of this value.
        HighLatitudeRule.Automatic => PrayerCore.HighLatitudeRule.AngleBased,
        _ => PrayerCore.HighLatitudeRule.AngleBased,
    };

    /// <summary>Maps a settings/countries.json method id to the PrayerCore enum.
    /// Accepts both the data spelling (ISNA, JAKIM, Moonsighting) and enum spelling.</summary>
    private static PrayerCore.CalculationMethod ToCoreMethod(string? methodId) =>
        (methodId ?? "").Trim().ToLowerInvariant() switch
        {
            "diyanet" => PrayerCore.CalculationMethod.Diyanet,
            "muslimworldleague" or "mwl" => PrayerCore.CalculationMethod.MuslimWorldLeague,
            "isna" => PrayerCore.CalculationMethod.Isna,
            "ummalqura" => PrayerCore.CalculationMethod.UmmAlQura,
            "egyptian" => PrayerCore.CalculationMethod.Egyptian,
            "karachi" => PrayerCore.CalculationMethod.Karachi,
            "moonsighting" or "moonsightingcommittee" => PrayerCore.CalculationMethod.MoonsightingCommittee,
            "jakim" => PrayerCore.CalculationMethod.Jakim,
            "kemenag" => PrayerCore.CalculationMethod.Kemenag,
            "manual" => PrayerCore.CalculationMethod.Manual,
            _ => PrayerCore.CalculationMethod.Karachi,
        };
}
