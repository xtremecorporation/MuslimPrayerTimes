namespace PrayerCore;

/// <summary>The six daily times this library calculates, in chronological order.</summary>
public enum Prayer
{
    /// <summary>Dawn prayer, beginning at true dawn (sun at the method's Fajr angle below the horizon).</summary>
    Fajr,

    /// <summary>Sunrise; marks the end of the Fajr window. Not itself a prayer.</summary>
    Sunrise,

    /// <summary>Midday prayer, beginning just after the sun crosses the meridian.</summary>
    Dhuhr,

    /// <summary>Afternoon prayer, beginning at the shadow-factor rule of the chosen madhab.</summary>
    Asr,

    /// <summary>Sunset prayer, beginning at sunset.</summary>
    Maghrib,

    /// <summary>Night prayer, beginning when twilight disappears (or a fixed interval after Maghrib).</summary>
    Isha,
}

/// <summary>
/// The calculation conventions supported by <see cref="PrayerCalculator"/>.
/// The exact angles and built-in minute adjustments of each method, and how
/// well each one is verified, are documented in <see cref="CalculationMethods"/>
/// and in the README next to this code.
/// </summary>
public enum CalculationMethod
{
    /// <summary>
    /// Diyanet (Türkiye): Fajr 18 degrees, Isha 17 degrees, plus temkin
    /// (precaution) minutes: Sunrise -7, Dhuhr +5, Asr +4, Maghrib +7.
    /// </summary>
    Diyanet,

    /// <summary>Muslim World League: Fajr 18 degrees, Isha 17 degrees, no built-in minute adjustments.</summary>
    MuslimWorldLeague,

    /// <summary>ISNA (North America): Fajr 15 degrees, Isha 15 degrees, no built-in minute adjustments.</summary>
    Isna,

    /// <summary>
    /// Umm al-Qura (Makkah): Fajr 18.5 degrees, Isha 90 minutes after Maghrib
    /// (120 minutes in Ramadan, see <see cref="PrayerCalculationOptions.IsRamadan"/>).
    /// </summary>
    UmmAlQura,

    /// <summary>Egyptian General Authority of Survey: Fajr 19.5 degrees, Isha 17.5 degrees.</summary>
    Egyptian,

    /// <summary>
    /// University of Islamic Sciences, Karachi: Fajr 18 degrees, Isha 18 degrees.
    /// This, with the Hanafi Asr, is the Bangladesh default.
    /// </summary>
    Karachi,

    /// <summary>
    /// Moonsighting Committee Worldwide (Khalid Shaukat): 18-degree base angles
    /// bounded by the committee's seasonal latitude/season twilight functions
    /// (general shafaq), Dhuhr +5 and Maghrib +3 minutes, and one-seventh of
    /// the night at latitudes of 55 degrees and above. The generic
    /// high-latitude rule setting is not applied on top of this method.
    /// </summary>
    MoonsightingCommittee,

    /// <summary>
    /// JAKIM (Malaysia), as specified for this project: Fajr 17.5 degrees,
    /// Isha 18 degrees, ihtiyati minutes Dhuhr +3, Asr +2, Maghrib +2, Isha +2.
    /// Published descriptions of JAKIM differ (18 or 20 degrees for Fajr);
    /// see the README verification notes before treating this as official.
    /// </summary>
    Jakim,

    /// <summary>
    /// Kemenag (Indonesia): Fajr 20 degrees, Isha 18 degrees, ihtiyati minutes
    /// Fajr +2, Dhuhr +3, Asr +2, Maghrib +3, Isha +2. Usually paired with
    /// the standard (Shafi'i) Asr.
    /// </summary>
    Kemenag,

    /// <summary>User-defined Fajr/Isha angles (or Isha interval); see <see cref="ManualMethodParameters"/>.</summary>
    Manual,
}

/// <summary>Which shadow rule decides the start of Asr.</summary>
public enum Madhab
{
    /// <summary>
    /// Standard rule (Shafi'i, Maliki, Hanbali): Asr begins when an object's
    /// shadow equals its own length plus its noon shadow (factor 1).
    /// </summary>
    Standard,

    /// <summary>
    /// Hanafi rule: Asr begins when an object's shadow is twice its own length
    /// plus its noon shadow (factor 2).
    /// </summary>
    Hanafi,
}

/// <summary>
/// How Fajr and Isha are estimated on nights when the sun never sinks to the
/// method's twilight angle (high latitudes in summer). The rule also caps
/// Fajr/Isha at the given share of the night on nights when the angle time
/// would fall outside that share. It is not applied to the
/// Moonsighting Committee method, which carries its own seasonal rule.
/// </summary>
public enum HighLatitudeRule
{
    /// <summary>
    /// No estimation: if the sun never reaches the twilight angle,
    /// <see cref="PrayerCalculator.Calculate"/> throws
    /// <see cref="System.InvalidOperationException"/>.
    /// </summary>
    None,

    /// <summary>
    /// Angle-based: Fajr is at most FajrAngle/60 of the night before sunrise,
    /// Isha at most IshaAngle/60 of the night after sunset.
    /// </summary>
    AngleBased,

    /// <summary>Middle of the night: Fajr no earlier and Isha no later than the night's midpoint.</summary>
    MiddleOfNight,

    /// <summary>One-seventh of the night: Fajr in the last seventh, Isha in the first seventh.</summary>
    OneSeventh,

    /// <summary>
    /// Automatic: the recommended rule for the latitude — one-seventh of
    /// the night above 48 degrees of latitude, middle of the night at or
    /// below it. (This matches the recommendation used by common prayer
    /// libraries; whether the macOS app's Automatic resolves identically
    /// is not yet verified.)
    /// </summary>
    Automatic,
}
