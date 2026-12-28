using System;

namespace PrayerCore;

/// <summary>
/// Low-precision solar position after the standard NOAA formulas
/// (mean longitude and anomaly, equation of centre, apparent longitude,
/// corrected obliquity), written from the published equations.
/// Accuracy is about an arcminute, far finer than the one-minute rounding
/// of the final prayer times.
/// </summary>
internal static class SolarPosition
{
    /// <summary>
    /// Julian day for a Gregorian calendar date at a UTC time of day.
    /// <paramref name="utcHours"/> may fall outside 0..24; the result is
    /// still the correct instant.
    /// </summary>
    public static double JulianDay(DateOnly date, double utcHours)
    {
        int year = date.Year;
        int month = date.Month;
        if (month <= 2)
        {
            year -= 1;
            month += 12;
        }

        int a = year / 100;
        int b = 2 - a + a / 4;
        double jd = (int)(365.25 * (year + 4716))
                    + (int)(30.6001 * (month + 1))
                    + date.Day + b - 1524.5;
        return jd + utcHours / 24.0;
    }

    /// <summary>
    /// Sun declination (degrees, north positive) and equation of time
    /// (minutes; apparent solar time minus mean solar time) at a Julian day.
    /// </summary>
    public static (double DeclinationDegrees, double EquationOfTimeMinutes) At(double julianDay)
    {
        double t = (julianDay - 2451545.0) / 36525.0; // Julian centuries since J2000.0

        double meanLongitude = NormalizeDegrees(
            280.46646 + t * (36000.76983 + 0.0003032 * t));
        double meanAnomaly = 357.52911 + t * (35999.05029 - 0.0001537 * t);
        double eccentricity = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);

        double m = DegreesToRadians(meanAnomaly);
        double equationOfCentre =
            (1.914602 - t * (0.004817 + 0.000014 * t)) * Math.Sin(m)
            + (0.019993 - 0.000101 * t) * Math.Sin(2.0 * m)
            + 0.000289 * Math.Sin(3.0 * m);
        double trueLongitude = meanLongitude + equationOfCentre;

        double omega = 125.04 - 1934.136 * t;
        double apparentLongitude =
            trueLongitude - 0.00569 - 0.00478 * Math.Sin(DegreesToRadians(omega));

        double meanObliquity = 23.0
            + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
        double obliquity = meanObliquity + 0.00256 * Math.Cos(DegreesToRadians(omega));

        double declination = RadiansToDegrees(Math.Asin(
            Math.Sin(DegreesToRadians(obliquity))
            * Math.Sin(DegreesToRadians(apparentLongitude))));

        double varY = Math.Pow(Math.Tan(DegreesToRadians(obliquity) / 2.0), 2.0);
        double l0 = DegreesToRadians(meanLongitude);
        double equationOfTime = 4.0 * RadiansToDegrees(
            varY * Math.Sin(2.0 * l0)
            - 2.0 * eccentricity * Math.Sin(m)
            + 4.0 * eccentricity * varY * Math.Sin(m) * Math.Cos(2.0 * l0)
            - 0.5 * varY * varY * Math.Sin(4.0 * l0)
            - 1.25 * eccentricity * eccentricity * Math.Sin(2.0 * m));

        return (declination, equationOfTime);
    }

    public static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;

    public static double RadiansToDegrees(double radians) => radians * 180.0 / Math.PI;

    private static double NormalizeDegrees(double degrees)
    {
        double result = degrees % 360.0;
        return result < 0.0 ? result + 360.0 : result;
    }
}
