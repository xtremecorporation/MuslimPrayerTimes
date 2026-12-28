using System;
using Xunit;

namespace PrayerCore.Tests;

internal static class TestHelpers
{
    /// <summary>
    /// Asserts a calculated time is within <paramref name="toleranceMinutes"/>
    /// of a published "HH:mm" time of day. Published timetables differ by a
    /// minute or two through rounding, the exact city point used, and
    /// precaution conventions, so the reference tests use a ±2 minute
    /// tolerance and do not claim tighter precision than the sources support.
    /// The difference is measured on the clock face, so an Isha shortly after
    /// midnight compares correctly against a published "01:02".
    /// </summary>
    public static void AssertTimeClose(
        string expectedHhMm, DateTimeOffset actual, int toleranceMinutes = 2)
    {
        TimeSpan expected = TimeSpan.Parse(expectedHhMm);
        TimeSpan actualTimeOfDay = actual.TimeOfDay;
        double diffMinutes = (actualTimeOfDay - expected).TotalMinutes;
        if (diffMinutes > 720)
        {
            diffMinutes -= 1440;
        }
        else if (diffMinutes < -720)
        {
            diffMinutes += 1440;
        }

        Assert.True(
            Math.Abs(diffMinutes) <= toleranceMinutes,
            $"Expected {expectedHhMm} ±{toleranceMinutes} min, got {actual:HH:mm} " +
            $"(difference {diffMinutes:+0;-0;0} min).");
    }

    /// <summary>Asserts all six times against published "HH:mm" values, in order.</summary>
    public static void AssertDayClose(PrayerDayTimes actual, params string[] expectedHhMm)
    {
        Assert.Equal(6, expectedHhMm.Length);
        for (int i = 0; i < expectedHhMm.Length; i++)
        {
            AssertTimeClose(expectedHhMm[i], actual[(Prayer)i]);
        }
    }
}
