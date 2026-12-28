using System;

namespace PrayerCore;

/// <summary>What a countdown label counts towards.</summary>
public enum CountdownMode
{
    /// <summary>Time until the next prayer begins ("Asr in 40m"). Default.</summary>
    NextPrayer,

    /// <summary>
    /// Time left in the current prayer's waqt ("Asr 40m left"). Between
    /// Sunrise and Dhuhr there is no current fard waqt, so the countdown
    /// falls back to <see cref="NextPrayer"/> for that gap.
    /// </summary>
    CurrentWaqt,
}

/// <summary>The waqt (prayer window) in progress at a given moment.</summary>
/// <param name="Prayer">The prayer whose waqt is running.</param>
/// <param name="Start">When the waqt began (the prayer's start time).</param>
/// <param name="End">
/// When the waqt ends: Sunrise for Fajr, Asr for Dhuhr, Maghrib for Asr,
/// Isha for Maghrib, and the next Fajr for Isha.
/// </param>
/// <param name="Elapsed">How much of the waqt has passed.</param>
/// <param name="Remaining">How much of the waqt is left.</param>
public sealed record CurrentWaqtResult(
    Prayer Prayer,
    DateTimeOffset Start,
    DateTimeOffset End,
    TimeSpan Elapsed,
    TimeSpan Remaining)
{
    /// <summary>Fraction of the waqt already elapsed, 0 to 1.</summary>
    public double FractionElapsed
    {
        get
        {
            double total = (End - Start).TotalSeconds;
            return total <= 0 ? 1.0 : Math.Clamp(Elapsed.TotalSeconds / total, 0.0, 1.0);
        }
    }
}

/// <summary>
/// A resolved countdown for display, in either <see cref="CountdownMode"/>.
/// </summary>
/// <param name="RequestedMode">The mode the caller asked for.</param>
/// <param name="EffectiveMode">
/// The mode actually used. Differs from <paramref name="RequestedMode"/>
/// only when CurrentWaqt was requested during the Sunrise-to-Dhuhr gap,
/// where it falls back to NextPrayer.
/// </param>
/// <param name="Prayer">
/// The prayer the countdown refers to: the next prayer in NextPrayer mode,
/// the running prayer in CurrentWaqt mode.
/// </param>
/// <param name="Remaining">
/// Time until the next prayer begins (NextPrayer mode) or until the
/// current waqt ends (CurrentWaqt mode).
/// </param>
/// <param name="Elapsed">
/// Time already spent in the current waqt; null in NextPrayer mode.
/// </param>
/// <param name="WaqtStart">Start of the current waqt; null in NextPrayer mode.</param>
/// <param name="WaqtEnd">
/// End of the current waqt in CurrentWaqt mode; the next prayer's start
/// time in NextPrayer mode.
/// </param>
public sealed record CountdownResult(
    CountdownMode RequestedMode,
    CountdownMode EffectiveMode,
    Prayer Prayer,
    TimeSpan Remaining,
    TimeSpan? Elapsed,
    DateTimeOffset? WaqtStart,
    DateTimeOffset WaqtEnd);
