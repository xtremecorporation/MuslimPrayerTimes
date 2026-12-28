using System;
using System.Globalization;
using Xunit;

namespace PrayerCore.Tests;

/// <summary>
/// Elevation (horizon dip), the manual method's horizon angle and Asr
/// shadow factor combined with elevation, and the Umm al-Qura Hijri
/// table (1356-1500 AH) with its tabular fallback outside that range.
/// </summary>
public class ElevationAndUmmAlQuraTests
{
    private static readonly Coordinates Dhaka = new(23.8103, 90.4125);
    private static readonly DateOnly Date = new(2026, 1, 1);
    private static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    // ---- Elevation ------------------------------------------------------

    [Fact]
    public void Elevation_DefaultZero_LeavesTimesUnchanged()
    {
        PrayerDayTimes plain = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        PrayerDayTimes explicitZero = PrayerCalculator.Calculate(
            Dhaka, Date, Offset,
            PrayerCalculationOptions.BangladeshDefault with { ElevationMeters = 0.0 });

        Assert.Equal(plain.All, explicitZero.All);
    }

    [Fact]
    public void HorizonDip_FollowsStandardFormula()
    {
        // 0.0347 degrees per square root of height in metres.
        Assert.Equal(0.0, PrayerCalculator.HorizonDipDegrees(0.0));
        Assert.Equal(0.347, PrayerCalculator.HorizonDipDegrees(100.0), precision: 10);
        Assert.Equal(1.0973, PrayerCalculator.HorizonDipDegrees(1000.0), precision: 4);
        Assert.Equal(-0.694, PrayerCalculator.HorizonDipDegrees(-400.0), precision: 10);
    }

    [Fact]
    public void Elevation1000_MovesSunriseEarlierAndMaghribLaterOnly()
    {
        // Dip at 1000 m is about 1.10 degrees; at Dhaka the sun crosses
        // that in roughly 4-5 minutes, so Sunrise/Maghrib move by a
        // few minutes each way and nothing else moves.
        PrayerDayTimes seaLevel = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        PrayerDayTimes high = PrayerCalculator.Calculate(
            Dhaka, Date, Offset,
            PrayerCalculationOptions.BangladeshDefault with { ElevationMeters = 1000.0 });

        double sunriseShift = (seaLevel.Sunrise - high.Sunrise).TotalMinutes;
        double maghribShift = (high.Maghrib - seaLevel.Maghrib).TotalMinutes;
        Assert.InRange(sunriseShift, 3.0, 7.0);
        Assert.InRange(maghribShift, 3.0, 7.0);

        Assert.Equal(seaLevel.Fajr, high.Fajr);
        Assert.Equal(seaLevel.Dhuhr, high.Dhuhr);
        Assert.Equal(seaLevel.Asr, high.Asr);
        Assert.Equal(seaLevel.Isha, high.Isha);
    }

    [Fact]
    public void ElevationBelowSeaLevel_MovesSunriseLaterAndMaghribEarlier()
    {
        PrayerDayTimes seaLevel = PrayerCalculator.Calculate(
            Dhaka, Date, Offset, PrayerCalculationOptions.BangladeshDefault);
        PrayerDayTimes low = PrayerCalculator.Calculate(
            Dhaka, Date, Offset,
            PrayerCalculationOptions.BangladeshDefault with { ElevationMeters = -400.0 });

        Assert.True(low.Sunrise > seaLevel.Sunrise);
        Assert.True(low.Maghrib < seaLevel.Maghrib);
    }

    [Fact]
    public void Elevation_OutOfRangeThrows()
    {
        foreach (double elevation in new[] { -501.0, 9001.0, double.NaN })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PrayerCalculator.Calculate(
                Dhaka, Date, Offset,
                PrayerCalculationOptions.BangladeshDefault with
                {
                    ElevationMeters = elevation,
                }));
        }
    }

    [Fact]
    public void ManualHorizonPlusElevation_EqualsCombinedDepression()
    {
        // A manual horizon angle of 0.833 + dip(400 m) at sea level must
        // give exactly the sunrise/sunset of horizon 0.833 at 400 m:
        // the two depressions simply add.
        double dip400 = PrayerCalculator.HorizonDipDegrees(400.0);
        var horizonOnly = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Manual,
            Madhab = Madhab.Hanafi,
            ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0) with
            {
                HorizonAngleDegrees = 0.833 + dip400,
            },
        };
        var elevationOnly = horizonOnly with
        {
            ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0),
            ElevationMeters = 400.0,
        };

        PrayerDayTimes a = PrayerCalculator.Calculate(Dhaka, Date, Offset, horizonOnly);
        PrayerDayTimes b = PrayerCalculator.Calculate(Dhaka, Date, Offset, elevationOnly);

        Assert.Equal(a.Sunrise, b.Sunrise);
        Assert.Equal(a.Maghrib, b.Maghrib);
    }

    [Fact]
    public void ManualShadowFactor_FractionalFallsBetweenStandardAndHanafi()
    {
        PrayerDayTimes AsrWith(double? factor) => PrayerCalculator.Calculate(
            Dhaka, Date, Offset, new PrayerCalculationOptions
            {
                Method = CalculationMethod.Manual,
                Madhab = Madhab.Standard,
                ManualParameters = ManualMethodParameters.FromAngles(18.0, 18.0) with
                {
                    AsrShadowFactor = factor,
                },
            });

        Assert.True(AsrWith(1.0).Asr < AsrWith(1.5).Asr);
        Assert.True(AsrWith(1.5).Asr < AsrWith(2.0).Asr);
        // Null factor falls back to the chosen madhab (Standard here).
        Assert.Equal(AsrWith(1.0).Asr, AsrWith(null).Asr);
    }

    // ---- Umm al-Qura Hijri ----------------------------------------------

    [Fact]
    public void Hijri_KnownUmmAlQuraDates()
    {
        // Published Umm al-Qura dates (Saudi calendar listings).
        (DateOnly Gregorian, HijriDate Hijri)[] known =
        {
            (new DateOnly(2024, 3, 11), new HijriDate(1445, 9, 1)),   // 1 Ramadan 1445
            (new DateOnly(2024, 7, 7), new HijriDate(1446, 1, 1)),    // 1 Muharram 1446
            (new DateOnly(2025, 3, 1), new HijriDate(1446, 9, 1)),    // 1 Ramadan 1446
            (new DateOnly(2025, 6, 5), new HijriDate(1446, 12, 9)),   // Day of Arafah 1446
            (new DateOnly(2025, 6, 26), new HijriDate(1447, 1, 1)),   // 1 Muharram 1447
            (new DateOnly(2026, 2, 18), new HijriDate(1447, 9, 1)),   // 1 Ramadan 1447
            (new DateOnly(2026, 3, 20), new HijriDate(1447, 10, 1)),  // 1 Shawwal 1447
            (new DateOnly(2026, 12, 29), new HijriDate(1448, 7, 20)), // 20 Rajab 1448
        };

        foreach ((DateOnly gregorian, HijriDate hijri) in known)
        {
            Assert.Equal(hijri, HijriCalendar.FromGregorian(gregorian));
            Assert.Equal(gregorian, HijriCalendar.ToGregorian(hijri));
        }
    }

    [Fact]
    public void Hijri_MatchesUmAlQuraCalendarAcrossTable()
    {
        // The App panel displays System.Globalization.UmAlQuraCalendar;
        // PrayerCore's table must agree with it everywhere in range.
        var reference = new UmAlQuraCalendar();
        var date = new DateOnly(1937, 3, 13); // 1 Muharram 1356
        var end = new DateOnly(2077, 11, 16);  // 30 Dhu al-Hijjah 1500
        while (date <= end)
        {
            DateTime moment = date.ToDateTime(TimeOnly.MinValue);
            var expected = new HijriDate(
                reference.GetYear(moment),
                reference.GetMonth(moment),
                reference.GetDayOfMonth(moment));
            Assert.Equal(expected, HijriCalendar.FromGregorian(date));
            Assert.Equal(date, HijriCalendar.ToGregorian(expected));
            date = date.AddDays(29);
        }
    }

    [Fact]
    public void Hijri_TableEdgesAndTabularFallback()
    {
        // Table start/end.
        Assert.Equal(
            new HijriDate(1356, 1, 1),
            HijriCalendar.FromGregorian(new DateOnly(1937, 3, 13)));
        Assert.Equal(
            new DateOnly(1937, 3, 13),
            HijriCalendar.ToGregorian(new HijriDate(1356, 1, 1)));
        Assert.Equal(
            new HijriDate(1500, 12, 30),
            HijriCalendar.FromGregorian(new DateOnly(2077, 11, 16)));
        Assert.Equal(
            new DateOnly(2077, 11, 16),
            HijriCalendar.ToGregorian(new HijriDate(1500, 12, 30)));

        // Just outside the table the tabular calendar takes over and
        // still round-trips exactly.
        foreach (DateOnly date in new[]
                 {
                     new DateOnly(1937, 3, 12),
                     new DateOnly(1900, 1, 1),
                     new DateOnly(2077, 11, 17),
                     new DateOnly(2100, 6, 15),
                 })
        {
            Assert.Equal(date, HijriCalendar.ToGregorian(HijriCalendar.FromGregorian(date)));
        }

        // Adjustment works at the edge too.
        Assert.Equal(
            new HijriDate(1356, 1, 1),
            HijriCalendar.FromGregorian(new DateOnly(1937, 3, 12), adjustmentDays: 1));
    }

    [Fact]
    public void Hijri_Ramadan1446Has29Days()
    {
        // Umm al-Qura Ramadan 1446: 1 March - 29 March 2025, so
        // 1 Shawwal 1446 (Eid al-Fitr) was 30 March 2025.
        Assert.Equal(29, HijriCalendar.DaysInMonth(1446, 9));
        Assert.Equal(
            new HijriDate(1446, 10, 1),
            HijriCalendar.FromGregorian(new DateOnly(2025, 3, 30)));
    }
}
