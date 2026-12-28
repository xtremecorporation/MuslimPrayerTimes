using System;
using Xunit;

namespace PrayerCore.Tests;

/// <summary>
/// Ishraq, Umm al-Qura Hijri conversion, and the two countdown modes
/// (parity additions). Hijri expected values name their sources; the
/// calendar is Umm al-Qura for 1356-1500 AH with a tabular fallback
/// outside that range (see ElevationAndUmmAlQuraTests for the table
/// edges and the cross-check against UmAlQuraCalendar).
/// </summary>
public class ParityAdditionsTests
{
    private static readonly Coordinates Dhaka = new(23.8103, 90.4125);
    private static readonly DateOnly Date = new(2026, 1, 1);
    private static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    // ---- Ishraq -------------------------------------------------------

    [Fact]
    public void Ishraq_DefaultIsSunrisePlus15Minutes()
    {
        // Convention: Ishraq begins once the sun has risen about a spear's
        // height, commonly counted as 15-20 minutes after sunrise
        // (e.g. Jabatan Mufti Wilayah Persekutuan, AL-KAFI #1255: "15
        // minutes after syuruk"). The parity notes confirm the optional
        // panel row but not the macOS app's exact rule, so 15 is a
        // documented default option, not a verified constant.
        PrayerDayTimes times = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.Equal(times.Sunrise.AddMinutes(15), times.Ishraq);
    }

    [Fact]
    public void Ishraq_MinutesAreConfigurable()
    {
        var options = PrayerCalculationOptions.BangladeshDefault with
        {
            IshraqMinutesAfterSunrise = 20,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(Dhaka, Date, Offset, options);

        Assert.Equal(times.Sunrise.AddMinutes(20), times.Ishraq);
        Assert.Throws<ArgumentOutOfRangeException>(() => PrayerCalculator.Calculate(
            Dhaka, Date, Offset,
            PrayerCalculationOptions.BangladeshDefault with
            {
                IshraqMinutesAfterSunrise = 121,
            }));
    }

    // ---- Hijri (Umm al-Qura) ------------------------------------------

    [Fact]
    public void Hijri_1Ramadan1447_Is18February2026()
    {
        // Source: Umm al-Qura calendar listings give 1 Ramadan 1447 =
        // Wednesday 18 February 2026 (ummalquracalendar.org; also
        // Muhammadiyah announcement aligning with Umm al-Qura).
        Assert.Equal(
            new HijriDate(1447, 9, 1),
            HijriCalendar.FromGregorian(new DateOnly(2026, 2, 18)));
        Assert.Equal(
            new DateOnly(2026, 2, 18),
            HijriCalendar.ToGregorian(new HijriDate(1447, 9, 1)));
    }

    [Fact]
    public void Hijri_1Shawwal1447_Is20March2026()
    {
        // Source: Umm al-Qura listings give Eid al-Fitr 1447
        // (1 Shawwal) = Friday 20 March 2026, Ramadan 1447 having 30 days
        // (18 Feb - 19 Mar).
        Assert.Equal(
            new HijriDate(1447, 10, 1),
            HijriCalendar.FromGregorian(new DateOnly(2026, 3, 20)));
    }

    [Fact]
    public void Hijri_1Muharram1447_Is26June2025()
    {
        // Umm al-Qura 1 Muharram 1447 was 26 June 2025. (The tabular
        // calendar this replaced gave 27 June — one of the dates where
        // the two differ.) The -2..+2 adjustment still shifts the
        // displayed date for local moon sighting.
        Assert.Equal(
            new HijriDate(1447, 1, 1),
            HijriCalendar.FromGregorian(new DateOnly(2025, 6, 26)));
        Assert.Equal(
            new HijriDate(1447, 1, 2),
            HijriCalendar.FromGregorian(new DateOnly(2025, 6, 27)));
        Assert.Equal(
            new HijriDate(1447, 1, 1),
            HijriCalendar.FromGregorian(new DateOnly(2025, 6, 27), adjustmentDays: -1));
    }

    [Fact]
    public void Hijri_AdjustmentShiftsBothWaysAndRoundTrips()
    {
        var date = new DateOnly(2026, 12, 29);
        HijriDate plain = HijriCalendar.FromGregorian(date);
        // Umm al-Qura value for this date.
        Assert.Equal(new HijriDate(1448, 7, 20), plain);

        Assert.Equal(
            new HijriDate(1448, 7, 21),
            HijriCalendar.FromGregorian(date, adjustmentDays: 1));
        Assert.Equal(
            new HijriDate(1448, 7, 18),
            HijriCalendar.FromGregorian(date, adjustmentDays: -2));

        for (int adjustment = -2; adjustment <= 2; adjustment++)
        {
            HijriDate hijri = HijriCalendar.FromGregorian(date, adjustment);
            Assert.Equal(date, HijriCalendar.ToGregorian(hijri, adjustment));
        }

        Assert.Throws<ArgumentOutOfRangeException>(
            () => HijriCalendar.FromGregorian(date, adjustmentDays: 3));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => HijriCalendar.FromGregorian(date, adjustmentDays: -3));
    }

    [Fact]
    public void Hijri_MonthLengthsAndLeapYears()
    {
        // Umm al-Qura month lengths (published calendar): 1447 has
        // 355 days with the extra day in Jumada al-Ula, not in
        // Dhu al-Hijjah; 1448 also has 355, ending with a 30-day
        // Dhu al-Hijjah. Neither matches the tabular pattern.
        Assert.Equal(30, HijriCalendar.DaysInMonth(1447, 1));  // Muharram
        Assert.Equal(29, HijriCalendar.DaysInMonth(1447, 2));  // Safar
        Assert.Equal(30, HijriCalendar.DaysInMonth(1447, 9));  // Ramadan
        Assert.True(HijriCalendar.IsLeapYear(1447));
        Assert.Equal(355, HijriCalendar.DaysInYear(1447));
        Assert.Equal(29, HijriCalendar.DaysInMonth(1447, 12));
        Assert.True(HijriCalendar.IsLeapYear(1448));
        Assert.Equal(355, HijriCalendar.DaysInYear(1448));
        Assert.Equal(30, HijriCalendar.DaysInMonth(1448, 12));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => HijriCalendar.ToGregorian(new HijriDate(1447, 12, 30)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => HijriCalendar.ToGregorian(new HijriDate(1447, 2, 30)));
    }

    [Fact]
    public void Hijri_RoundTripsAcrossYears()
    {
        var start = new DateOnly(2024, 1, 1);
        for (int i = 0; i < 1500; i += 37)
        {
            DateOnly date = start.AddDays(i);
            Assert.Equal(date, HijriCalendar.ToGregorian(HijriCalendar.FromGregorian(date)));
        }
    }

    // ---- Countdown modes ----------------------------------------------

    [Fact]
    public void Countdown_NextPrayerMode_CountsToNextPrayer()
    {
        PrayerDayTimes today = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        DateTimeOffset now = today.Asr.AddMinutes(-40);

        CountdownResult result = PrayerCalculator.GetCountdown(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault,
            CountdownMode.NextPrayer);

        Assert.Equal(CountdownMode.NextPrayer, result.EffectiveMode);
        Assert.Equal(Prayer.Asr, result.Prayer);
        Assert.Equal(TimeSpan.FromMinutes(40), result.Remaining);
        Assert.Null(result.Elapsed);
        Assert.Equal(today.Asr, result.WaqtEnd);
    }

    [Fact]
    public void Countdown_CurrentWaqtMode_CountsDownWaqtWithElapsed()
    {
        PrayerDayTimes today = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        DateTimeOffset now = today.Asr.AddMinutes(30);

        CountdownResult result = PrayerCalculator.GetCountdown(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault,
            CountdownMode.CurrentWaqt);

        Assert.Equal(CountdownMode.CurrentWaqt, result.EffectiveMode);
        Assert.Equal(Prayer.Asr, result.Prayer);
        Assert.Equal(TimeSpan.FromMinutes(30), result.Elapsed);
        Assert.Equal(today.Maghrib - now, result.Remaining);
        Assert.Equal(today.Asr, result.WaqtStart);
        Assert.Equal(today.Maghrib, result.WaqtEnd);
    }

    [Fact]
    public void Countdown_CurrentWaqtInSunriseGap_FallsBackToNextPrayer()
    {
        // Parity rule: between Sunrise and Dhuhr there is no fard waqt, so
        // current-waqt countdown falls back to next-prayer countdown.
        PrayerDayTimes today = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        DateTimeOffset now = today.Sunrise.AddMinutes(30);

        Assert.Null(PrayerCalculator.GetCurrentWaqt(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault));

        CountdownResult result = PrayerCalculator.GetCountdown(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault,
            CountdownMode.CurrentWaqt);

        Assert.Equal(CountdownMode.CurrentWaqt, result.RequestedMode);
        Assert.Equal(CountdownMode.NextPrayer, result.EffectiveMode);
        Assert.Equal(Prayer.Dhuhr, result.Prayer);
        Assert.Equal(today.Dhuhr - now, result.Remaining);
    }

    [Fact]
    public void CurrentWaqt_BeforeFajr_IsYesterdaysIsha()
    {
        PrayerDayTimes today = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        DateTimeOffset now = today.Fajr.AddMinutes(-60);

        CurrentWaqtResult? current = PrayerCalculator.GetCurrentWaqt(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.NotNull(current);
        Assert.Equal(Prayer.Isha, current!.Prayer);
        Assert.Equal(today.Fajr, current.End);
        Assert.Equal(TimeSpan.FromMinutes(60), current.Remaining);
        Assert.True(current.Elapsed > TimeSpan.Zero);
        Assert.InRange(current.FractionElapsed, 0.0, 1.0);
    }

    [Fact]
    public void CurrentWaqt_FajrWaqtEndsAtSunrise()
    {
        PrayerDayTimes today = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        DateTimeOffset now = today.Fajr.AddMinutes(10);

        CurrentWaqtResult? current = PrayerCalculator.GetCurrentWaqt(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.NotNull(current);
        Assert.Equal(Prayer.Fajr, current!.Prayer);
        Assert.Equal(today.Sunrise, current.End);
        Assert.Equal(TimeSpan.FromMinutes(10), current.Elapsed);
    }

    // ---- Automatic high-latitude + manual editor fields ----------------

    [Fact]
    public void HighLatitudeAutomatic_LondonSummer_UsesOneSeventh()
    {
        // London is above 48 degrees, so Automatic resolves to
        // one-seventh of the night (same result as the explicit rule).
        var london = new Coordinates(51.5074, -0.1278);
        var date = new DateOnly(2026, 6, 21);
        var automatic = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MuslimWorldLeague,
            Madhab = Madhab.Standard,
            HighLatitudeRule = HighLatitudeRule.Automatic,
        };
        var oneSeventh = automatic with { HighLatitudeRule = HighLatitudeRule.OneSeventh };

        PrayerDayTimes a = PrayerCalculator.Calculate(london, date, TimeSpan.FromHours(1), automatic);
        PrayerDayTimes b = PrayerCalculator.Calculate(london, date, TimeSpan.FromHours(1), oneSeventh);

        Assert.Equal(b.Fajr, a.Fajr);
        Assert.Equal(b.Isha, a.Isha);
    }

    [Fact]
    public void ManualMethod_HorizonAngleAndShadowFactor_AreHonoured()
    {
        // Manual editor fields from parity: Sunrise/Maghrib horizon angle
        // and Asr shadow factor. A larger horizon angle moves Sunrise
        // earlier and Maghrib later; shadow factor 2 reproduces Hanafi Asr
        // even with the Standard madhab selected.
        var manual = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Manual,
            Madhab = Madhab.Standard,
            ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0) with
            {
                HorizonAngleDegrees = 1.5,
                AsrShadowFactor = 2.0,
            },
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(Dhaka, Date, Offset, manual);
        PrayerDayTimes karachiHanafi = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.True(times.Sunrise < karachiHanafi.Sunrise);
        Assert.True(times.Maghrib > karachiHanafi.Maghrib);
        Assert.Equal(karachiHanafi.Asr, times.Asr);
    }
}
