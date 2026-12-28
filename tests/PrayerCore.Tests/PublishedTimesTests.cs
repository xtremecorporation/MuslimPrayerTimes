using System;
using Xunit;

namespace PrayerCore.Tests;

/// <summary>
/// Calculation checked against published timetables. Every expected value
/// names its source; all use a ±2 minute tolerance (see
/// <see cref="TestHelpers.AssertTimeClose"/>). The same cases are mirrored
/// in verify.py, which prints computed vs published differences.
/// </summary>
public class PublishedTimesTests
{
    private static readonly Coordinates Dhaka = new(23.8103, 90.4125);

    [Fact]
    public void Dhaka_2026_01_01_KarachiHanafi_MatchesPublished()
    {
        // Source: prayertimetable.org, "Dhaka Prayer Timetable 2026"
        // (University of Islamic Sciences, Karachi; Hanafi Asr),
        // Thursday 1 January 2026: 05:20 06:41 12:03 15:47 17:23 18:44.
        // Other Dhaka tables for the same day differ by 1 minute on some
        // times (different city point), hence the ±2 tolerance.
        PrayerDayTimes times = PrayerCalculator.Calculate(
            Dhaka, new DateOnly(2026, 1, 1), TimeSpan.FromHours(6),
            PrayerCalculationOptions.BangladeshDefault);

        TestHelpers.AssertDayClose(
            times, "05:20", "06:41", "12:03", "15:47", "17:23", "18:44");
    }

    [Fact]
    public void Dhaka_2026_06_21_KarachiHanafi_MatchesPublished()
    {
        // Source: prayertimetoday.net, "Prayer Times in Dhaka — June 2026"
        // (Karachi convention, Hanafi Asr, Asia/Dhaka),
        // 21 June 2026: 03:44 05:12 12:00 16:41 18:49 20:16.
        // Note: some other Dhaka tables print Dhuhr a few minutes later
        // (precaution minutes); the astronomical transit is 12:00.
        PrayerDayTimes times = PrayerCalculator.Calculate(
            Dhaka, new DateOnly(2026, 6, 21), TimeSpan.FromHours(6),
            PrayerCalculationOptions.BangladeshDefault);

        TestHelpers.AssertDayClose(
            times, "03:44", "05:12", "12:00", "16:41", "18:49", "20:16");
    }

    [Fact]
    public void Makkah_2026_01_01_UmmAlQura_MatchesPublished()
    {
        // Source: prayertimetable.org, "Makkah Prayer Timetable 2026"
        // (Umm al-Qura method, standard Asr),
        // Thursday 1 January 2026: 05:37 06:59 12:24 15:29 17:50 19:20.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.UmmAlQura,
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(21.4225, 39.8262), new DateOnly(2026, 1, 1),
            TimeSpan.FromHours(3), options);

        TestHelpers.AssertDayClose(
            times, "05:37", "06:59", "12:24", "15:29", "17:50", "19:20");
        // Isha is defined as Maghrib + 90 minutes.
        Assert.Equal(TimeSpan.FromMinutes(90), times.Isha - times.Maghrib);
    }

    [Fact]
    public void Istanbul_2026_01_01_Diyanet_MatchesPublished()
    {
        // Source: prayertimetable.org, "Istanbul Prayer Timetable 2026"
        // (Diyanet method, standard Asr),
        // Thursday 1 January 2026: 06:50 08:22 13:13 15:33 17:53 19:20.
        // This only matches with Diyanet's real parameters: Fajr 18°,
        // Isha 17°, temkin Sunrise -7 / Dhuhr +5 / Asr +4 / Maghrib +7.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Diyanet,
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(41.0082, 28.9784), new DateOnly(2026, 1, 1),
            TimeSpan.FromHours(3), options);

        TestHelpers.AssertDayClose(
            times, "06:50", "08:22", "13:13", "15:33", "17:53", "19:20");
    }

    [Fact]
    public void KualaLumpur_2026_01_01_Jakim_MatchesPublished()
    {
        // Source: al-habib.info, January 2026 timetable for Taman Maluri,
        // Kuala Lumpur ("calculated based on JAKIM - Malaysia criterion"),
        // 1 January 2026: Fajr 06:05, Shuruq 07:18, Dhuhr 13:20,
        // Asr 16:42, Maghrib 19:16, Isha 20:31.
        // Caveat: the JAKIM parameters used here (Fajr 17.5°, Isha 18°,
        // ihtiyati Dhuhr +3 / Asr +2 / Maghrib +2 / Isha +2) are the ones
        // specified for this project; published descriptions of JAKIM's
        // Fajr angle differ (18° or 20°). This test shows the specified
        // parameters reproduce a published KL table within tolerance; it
        // does not prove 17.5° is JAKIM's official angle.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Jakim,
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(3.1390, 101.6869), new DateOnly(2026, 1, 1),
            TimeSpan.FromHours(8), options);

        TestHelpers.AssertDayClose(
            times, "06:05", "07:18", "13:20", "16:42", "19:16", "20:31");
    }

    [Fact]
    public void Jakarta_2026_01_01_Kemenag_MatchesPublished()
    {
        // Source: quranqu.id, Jakarta 2026 schedule
        // ("Kemenag RI (Subuh 20°, Isya 18°), Ashar Syafi'i",
        // coordinates -6.2088, 106.8456),
        // 1 January 2026: Subuh 04:19, Terbit 05:40, Dzuhur 11:58,
        // Ashar 15:25, Maghrib 18:12, Isya 19:28.
        // Sunrise is expected 2 minutes later here because the specified
        // ihtiyati set has no Sunrise entry, while official tables move
        // Terbit earlier; the ±2 tolerance covers exactly that.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.Kemenag,
            Madhab = Madhab.Standard,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(-6.2088, 106.8456), new DateOnly(2026, 1, 1),
            TimeSpan.FromHours(7), options);

        TestHelpers.AssertDayClose(
            times, "04:19", "05:40", "11:58", "15:25", "18:12", "19:28");
    }

    [Fact]
    public void London_2026_06_21_MwlAngleBased_MatchesPublishedExample()
    {
        // Source: qiblafinderonline.org London page, worked example:
        // central London (51.5074, -0.1278), MWL 18°/17°, standard Asr,
        // angle-based twilight rule, 21 June 2026 on BST (UTC+1):
        // Fajr 02:31, Sunrise about 04:43, Maghrib 21:22, Isha 23:27.
        // The sun never reaches 17° below the horizon that night, so both
        // Fajr and Isha come from the angle-based night share.
        // Dhuhr/Asr were not in that example; they are checked against
        // prayertimetoday.net London June 2026 (21 June: Dhuhr 13:02,
        // Asr 17:25) instead.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MuslimWorldLeague,
            Madhab = Madhab.Standard,
            HighLatitudeRule = HighLatitudeRule.AngleBased,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(51.5074, -0.1278), new DateOnly(2026, 6, 21),
            TimeSpan.FromHours(1), options);

        TestHelpers.AssertDayClose(
            times, "02:31", "04:43", "13:02", "17:25", "21:22", "23:27");
    }

    [Fact]
    public void London_2026_06_21_MiddleOfNight_MatchesPublished()
    {
        // Source: prayertimetoday.net, "Prayer Times in London — June 2026"
        // (MWL convention, standard Asr; its high-latitude handling puts
        // Fajr/Isha at the middle of the night),
        // 21 June 2026: 01:02 04:43 13:02 17:25 21:23 01:02.
        // Isha falls after midnight, i.e. on 22 June as an instant.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MuslimWorldLeague,
            Madhab = Madhab.Standard,
            HighLatitudeRule = HighLatitudeRule.MiddleOfNight,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(51.5074, -0.1278), new DateOnly(2026, 6, 21),
            TimeSpan.FromHours(1), options);

        TestHelpers.AssertDayClose(
            times, "01:02", "04:43", "13:02", "17:25", "21:23", "01:02");
        Assert.Equal(22, times.Isha.Day);
    }

    [Fact]
    public void London_2026_06_21_OneSeventh_IsSane()
    {
        // No published one-seventh reference was collected for this date;
        // expected values come from the independent Python mirror
        // (verify.py) and are asserted with the same ±2 tolerance.
        // Night is about 7h21m, so one-seventh is about 63 minutes:
        // Fajr about 03:40, Isha about 22:25.
        var options = new PrayerCalculationOptions
        {
            Method = CalculationMethod.MuslimWorldLeague,
            Madhab = Madhab.Standard,
            HighLatitudeRule = HighLatitudeRule.OneSeventh,
        };

        PrayerDayTimes times = PrayerCalculator.Calculate(
            new Coordinates(51.5074, -0.1278), new DateOnly(2026, 6, 21),
            TimeSpan.FromHours(1), options);

        TestHelpers.AssertTimeClose("03:40", times.Fajr);
        TestHelpers.AssertTimeClose("22:25", times.Isha);
        Assert.True(times.Fajr < times.Sunrise);
        Assert.True(times.Isha > times.Maghrib);
    }
}
