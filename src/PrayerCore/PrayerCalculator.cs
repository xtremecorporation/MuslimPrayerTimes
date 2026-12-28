using System;

namespace PrayerCore;

/// <summary>
/// Offline prayer-time calculation from coordinates, date, UTC offset and
/// <see cref="PrayerCalculationOptions"/>. No UI, no IO, no network.
///
/// Method, in outline: the sun's declination and the equation of time come
/// from the standard low-precision NOAA solar formulas
/// (<see cref="SolarPosition"/>). Solar noon follows from longitude, UTC
/// offset and the equation of time. Every other time is solar noon plus or
/// minus the hour angle at which the sun's centre reaches a target altitude:
/// -0.833 degrees for sunrise/sunset (refraction plus solar disc), the
/// method's twilight angle for Fajr/Isha, and the shadow-factor altitude
/// for Asr. Each event is refined iteratively, evaluating the sun at the
/// event's own approximate moment, then the method's built-in minutes, the
/// user's precaution minutes and the user's manual adjustments are applied
/// in that order, and the result is rounded to the nearest minute.
/// </summary>
public static class PrayerCalculator
{
    /// <summary>
    /// Horizon dip for an observer at <paramref name="elevationMeters"/>
    /// above sea level, in degrees: the visible horizon sits this far
    /// below the geometric horizon, so sunrise/sunset occur at a sun
    /// depression deeper by this amount. The standard approximation
    /// used by prayer-time calculators (PrayTimes and descendants) is
    /// 0.0347 degrees per square root of the height in metres, which
    /// folds average atmospheric refraction into the geometric dip.
    /// Negative elevations (below sea level) give a negative dip.
    /// </summary>
    /// <param name="elevationMeters">Elevation in metres; 0 gives 0.</param>
    public static double HorizonDipDegrees(double elevationMeters) =>
        Math.Sign(elevationMeters) * 0.0347 * Math.Sqrt(Math.Abs(elevationMeters));

    /// <summary>Calculates the six times for one date.</summary>
    /// <param name="coordinates">Location.</param>
    /// <param name="date">Calendar date at the location.</param>
    /// <param name="utcOffset">
    /// The location's UTC offset on that date (the caller resolves time
    /// zones and daylight saving; this library takes the offset as given).
    /// </param>
    /// <param name="options">
    /// Method, madhab, high-latitude rule and adjustments.
    /// Null means <see cref="PrayerCalculationOptions.BangladeshDefault"/>.
    /// </param>
    /// <returns>The six times, rounded to the nearest minute.</returns>
    /// <exception cref="ArgumentOutOfRangeException">UTC offset outside -14h..+14h.</exception>
    /// <exception cref="InvalidOperationException">
    /// Sunrise or sunset does not occur on this date (polar day/night), Asr's
    /// shadow altitude is never reached, or Fajr/Isha cannot be estimated
    /// because <see cref="HighLatitudeRule.None"/> was chosen and the sun
    /// never reaches the twilight angle.
    /// </exception>
    public static PrayerDayTimes Calculate(
        Coordinates coordinates,
        DateOnly date,
        TimeSpan utcOffset,
        PrayerCalculationOptions? options = null)
    {
        if (utcOffset < TimeSpan.FromHours(-14) || utcOffset > TimeSpan.FromHours(14))
        {
            throw new ArgumentOutOfRangeException(
                nameof(utcOffset), utcOffset, "UTC offset must be between -14 and +14 hours.");
        }

        options ??= PrayerCalculationOptions.BangladeshDefault;
        if (!double.IsFinite(options.ElevationMeters)
            || options.ElevationMeters < -500.0 || options.ElevationMeters > 9000.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.ElevationMeters), options.ElevationMeters,
                "Elevation must be between -500 and 9000 metres.");
        }

        if (options.IshraqMinutesAfterSunrise < 0 || options.IshraqMinutesAfterSunrise > 120)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.IshraqMinutesAfterSunrise),
                options.IshraqMinutesAfterSunrise,
                "Ishraq minutes after sunrise must be between 0 and 120.");
        }

        MethodParameters parameters = CalculationMethods.GetParameters(
            options.Method, options.IsRamadan, options.ManualParameters);

        var day = new DayCalculation(coordinates, date, utcOffset.TotalHours);

        double noon = day.SolarNoon();

        // Elevation dips the visible horizon: sunrise/sunset happen at a
        // deeper sun depression (earlier sunrise, later Maghrib). With the
        // Manual method this adds to the user's horizon angle; at the
        // default elevation 0 the altitude is exactly the method's.
        double sunriseSunsetAltitude = parameters.SunriseSunsetAltitudeDegrees
            - HorizonDipDegrees(options.ElevationMeters);
        double? sunrise = day.MorningEvent(sunriseSunsetAltitude, noon);
        double? sunset = day.EveningEvent(sunriseSunsetAltitude, noon);
        if (sunrise is null || sunset is null)
        {
            throw new InvalidOperationException(
                "Sunrise or sunset does not occur on this date at this latitude " +
                "(polar day or polar night); prayer times cannot be derived from " +
                "the sun here and need a convention this library does not impose.");
        }

        double shadowFactor = parameters.AsrShadowFactorOverride
            ?? (options.Madhab == Madhab.Hanafi ? 2.0 : 1.0);
        double? asr = day.AsrEvent(shadowFactor, noon);
        if (asr is null)
        {
            throw new InvalidOperationException(
                "The sun never climbs to the Asr shadow altitude on this date " +
                "at this latitude.");
        }

        double nightMinutes = 1440.0 - (sunset.Value - sunrise.Value);

        double? fajr = day.MorningEvent(-parameters.FajrAngle, noon);
        double? isha = parameters.IshaAngle.HasValue
            ? day.EveningEvent(-parameters.IshaAngle.Value, noon)
            : null;

        if (options.Method == CalculationMethod.MoonsightingCommittee)
        {
            (fajr, isha) = ApplyMoonsightingSeasonalRule(
                coordinates.Latitude, date, sunrise.Value, sunset.Value,
                nightMinutes, fajr, isha);
        }
        else if (options.HighLatitudeRule != HighLatitudeRule.None)
        {
            HighLatitudeRule rule = options.HighLatitudeRule == HighLatitudeRule.Automatic
                ? Math.Abs(coordinates.Latitude) > 48.0
                    ? HighLatitudeRule.OneSeventh
                    : HighLatitudeRule.MiddleOfNight
                : options.HighLatitudeRule;

            double fajrLimit = sunrise.Value
                - NightPortion(rule, parameters.FajrAngle, nightMinutes);
            fajr = fajr is null ? fajrLimit : Math.Max(fajr.Value, fajrLimit);

            if (parameters.IshaAngle.HasValue)
            {
                double ishaLimit = sunset.Value
                    + NightPortion(rule, parameters.IshaAngle.Value, nightMinutes);
                isha = isha is null ? ishaLimit : Math.Min(isha.Value, ishaLimit);
            }
        }

        if (parameters.IshaIntervalMinutes.HasValue)
        {
            // Interval Isha is anchored to the astronomical sunset, before
            // any minute adjustments; a manual Maghrib shift does not move it.
            isha = sunset.Value + parameters.IshaIntervalMinutes.Value;
        }

        if (fajr is null || isha is null)
        {
            throw new InvalidOperationException(
                "The sun never reaches the Fajr/Isha twilight angle on this date " +
                "at this latitude, and no high-latitude estimation rule was selected.");
        }

        double[] rawMinutes =
        {
            fajr.Value, sunrise.Value, noon, asr.Value, sunset.Value, isha.Value,
        };

        var midnight = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), utcOffset);
        var times = new DateTimeOffset[rawMinutes.Length];
        for (int i = 0; i < rawMinutes.Length; i++)
        {
            var prayer = (Prayer)i;
            double minutes = rawMinutes[i]
                + parameters.MethodAdjustments.For(prayer)
                + (prayer == Prayer.Sunrise
                    ? -options.PrecautionMinutes
                    : options.PrecautionMinutes)
                + options.ManualAdjustments.For(prayer);

            double rounded = Math.Round(minutes, MidpointRounding.AwayFromZero);
            times[i] = midnight.AddMinutes(rounded);
        }

        return new PrayerDayTimes(
            date, times[0], times[1], times[2], times[3], times[4], times[5])
        {
            IshraqMinutesAfterSunrise = options.IshraqMinutesAfterSunrise,
        };
    }

    /// <summary>
    /// The next prayer after <paramref name="now"/>, looking into tomorrow
    /// when today's times have all passed, with the countdown to it.
    /// A prayer exactly at <paramref name="now"/> counts as current, not next.
    /// </summary>
    /// <param name="coordinates">Location.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="utcOffset">The location's UTC offset (also used for tomorrow).</param>
    /// <param name="options">Calculation options; null means the Bangladesh default.</param>
    /// <param name="includeSunrise">
    /// When true (default) Sunrise counts as a "next" marker; when false only
    /// the five prayers count.
    /// </param>
    public static NextPrayerResult GetNextPrayer(
        Coordinates coordinates,
        DateTimeOffset now,
        TimeSpan utcOffset,
        PrayerCalculationOptions? options = null,
        bool includeSunrise = true)
    {
        DateOnly today = DateOnly.FromDateTime(now.ToOffset(utcOffset).DateTime);
        PrayerDayTimes todayTimes = Calculate(coordinates, today, utcOffset, options);

        NextPrayerResult? next = todayTimes.NextAfter(now, includeSunrise);
        if (next is not null)
        {
            return next;
        }

        PrayerDayTimes tomorrowTimes =
            Calculate(coordinates, today.AddDays(1), utcOffset, options);
        foreach ((Prayer prayer, DateTimeOffset time) in tomorrowTimes.All)
        {
            if (!includeSunrise && prayer == Prayer.Sunrise)
            {
                continue;
            }

            if (time > now)
            {
                return new NextPrayerResult(prayer, time, time - now, IsTomorrow: true);
            }
        }

        // Unreachable in practice: tomorrow's Isha is always after now.
        throw new InvalidOperationException("No upcoming prayer time could be determined.");
    }

    /// <summary>
    /// The waqt in progress at <paramref name="now"/>, with how much of it
    /// has elapsed and how much remains. Waqt boundaries: Fajr ends at
    /// Sunrise, Dhuhr at Asr, Asr at Maghrib, Maghrib at Isha, and Isha at
    /// the next Fajr (so before Fajr the running waqt is yesterday's Isha).
    /// Returns null between Sunrise and Dhuhr, when no fard waqt is running.
    /// </summary>
    /// <param name="coordinates">Location.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="utcOffset">The location's UTC offset.</param>
    /// <param name="options">Calculation options; null means the Bangladesh default.</param>
    public static CurrentWaqtResult? GetCurrentWaqt(
        Coordinates coordinates,
        DateTimeOffset now,
        TimeSpan utcOffset,
        PrayerCalculationOptions? options = null)
    {
        DateOnly today = DateOnly.FromDateTime(now.ToOffset(utcOffset).DateTime);
        PrayerDayTimes yesterday = Calculate(coordinates, today.AddDays(-1), utcOffset, options);
        PrayerDayTimes todayTimes = Calculate(coordinates, today, utcOffset, options);
        PrayerDayTimes tomorrow = Calculate(coordinates, today.AddDays(1), utcOffset, options);

        (Prayer Prayer, DateTimeOffset Start, DateTimeOffset End)[] waqts =
        {
            (Prayer.Isha, yesterday.Isha, todayTimes.Fajr),
            (Prayer.Fajr, todayTimes.Fajr, todayTimes.Sunrise),
            (Prayer.Dhuhr, todayTimes.Dhuhr, todayTimes.Asr),
            (Prayer.Asr, todayTimes.Asr, todayTimes.Maghrib),
            (Prayer.Maghrib, todayTimes.Maghrib, todayTimes.Isha),
            (Prayer.Isha, todayTimes.Isha, tomorrow.Fajr),
        };

        foreach ((Prayer prayer, DateTimeOffset start, DateTimeOffset end) in waqts)
        {
            if (now >= start && now < end)
            {
                return new CurrentWaqtResult(
                    prayer, start, end, now - start, end - now);
            }
        }

        return null; // Sunrise-to-Dhuhr gap: no fard waqt running.
    }

    /// <summary>
    /// Resolves a display countdown in the requested
    /// <see cref="CountdownMode"/>: time until the next prayer begins, or
    /// time left in the current waqt (falling back to next-prayer during
    /// the Sunrise-to-Dhuhr gap, as the macOS app does). Sunrise itself
    /// never counts as the "next prayer" here.
    /// </summary>
    /// <param name="coordinates">Location.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="utcOffset">The location's UTC offset.</param>
    /// <param name="options">Calculation options; null means the Bangladesh default.</param>
    /// <param name="mode">Which countdown to resolve.</param>
    public static CountdownResult GetCountdown(
        Coordinates coordinates,
        DateTimeOffset now,
        TimeSpan utcOffset,
        PrayerCalculationOptions? options = null,
        CountdownMode mode = CountdownMode.NextPrayer)
    {
        if (mode == CountdownMode.CurrentWaqt)
        {
            CurrentWaqtResult? current = GetCurrentWaqt(coordinates, now, utcOffset, options);
            if (current is not null)
            {
                return new CountdownResult(
                    RequestedMode: mode,
                    EffectiveMode: CountdownMode.CurrentWaqt,
                    Prayer: current.Prayer,
                    Remaining: current.Remaining,
                    Elapsed: current.Elapsed,
                    WaqtStart: current.Start,
                    WaqtEnd: current.End);
            }
            // Gap with no running waqt: fall through to next-prayer.
        }

        NextPrayerResult next = GetNextPrayer(
            coordinates, now, utcOffset, options, includeSunrise: false);
        return new CountdownResult(
            RequestedMode: mode,
            EffectiveMode: CountdownMode.NextPrayer,
            Prayer: next.Prayer,
            Remaining: next.Remaining,
            Elapsed: null,
            WaqtStart: null,
            WaqtEnd: next.Time);
    }

    /// <summary>Share of the night a high-latitude rule allows for twilight.</summary>
    private static double NightPortion(HighLatitudeRule rule, double angle, double nightMinutes) =>
        rule switch
        {
            HighLatitudeRule.AngleBased => angle / 60.0 * nightMinutes,
            HighLatitudeRule.MiddleOfNight => nightMinutes / 2.0,
            HighLatitudeRule.OneSeventh => nightMinutes / 7.0,
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Unknown high-latitude rule."),
        };

    /// <summary>
    /// Moonsighting Committee rule: Fajr is the later of the 18-degree time
    /// and sunrise minus the seasonal twilight length; Isha is the earlier
    /// of the 18-degree time and sunset plus the seasonal length. At
    /// |latitude| &gt;= 55 both use one-seventh of the night instead.
    /// </summary>
    private static (double Fajr, double Isha) ApplyMoonsightingSeasonalRule(
        double latitude, DateOnly date, double sunrise, double sunset,
        double nightMinutes, double? fajr, double? isha)
    {
        if (Math.Abs(latitude) >= 55.0)
        {
            return (sunrise - nightMinutes / 7.0, sunset + nightMinutes / 7.0);
        }

        double seasonalFajr = sunrise - SeasonalTwilightMinutes(latitude, date, fajr: true);
        double seasonalIsha = sunset + SeasonalTwilightMinutes(latitude, date, fajr: false);
        return (
            fajr is null ? seasonalFajr : Math.Max(fajr.Value, seasonalFajr),
            isha is null ? seasonalIsha : Math.Min(isha.Value, seasonalIsha));
    }

    /// <summary>
    /// The Moonsighting Committee's published seasonal twilight length, in
    /// minutes before sunrise (Fajr) or after sunset (Isha, general shafaq),
    /// as a piecewise-linear function of latitude and day of the solar year
    /// (counted from the December solstice in the northern hemisphere and
    /// the June solstice in the southern). Coefficients are the committee's
    /// published observation-fitted values.
    /// </summary>
    private static double SeasonalTwilightMinutes(double latitude, DateOnly date, bool fajr)
    {
        double absLatitude = Math.Abs(latitude);
        double a, b, c, d;
        if (fajr)
        {
            a = 75.0 + 28.65 / 55.0 * absLatitude;
            b = 75.0 + 19.44 / 55.0 * absLatitude;
            c = 75.0 + 32.74 / 55.0 * absLatitude;
            d = 75.0 + 48.10 / 55.0 * absLatitude;
        }
        else
        {
            a = 75.0 + 25.60 / 55.0 * absLatitude;
            b = 75.0 + 2.05 / 55.0 * absLatitude;
            c = 75.0 - 9.21 / 55.0 * absLatitude;
            d = 75.0 + 6.14 / 55.0 * absLatitude;
        }

        int dayOfYear = date.DayOfYear;
        int daysSinceSolstice;
        if (latitude >= 0.0)
        {
            daysSinceSolstice = dayOfYear + 10;
            if (daysSinceSolstice >= 365)
            {
                daysSinceSolstice -= 365;
            }
        }
        else
        {
            daysSinceSolstice = dayOfYear - 172;
            if (daysSinceSolstice < 0)
            {
                daysSinceSolstice += 365;
            }
        }

        int dyy = daysSinceSolstice;
        if (dyy < 91)
        {
            return a + (b - a) / 91.0 * dyy;
        }

        if (dyy < 137)
        {
            return b + (c - b) / 46.0 * (dyy - 91);
        }

        if (dyy < 183)
        {
            return c + (d - c) / 46.0 * (dyy - 137);
        }

        if (dyy < 229)
        {
            return d + (c - d) / 46.0 * (dyy - 183);
        }

        if (dyy < 275)
        {
            return c + (b - c) / 46.0 * (dyy - 229);
        }

        return b + (a - b) / 91.0 * (dyy - 275);
    }

    /// <summary>
    /// One day's solar geometry at one location. All event times are minutes
    /// after local midnight (may fall outside 0..1440 in extreme cases).
    /// Each event is refined three times so the sun's declination and the
    /// equation of time are evaluated at the event's own moment.
    /// </summary>
    private sealed class DayCalculation
    {
        private readonly Coordinates _coordinates;
        private readonly DateOnly _date;
        private readonly double _utcOffsetHours;

        public DayCalculation(Coordinates coordinates, DateOnly date, double utcOffsetHours)
        {
            _coordinates = coordinates;
            _date = date;
            _utcOffsetHours = utcOffsetHours;
        }

        private (double Declination, double EquationOfTime) SunAt(double localMinutes)
        {
            double utcHours = localMinutes / 60.0 - _utcOffsetHours;
            double julianDay = SolarPosition.JulianDay(_date, utcHours);
            return SolarPosition.At(julianDay);
        }

        /// <summary>Solar noon (transit) in local minutes after midnight.</summary>
        public double SolarNoon() => Refine(720.0, Transit)!.Value;

        private double? Transit(double guessLocalMinutes)
        {
            double equationOfTime = SunAt(guessLocalMinutes).EquationOfTime;
            return 720.0 - equationOfTime - 4.0 * _coordinates.Longitude
                   + 60.0 * _utcOffsetHours;
        }

        /// <summary>
        /// Minutes from solar noon until the sun's centre reaches
        /// <paramref name="altitudeDegrees"/>, or null when it never does.
        /// </summary>
        private double? HourAngleMinutes(double altitudeDegrees, double guessLocalMinutes)
        {
            double declination = SunAt(guessLocalMinutes).Declination;
            double phi = SolarPosition.DegreesToRadians(_coordinates.Latitude);
            double delta = SolarPosition.DegreesToRadians(declination);
            double cosHourAngle =
                (Math.Sin(SolarPosition.DegreesToRadians(altitudeDegrees))
                 - Math.Sin(phi) * Math.Sin(delta))
                / (Math.Cos(phi) * Math.Cos(delta));

            if (cosHourAngle < -1.0 || cosHourAngle > 1.0)
            {
                return null;
            }

            return 4.0 * SolarPosition.RadiansToDegrees(Math.Acos(cosHourAngle));
        }

        /// <summary>Morning event at a target sun altitude, or null if never reached.</summary>
        public double? MorningEvent(double altitudeDegrees, double noon) =>
            Refine(noon - 360.0, guess =>
            {
                double? hourAngle = HourAngleMinutes(altitudeDegrees, guess);
                return hourAngle is null ? null : Transit(guess) - hourAngle;
            });

        /// <summary>Evening event at a target sun altitude, or null if never reached.</summary>
        public double? EveningEvent(double altitudeDegrees, double noon) =>
            Refine(noon + 360.0, guess =>
            {
                double? hourAngle = HourAngleMinutes(altitudeDegrees, guess);
                return hourAngle is null ? null : Transit(guess) + hourAngle;
            });

        /// <summary>
        /// Asr: the sun altitude at which a vertical object's shadow is
        /// <paramref name="shadowFactor"/> times its length plus its noon
        /// shadow, converted to a time after solar noon.
        /// </summary>
        public double? AsrEvent(double shadowFactor, double noon) =>
            Refine(noon + 180.0, guess =>
            {
                double declination = SunAt(guess).Declination;
                double altitude = SolarPosition.RadiansToDegrees(Math.Atan(
                    1.0 / (shadowFactor
                           + Math.Tan(SolarPosition.DegreesToRadians(
                               Math.Abs(_coordinates.Latitude - declination))))));
                double? hourAngle = HourAngleMinutes(altitude, guess);
                return hourAngle is null ? null : Transit(guess) + hourAngle;
            });

        private static double? Refine(double guess, Func<double, double?> step)
        {
            double value = guess;
            for (int i = 0; i < 3; i++)
            {
                double? next = step(value);
                if (next is null)
                {
                    return null;
                }

                value = next.Value;
            }

            return value;
        }
    }
}
