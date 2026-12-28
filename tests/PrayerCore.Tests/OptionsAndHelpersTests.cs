using System;
using Xunit;

namespace PrayerCore.Tests;

/// <summary>
/// Behaviour of the options (manual adjustments, precaution, Ramadan
/// interval, manual angles, madhab, high-latitude None) and of the
/// next-prayer/countdown helpers. These are exact-arithmetic tests against
/// the library's own unadjusted result, not published times.
/// </summary>
public class OptionsAndHelpersTests
{
    private static readonly Coordinates Dhaka = new(23.8103, 90.4125);
    private static readonly DateOnly Date = new(2026, 1, 1);
    private static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    private static PrayerDayTimes Baseline() => PrayerCalculator.Calculate(
        Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);

    [Fact]
    public void ManualAdjustments_ShiftOnlyTheirOwnPrayer()
    {
        PrayerDayTimes baseline = Baseline();
        var options = PrayerCalculationOptions.BangladeshDefault with
        {
            ManualAdjustments = new PrayerAdjustments(Fajr: 3, Maghrib: -2, Isha: 5),
        };

        PrayerDayTimes adjusted = PrayerCalculator.Calculate(Dhaka, Date, Offset, options);

        Assert.Equal(baseline.Fajr.AddMinutes(3), adjusted.Fajr);
        Assert.Equal(baseline.Sunrise, adjusted.Sunrise);
        Assert.Equal(baseline.Dhuhr, adjusted.Dhuhr);
        Assert.Equal(baseline.Asr, adjusted.Asr);
        Assert.Equal(baseline.Maghrib.AddMinutes(-2), adjusted.Maghrib);
        Assert.Equal(baseline.Isha.AddMinutes(5), adjusted.Isha);
    }

    [Fact]
    public void PrecautionMinutes_ApplyOnTheSafeSide()
    {
        // Precaution adds minutes to the five prayers and subtracts the same
        // from Sunrise, so the Fajr window is never overstated.
        PrayerDayTimes baseline = Baseline();
        var options = PrayerCalculationOptions.BangladeshDefault with
        {
            PrecautionMinutes = 2,
        };

        PrayerDayTimes adjusted = PrayerCalculator.Calculate(Dhaka, Date, Offset, options);

        Assert.Equal(baseline.Fajr.AddMinutes(2), adjusted.Fajr);
        Assert.Equal(baseline.Sunrise.AddMinutes(-2), adjusted.Sunrise);
        Assert.Equal(baseline.Dhuhr.AddMinutes(2), adjusted.Dhuhr);
        Assert.Equal(baseline.Asr.AddMinutes(2), adjusted.Asr);
        Assert.Equal(baseline.Maghrib.AddMinutes(2), adjusted.Maghrib);
        Assert.Equal(baseline.Isha.AddMinutes(2), adjusted.Isha);
    }

    [Fact]
    public void ManualAdjustmentAndPrecaution_Stack()
    {
        PrayerDayTimes baseline = Baseline();
        var options = PrayerCalculationOptions.BangladeshDefault with
        {
            PrecautionMinutes = 2,
            ManualAdjustments = new PrayerAdjustments(Fajr: 3, Sunrise: 1),
        };

        PrayerDayTimes adjusted = PrayerCalculator.Calculate(Dhaka, Date, Offset, options);

        Assert.Equal(baseline.Fajr.AddMinutes(5), adjusted.Fajr);
        Assert.Equal(baseline.Sunrise.AddMinutes(-1), adjusted.Sunrise);
    }

    [Fact]
    public void UmmAlQura_RamadanFlag_MovesIshaToMaghribPlus120()
    {
        var makkah = new Coordinates(21.4225, 39.8262);
        var normal = new PrayerCalculationOptions
        {
            Method = CalculationMethod.UmmAlQura,
            Madhab = Madhab.Standard,
        };
        var ramadan = normal with { IsRamadan = true };

        PrayerDayTimes normalTimes =
            PrayerCalculator.Calculate(makkah, Date, TimeSpan.FromHours(3), normal);
        PrayerDayTimes ramadanTimes =
            PrayerCalculator.Calculate(makkah, Date, TimeSpan.FromHours(3), ramadan);

        Assert.Equal(TimeSpan.FromMinutes(90), normalTimes.Isha - normalTimes.Maghrib);
        Assert.Equal(TimeSpan.FromMinutes(120), ramadanTimes.Isha - ramadanTimes.Maghrib);
        Assert.Equal(normalTimes.Maghrib, ramadanTimes.Maghrib);
    }

    [Fact]
    public void ManualMethod_CustomAngles_MatchEquivalentNamedMethod()
    {
        // Manual 18/18 must reproduce Karachi 18/18 exactly (neither has
        // built-in minutes), which also proves the manual angles are used.
        var manual = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Manual,
            Madhab = Madhab.Hanafi,
            ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0),
        };

        PrayerDayTimes manualTimes = PrayerCalculator.Calculate(Dhaka, Date, Offset, manual);
        PrayerDayTimes karachiTimes = Baseline();

        foreach ((Prayer prayer, DateTimeOffset time) in karachiTimes.All)
        {
            Assert.Equal(time, manualTimes[prayer]);
        }
    }

    [Fact]
    public void ManualMethod_IshaInterval_IsAnchoredToSunset()
    {
        var manual = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Manual,
            Madhab = Madhab.Standard,
            ManualParameters =
                ManualMethodParameters.FromFajrAngleAndIshaInterval(18.5, 90),
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(Dhaka, Date, Offset, manual);

        Assert.Equal(TimeSpan.FromMinutes(90), times.Isha - times.Maghrib);
    }

    [Fact]
    public void ManualMethod_WithoutParameters_Throws()
    {
        var options = new PrayerCalculationOptions { Method = CalculationMethod.Manual };
        Assert.Throws<ArgumentException>(
            () => PrayerCalculator.Calculate(Dhaka, Date, Offset, options));
    }

    [Fact]
    public void HanafiAsr_IsLaterThanStandardAsr_AndNothingElseChanges()
    {
        var standard = PrayerCalculationOptions.BangladeshDefault with
        {
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes hanafi = Baseline();
        PrayerDayTimes standardTimes =
            PrayerCalculator.Calculate(Dhaka, Date, Offset, standard);

        Assert.True(hanafi.Asr > standardTimes.Asr);
        Assert.Equal(hanafi.Fajr, standardTimes.Fajr);
        Assert.Equal(hanafi.Maghrib, standardTimes.Maghrib);
        Assert.Equal(hanafi.Isha, standardTimes.Isha);
    }

    [Fact]
    public void HighLatitudeNone_WhenAngleNeverReached_Throws()
    {
        // London at midsummer: the sun never reaches 18 degrees below the
        // horizon, so with no estimation rule Fajr/Isha are undefined.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MuslimWorldLeague,
            Madhab = Madhab.Standard,
            HighLatitudeRule = HighLatitudeRule.None,
        };

        Assert.Throws<InvalidOperationException>(() => PrayerCalculator.Calculate(
            new Coordinates(51.5074, -0.1278), new DateOnly(2026, 6, 21),
            TimeSpan.FromHours(1), options));
    }

    [Fact]
    public void MoonsightingCommittee_LondonSummer_ProducesOrderedTimes()
    {
        // No published committee timetable was collected; this asserts the
        // seasonal rule yields a sane, ordered day in the hard season and
        // that the built-in Dhuhr +5 / Maghrib +3 minutes are present
        // relative to a plain 18/18 calculation. Exact seasonal values are
        // not claimed as verified (see README).
        var london = new Coordinates(51.5074, -0.1278);
        var date = new DateOnly(2026, 6, 21);
        var moonsighting = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MoonsightingCommittee,
            Madhab = Madhab.Standard,
        };
        var karachi = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Karachi,
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes times =
            PrayerCalculator.Calculate(london, date, TimeSpan.FromHours(1), moonsighting);
        PrayerDayTimes plain =
            PrayerCalculator.Calculate(london, date, TimeSpan.FromHours(1), karachi);

        Assert.True(times.Fajr < times.Sunrise);
        Assert.True(times.Sunrise < times.Dhuhr);
        Assert.True(times.Dhuhr < times.Asr);
        Assert.True(times.Asr < times.Maghrib);
        Assert.True(times.Maghrib < times.Isha);
        Assert.Equal(plain.Dhuhr.AddMinutes(5), times.Dhuhr);
        Assert.Equal(plain.Maghrib.AddMinutes(3), times.Maghrib);
    }

    [Fact]
    public void AllMethods_ProduceOrderedTimesInDhaka()
    {
        foreach (CalculationMethod method in Enum.GetValues<CalculationMethod>())
        {
            var options = new PrayerCalculationOptions
            {
                Method = method,
                Madhab = Madhab.Hanafi,
                ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0),
            };

            PrayerDayTimes times = PrayerCalculator.Calculate(Dhaka, Date, Offset, options);

            Assert.True(times.Fajr < times.Sunrise, $"{method}: Fajr < Sunrise");
            Assert.True(times.Sunrise < times.Dhuhr, $"{method}: Sunrise < Dhuhr");
            Assert.True(times.Dhuhr < times.Asr, $"{method}: Dhuhr < Asr");
            Assert.True(times.Asr < times.Maghrib, $"{method}: Asr < Maghrib");
            Assert.True(times.Maghrib < times.Isha, $"{method}: Maghrib < Isha");
        }
    }

    [Fact]
    public void NextPrayer_BeforeFajr_IsFajrWithCountdown()
    {
        PrayerDayTimes today = Baseline();
        DateTimeOffset now = today.Fajr.AddMinutes(-30);

        NextPrayerResult next = PrayerCalculator.GetNextPrayer(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.Equal(Prayer.Fajr, next.Prayer);
        Assert.Equal(today.Fajr, next.Time);
        Assert.Equal(TimeSpan.FromMinutes(30), next.Remaining);
        Assert.False(next.IsTomorrow);
    }

    [Fact]
    public void NextPrayer_AfterIsha_IsTomorrowsFajr()
    {
        PrayerDayTimes today = Baseline();
        DateTimeOffset now = today.Isha.AddMinutes(10);

        NextPrayerResult next = PrayerCalculator.GetNextPrayer(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.Equal(Prayer.Fajr, next.Prayer);
        Assert.True(next.IsTomorrow);
        Assert.Equal(Date.AddDays(1), DateOnly.FromDateTime(next.Time.DateTime));
        Assert.Equal(next.Time - now, next.Remaining);
        Assert.True(next.Remaining > TimeSpan.Zero);
    }

    [Fact]
    public void NextPrayer_ExactlyAtPrayerTime_CountsThatPrayerAsCurrent()
    {
        PrayerDayTimes today = Baseline();

        NextPrayerResult next = PrayerCalculator.GetNextPrayer(
            Dhaka, today.Dhuhr, Offset, PrayerCalculationOptions.BangladeshDefault);

        Assert.Equal(Prayer.Asr, next.Prayer);
    }

    [Fact]
    public void NextPrayer_IncludeSunriseFalse_SkipsSunrise()
    {
        PrayerDayTimes today = Baseline();
        DateTimeOffset now = today.Fajr.AddMinutes(5); // next marker is Sunrise

        NextPrayerResult withSunrise = PrayerCalculator.GetNextPrayer(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault,
            includeSunrise: true);
        NextPrayerResult withoutSunrise = PrayerCalculator.GetNextPrayer(
            Dhaka, now, Offset, PrayerCalculationOptions.BangladeshDefault,
            includeSunrise: false);

        Assert.Equal(Prayer.Sunrise, withSunrise.Prayer);
        Assert.Equal(Prayer.Dhuhr, withoutSunrise.Prayer);
    }

    [Fact]
    public void InvalidInputs_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Coordinates(91, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Coordinates(0, 181));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Coordinates(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PrayerCalculator.Calculate(Dhaka, Date, TimeSpan.FromHours(15)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ManualMethodParameters.FromAngles(0, 18));
        Assert.Throws<ArgumentException>(
            () => new ManualMethodParameters(18.0, 18.0, 90));
        Assert.Throws<ArgumentException>(
            () => new ManualMethodParameters(18.0, null, null));
    }

    [Fact]
    public void MethodParameters_TableMatchesDocumentation()
    {
        MethodParameters diyanet = CalculationMethods.GetParameters(CalculationMethod.Diyanet);
        Assert.Equal(18.0, diyanet.FajrAngle);
        Assert.Equal(17.0, diyanet.IshaAngle);
        Assert.Equal(-7, diyanet.MethodAdjustments.Sunrise);
        Assert.Equal(5, diyanet.MethodAdjustments.Dhuhr);
        Assert.Equal(4, diyanet.MethodAdjustments.Asr);
        Assert.Equal(7, diyanet.MethodAdjustments.Maghrib);

        MethodParameters jakim = CalculationMethods.GetParameters(CalculationMethod.Jakim);
        Assert.Equal(17.5, jakim.FajrAngle);
        Assert.Equal(18.0, jakim.IshaAngle);
        Assert.Equal(3, jakim.MethodAdjustments.Dhuhr);
        Assert.Equal(2, jakim.MethodAdjustments.Asr);
        Assert.Equal(2, jakim.MethodAdjustments.Maghrib);
        Assert.Equal(2, jakim.MethodAdjustments.Isha);

        MethodParameters kemenag = CalculationMethods.GetParameters(CalculationMethod.Kemenag);
        Assert.Equal(20.0, kemenag.FajrAngle);
        Assert.Equal(18.0, kemenag.IshaAngle);
        Assert.Equal(2, kemenag.MethodAdjustments.Fajr);
        Assert.Equal(3, kemenag.MethodAdjustments.Dhuhr);
        Assert.Equal(2, kemenag.MethodAdjustments.Asr);
        Assert.Equal(3, kemenag.MethodAdjustments.Maghrib);
        Assert.Equal(2, kemenag.MethodAdjustments.Isha);

        Assert.Equal(90,
            CalculationMethods.GetParameters(CalculationMethod.UmmAlQura).IshaIntervalMinutes);
        Assert.Equal(120,
            CalculationMethods.GetParameters(
                CalculationMethod.UmmAlQura, isRamadan: true).IshaIntervalMinutes);

        Assert.Equal(CalculationMethod.Karachi,
            PrayerCalculationOptions.BangladeshDefault.Method);
        Assert.Equal(Madhab.Hanafi, PrayerCalculationOptions.BangladeshDefault.Madhab);
    }
}
