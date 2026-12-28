using System;
using System.Collections.Generic;

namespace PrayerCore;

/// <summary>
/// The six calculated times for one calendar date at one location.
/// Every time is rounded to the nearest minute and carries the UTC offset
/// the calculation was requested with. A time can fall on the neighbouring
/// calendar day in extreme cases (for example a middle-of-the-night Isha
/// after midnight); the <see cref="DateTimeOffset"/> value always holds the
/// true instant, while <see cref="Date"/> is the date that was requested.
/// </summary>
/// <param name="Date">The calendar date the times were calculated for.</param>
/// <param name="Fajr">Fajr start.</param>
/// <param name="Sunrise">Sunrise (end of the Fajr window).</param>
/// <param name="Dhuhr">Dhuhr start.</param>
/// <param name="Asr">Asr start.</param>
/// <param name="Maghrib">Maghrib start.</param>
/// <param name="Isha">Isha start.</param>
public sealed record PrayerDayTimes(
    DateOnly Date,
    DateTimeOffset Fajr,
    DateTimeOffset Sunrise,
    DateTimeOffset Dhuhr,
    DateTimeOffset Asr,
    DateTimeOffset Maghrib,
    DateTimeOffset Isha)
{
    /// <summary>Returns the time of one prayer.</summary>
    /// <param name="prayer">The prayer to look up.</param>
    /// <exception cref="ArgumentOutOfRangeException">Unknown prayer value.</exception>
    public DateTimeOffset this[Prayer prayer] => prayer switch
    {
        Prayer.Fajr => Fajr,
        Prayer.Sunrise => Sunrise,
        Prayer.Dhuhr => Dhuhr,
        Prayer.Asr => Asr,
        Prayer.Maghrib => Maghrib,
        Prayer.Isha => Isha,
        _ => throw new ArgumentOutOfRangeException(nameof(prayer), prayer, "Unknown prayer."),
    };

    /// <summary>
    /// Minutes after Sunrise at which Ishraq is shown; set from
    /// <see cref="PrayerCalculationOptions.IshraqMinutesAfterSunrise"/>.
    /// </summary>
    public int IshraqMinutesAfterSunrise { get; init; } = 15;

    /// <summary>
    /// Ishraq time: Sunrise plus <see cref="IshraqMinutesAfterSunrise"/>
    /// minutes (15 by default, the common "sun a spear's height up"
    /// convention; the parity notes do not state the macOS app's exact
    /// rule, so this is an option, not a verified constant). Derived from
    /// the final, adjusted Sunrise. Ishraq is an optional panel row and is
    /// never the highlighted "next prayer".
    /// </summary>
    public DateTimeOffset Ishraq => Sunrise.AddMinutes(IshraqMinutesAfterSunrise);

    /// <summary>All six times in chronological order, paired with their prayer.</summary>
    public IReadOnlyList<(Prayer Prayer, DateTimeOffset Time)> All { get; } =
        new (Prayer, DateTimeOffset)[]
        {
            (Prayer.Fajr, Fajr),
            (Prayer.Sunrise, Sunrise),
            (Prayer.Dhuhr, Dhuhr),
            (Prayer.Asr, Asr),
            (Prayer.Maghrib, Maghrib),
            (Prayer.Isha, Isha),
        };

    /// <summary>
    /// The next of this day's times strictly after <paramref name="now"/>,
    /// or null when every time today has passed (the caller then needs
    /// tomorrow's Fajr; see
    /// <see cref="PrayerCalculator.GetNextPrayer(Coordinates, DateTimeOffset, TimeSpan, PrayerCalculationOptions, bool)"/>).
    /// A time exactly equal to <paramref name="now"/> counts as current,
    /// not next.
    /// </summary>
    /// <param name="now">The current instant.</param>
    /// <param name="includeSunrise">
    /// When true (default) Sunrise counts as a "next" marker, matching a
    /// six-time panel; when false only the five prayers count.
    /// </param>
    public NextPrayerResult? NextAfter(DateTimeOffset now, bool includeSunrise = true)
    {
        foreach ((Prayer prayer, DateTimeOffset time) in All)
        {
            if (!includeSunrise && prayer == Prayer.Sunrise)
            {
                continue;
            }

            if (time > now)
            {
                return new NextPrayerResult(prayer, time, time - now, IsTomorrow: false);
            }
        }

        return null;
    }
}

/// <summary>The next prayer (or Sunrise marker) and the countdown to it.</summary>
/// <param name="Prayer">Which prayer is next.</param>
/// <param name="Time">When it begins.</param>
/// <param name="Remaining">Countdown from the moment the result was computed.</param>
/// <param name="IsTomorrow">
/// True when the next time belongs to the following calendar day
/// (typically tomorrow's Fajr after Isha).
/// </param>
public sealed record NextPrayerResult(
    Prayer Prayer,
    DateTimeOffset Time,
    TimeSpan Remaining,
    bool IsTomorrow);
