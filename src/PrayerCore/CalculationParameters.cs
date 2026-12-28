using System;

namespace PrayerCore;

/// <summary>
/// User-defined angles for <see cref="CalculationMethod.Manual"/>.
/// Isha is defined either by an angle or by a fixed interval after Maghrib,
/// never both.
/// </summary>
public sealed record ManualMethodParameters
{
    /// <summary>Creates manual parameters, validating the angles.</summary>
    /// <param name="fajrAngle">Sun depression angle for Fajr, in degrees (0, 30].</param>
    /// <param name="ishaAngle">Sun depression angle for Isha, in degrees (0, 30], or null.</param>
    /// <param name="ishaIntervalMinutes">Minutes after Maghrib for Isha, or null.</param>
    /// <exception cref="ArgumentOutOfRangeException">An angle or interval is out of range.</exception>
    /// <exception cref="ArgumentException">Both or neither Isha definition was given.</exception>
    public ManualMethodParameters(double fajrAngle, double? ishaAngle, int? ishaIntervalMinutes)
    {
        ValidateAngle(fajrAngle, nameof(fajrAngle));
        if (ishaAngle.HasValue)
        {
            ValidateAngle(ishaAngle.Value, nameof(ishaAngle));
        }

        if (ishaIntervalMinutes.HasValue && (ishaIntervalMinutes.Value < 0 || ishaIntervalMinutes.Value > 600))
        {
            throw new ArgumentOutOfRangeException(
                nameof(ishaIntervalMinutes), ishaIntervalMinutes,
                "Isha interval must be between 0 and 600 minutes.");
        }

        if (ishaAngle.HasValue == ishaIntervalMinutes.HasValue)
        {
            throw new ArgumentException(
                "Give exactly one of ishaAngle and ishaIntervalMinutes.");
        }

        FajrAngle = fajrAngle;
        IshaAngle = ishaAngle;
        IshaIntervalMinutes = ishaIntervalMinutes;
    }

    /// <summary>Sun depression angle for Fajr, in degrees.</summary>
    public double FajrAngle { get; }

    /// <summary>Sun depression angle for Isha, in degrees, or null when an interval is used.</summary>
    public double? IshaAngle { get; }

    /// <summary>Minutes after Maghrib for Isha, or null when an angle is used.</summary>
    public int? IshaIntervalMinutes { get; }

    /// <summary>
    /// Sun depression angle defining Sunrise and Maghrib, in degrees.
    /// Default 0.833 (refraction plus solar disc). The macOS manual
    /// parameter editor exposes this as the Sunrise/Maghrib horizon angle.
    /// </summary>
    public double HorizonAngleDegrees { get; init; } = 0.833;

    /// <summary>
    /// Optional Asr shadow factor overriding the madhab rule
    /// (1 = standard, 2 = Hanafi), as in the macOS manual parameter
    /// editor. Null means use the chosen madhab.
    /// </summary>
    public double? AsrShadowFactor { get; init; }

    /// <summary>Manual parameters with angle-based Fajr and Isha.</summary>
    /// <param name="fajrAngle">Sun depression angle for Fajr, in degrees.</param>
    /// <param name="ishaAngle">Sun depression angle for Isha, in degrees.</param>
    public static ManualMethodParameters FromAngles(double fajrAngle, double ishaAngle) =>
        new(fajrAngle, ishaAngle, null);

    /// <summary>Manual parameters with angle-based Fajr and interval-based Isha.</summary>
    /// <param name="fajrAngle">Sun depression angle for Fajr, in degrees.</param>
    /// <param name="ishaIntervalMinutes">Minutes after Maghrib for Isha.</param>
    public static ManualMethodParameters FromFajrAngleAndIshaInterval(
        double fajrAngle, int ishaIntervalMinutes) =>
        new(fajrAngle, null, ishaIntervalMinutes);

    private static void ValidateAngle(double angle, string paramName)
    {
        if (!double.IsFinite(angle) || angle <= 0.0 || angle > 30.0)
        {
            throw new ArgumentOutOfRangeException(
                paramName, angle, "Twilight angle must be greater than 0 and at most 30 degrees.");
        }
    }
}

/// <summary>
/// The resolved numeric parameters of one calculation method: twilight
/// angles (or Isha interval) and the method's own built-in minute
/// adjustments (temkin/ihtiyati), before user precaution/manual minutes.
/// </summary>
/// <param name="Method">The method these parameters belong to.</param>
/// <param name="FajrAngle">Sun depression angle for Fajr, in degrees.</param>
/// <param name="IshaAngle">Sun depression angle for Isha, in degrees, or null for interval Isha.</param>
/// <param name="IshaIntervalMinutes">Minutes after Maghrib for Isha, or null for angle Isha.</param>
/// <param name="MethodAdjustments">The method's built-in per-prayer minute adjustments.</param>
/// <param name="VerificationNote">
/// How well these parameters are verified against published sources.
/// See the README for the full notes and sources.
/// </param>
/// <param name="SunriseSunsetAltitudeDegrees">
/// Sun-centre altitude defining sunrise/sunset; -0.833 for every named
/// method, user-settable only through the Manual method.
/// </param>
/// <param name="AsrShadowFactorOverride">
/// Asr shadow factor overriding the madhab; only set through Manual.
/// </param>
public sealed record MethodParameters(
    CalculationMethod Method,
    double FajrAngle,
    double? IshaAngle,
    int? IshaIntervalMinutes,
    PrayerAdjustments MethodAdjustments,
    string VerificationNote,
    double SunriseSunsetAltitudeDegrees = -0.833,
    double? AsrShadowFactorOverride = null);

/// <summary>
/// The parameter table for every <see cref="CalculationMethod"/>.
/// Angles are the widely published values for each authority; built-in
/// minute adjustments are included only where the authority itself applies
/// precaution minutes (Diyanet temkin, JAKIM/Kemenag ihtiyati, Moonsighting
/// Committee Dhuhr/Maghrib minutes). Other methods carry no built-in minutes,
/// even though some third-party libraries add small ones of their own.
/// </summary>
public static class CalculationMethods
{
    /// <summary>Resolves the parameters for a method.</summary>
    /// <param name="method">The calculation method.</param>
    /// <param name="isRamadan">
    /// Only affects <see cref="CalculationMethod.UmmAlQura"/>: Isha becomes
    /// Maghrib + 120 minutes instead of Maghrib + 90.
    /// </param>
    /// <param name="manualParameters">
    /// Required when <paramref name="method"/> is <see cref="CalculationMethod.Manual"/>.
    /// </param>
    /// <exception cref="ArgumentException">Manual method without manual parameters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Unknown method value.</exception>
    public static MethodParameters GetParameters(
        CalculationMethod method,
        bool isRamadan = false,
        ManualMethodParameters? manualParameters = null) => method switch
    {
        CalculationMethod.Diyanet => new(
            method, 18.0, 17.0, null,
            new PrayerAdjustments(Sunrise: -7, Dhuhr: 5, Asr: 4, Maghrib: 7),
            "Angles and temkin minutes as published for Diyanet (Fajr 18, Isha 17; " +
            "Sunrise -7, Dhuhr +5, Asr +4, Maghrib +7). Cross-checked against a " +
            "published Istanbul timetable; matched within 1 minute."),

        CalculationMethod.MuslimWorldLeague => new(
            method, 18.0, 17.0, null, PrayerAdjustments.Zero,
            "Widely published MWL angles (18/17). No built-in minutes. " +
            "London midsummer angle-based example matched a published calculator exactly."),

        CalculationMethod.Isna => new(
            method, 15.0, 15.0, null, PrayerAdjustments.Zero,
            "Widely published ISNA angles (15/15). No built-in minutes. " +
            "Not yet cross-checked against a published North American timetable."),

        CalculationMethod.UmmAlQura => new(
            method, 18.5, null, isRamadan ? 120 : 90, PrayerAdjustments.Zero,
            "Widely published Umm al-Qura rule (Fajr 18.5; Isha Maghrib +90, " +
            "+120 in Ramadan). Cross-checked against a published Makkah timetable; exact match."),

        CalculationMethod.Egyptian => new(
            method, 19.5, 17.5, null, PrayerAdjustments.Zero,
            "Widely published Egyptian General Authority angles (19.5/17.5). " +
            "No built-in minutes. Not yet cross-checked against a published Egyptian timetable."),

        CalculationMethod.Karachi => new(
            method, 18.0, 18.0, null, PrayerAdjustments.Zero,
            "Widely published Karachi angles (18/18); Bangladesh default with Hanafi Asr. " +
            "Cross-checked against published Dhaka timetables on two dates; within 1 minute."),

        CalculationMethod.MoonsightingCommittee => new(
            method, 18.0, 18.0, null,
            new PrayerAdjustments(Dhuhr: 5, Maghrib: 3),
            "18-degree base with the committee's published seasonal latitude/season " +
            "twilight functions (general shafaq only; ahmer/abyad variants not " +
            "implemented), Dhuhr +5, Maghrib +3, one-seventh of the night at " +
            "|latitude| >= 55. Not yet cross-checked against an official " +
            "Moonsighting Committee timetable."),

        CalculationMethod.Jakim => new(
            method, 17.5, 18.0, null,
            new PrayerAdjustments(Dhuhr: 3, Asr: 2, Maghrib: 2, Isha: 2),
            "Parameters as specified for this project (Fajr 17.5, Isha 18; ihtiyati " +
            "Dhuhr +3, Asr +2, Maghrib +2, Isha +2). Published descriptions of JAKIM " +
            "differ: older lists give Fajr 20, current e-Solat based lists give 18. " +
            "Against a published Kuala Lumpur timetable these parameters land " +
            "within 1 minute, but the Fajr angle itself is NOT independently " +
            "verified as JAKIM's official value."),

        CalculationMethod.Kemenag => new(
            method, 20.0, 18.0, null,
            new PrayerAdjustments(Fajr: 2, Dhuhr: 3, Asr: 2, Maghrib: 3, Isha: 2),
            "Angles 20/18 widely published for Kemenag; ihtiyati minutes as specified " +
            "for this project. Cross-checked against a published Jakarta Kemenag " +
            "timetable: within 1 minute except Sunrise (+2), because no Sunrise " +
            "ihtiyati is included in the specified set."),

        CalculationMethod.Manual => manualParameters is null
            ? throw new ArgumentException(
                "Manual method requires ManualMethodParameters.", nameof(manualParameters))
            : ManualParameters(manualParameters),

        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown calculation method."),
    };

    private static MethodParameters ManualParameters(ManualMethodParameters manual)
    {
        if (!double.IsFinite(manual.HorizonAngleDegrees)
            || manual.HorizonAngleDegrees < 0.0 || manual.HorizonAngleDegrees > 5.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(manual.HorizonAngleDegrees), manual.HorizonAngleDegrees,
                "Horizon angle must be between 0 and 5 degrees.");
        }

        if (manual.AsrShadowFactor.HasValue
            && (!double.IsFinite(manual.AsrShadowFactor.Value)
                || manual.AsrShadowFactor.Value <= 0.0
                || manual.AsrShadowFactor.Value > 4.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(manual.AsrShadowFactor), manual.AsrShadowFactor,
                "Asr shadow factor must be greater than 0 and at most 4.");
        }

        return new MethodParameters(
            CalculationMethod.Manual,
            manual.FajrAngle,
            manual.IshaAngle,
            manual.IshaIntervalMinutes,
            PrayerAdjustments.Zero,
            "User-defined angles; no built-in minutes.",
            SunriseSunsetAltitudeDegrees: -manual.HorizonAngleDegrees,
            AsrShadowFactorOverride: manual.AsrShadowFactor);
    }
}

/// <summary>Everything that configures one prayer-time calculation.</summary>
public sealed record PrayerCalculationOptions
{
    /// <summary>The calculation convention. Default: Karachi.</summary>
    public CalculationMethod Method { get; init; } = CalculationMethod.Karachi;

    /// <summary>The Asr shadow rule. Default: Hanafi (the Bangladesh default pairing).</summary>
    public Madhab Madhab { get; init; } = Madhab.Hanafi;

    /// <summary>
    /// Estimation rule for nights when the sun never reaches the twilight
    /// angle. Default: <see cref="HighLatitudeRule.AngleBased"/>.
    /// Ignored for the Moonsighting Committee method.
    /// </summary>
    public HighLatitudeRule HighLatitudeRule { get; init; } = HighLatitudeRule.AngleBased;

    /// <summary>
    /// The user's own per-prayer minute adjustments, applied last
    /// (for example to match a local mosque). Default: none.
    /// </summary>
    public PrayerAdjustments ManualAdjustments { get; init; } = PrayerAdjustments.Zero;

    /// <summary>
    /// Precaution minutes, applied on the safe side: added to Fajr, Dhuhr,
    /// Asr, Maghrib and Isha, and subtracted from Sunrise (so the Fajr
    /// window is never overstated). Applied after the method's own built-in
    /// minutes and before <see cref="ManualAdjustments"/>. Default: 0.
    /// </summary>
    public int PrecautionMinutes { get; init; }

    /// <summary>
    /// Whether the date falls in Ramadan. Only affects
    /// <see cref="CalculationMethod.UmmAlQura"/> (Isha Maghrib + 120
    /// instead of + 90). The caller decides; this library does not compute
    /// the Hijri calendar.
    /// </summary>
    public bool IsRamadan { get; init; }

    /// <summary>Angles for <see cref="CalculationMethod.Manual"/>; required for that method.</summary>
    public ManualMethodParameters? ManualParameters { get; init; }

    /// <summary>
    /// Observer elevation above sea level, in metres (the Location
    /// settings field; -500 to 9000, default 0). Elevation lowers the
    /// visible horizon, so Sunrise comes earlier and Maghrib (sunset)
    /// later: the sunrise/sunset depression angle grows by the horizon
    /// dip, about 0.0347 degrees per square root of the height in
    /// metres (see <see cref="PrayerCalculator.HorizonDipDegrees"/>).
    /// Only sunrise/sunset move; the Fajr/Isha twilight angles and Asr
    /// are unchanged, matching common prayer-calculation practice.
    /// Negative elevations (below sea level) raise the horizon instead.
    /// </summary>
    public double ElevationMeters { get; init; }

    /// <summary>
    /// Minutes after Sunrise at which the optional Ishraq row is shown.
    /// Default 15, the common convention (sun roughly a spear's height
    /// above the horizon; published guidance commonly says 15-20 minutes).
    /// The parity notes confirm the row exists but not the macOS app's
    /// exact rule, so this stays an option. Range 0 to 120.
    /// </summary>
    public int IshraqMinutesAfterSunrise { get; init; } = 15;

    /// <summary>
    /// The Bangladesh default: Karachi method (Fajr/Isha 18 degrees) with
    /// Hanafi Asr and the angle-based high-latitude rule.
    /// </summary>
    public static PrayerCalculationOptions BangladeshDefault => new()
    {
        Method = CalculationMethod.Karachi,
        Madhab = Madhab.Hanafi,
        HighLatitudeRule = HighLatitudeRule.AngleBased,
    };
}
