using System;

namespace PrayerCore;

/// <summary>
/// A whole-minute shift for each of the six times. Used both for a method's
/// built-in precaution (temkin/ihtiyati) minutes and for the user's own
/// per-prayer manual adjustments. Positive moves a time later.
/// </summary>
/// <param name="Fajr">Minutes added to Fajr.</param>
/// <param name="Sunrise">Minutes added to Sunrise.</param>
/// <param name="Dhuhr">Minutes added to Dhuhr.</param>
/// <param name="Asr">Minutes added to Asr.</param>
/// <param name="Maghrib">Minutes added to Maghrib.</param>
/// <param name="Isha">Minutes added to Isha.</param>
public readonly record struct PrayerAdjustments(
    int Fajr = 0,
    int Sunrise = 0,
    int Dhuhr = 0,
    int Asr = 0,
    int Maghrib = 0,
    int Isha = 0)
{
    /// <summary>No adjustment for any prayer.</summary>
    public static PrayerAdjustments Zero => new();

    /// <summary>Returns the adjustment minutes for one prayer.</summary>
    /// <param name="prayer">The prayer to look up.</param>
    /// <exception cref="ArgumentOutOfRangeException">Unknown prayer value.</exception>
    public int For(Prayer prayer) => prayer switch
    {
        Prayer.Fajr => Fajr,
        Prayer.Sunrise => Sunrise,
        Prayer.Dhuhr => Dhuhr,
        Prayer.Asr => Asr,
        Prayer.Maghrib => Maghrib,
        Prayer.Isha => Isha,
        _ => throw new ArgumentOutOfRangeException(nameof(prayer), prayer, "Unknown prayer."),
    };
}
