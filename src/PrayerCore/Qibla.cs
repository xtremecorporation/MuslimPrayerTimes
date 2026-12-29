using System;

namespace PrayerCore;

/// <summary>
/// Qibla direction and distance to the Kaaba in Makkah, computed on a
/// spherical Earth with the standard great-circle formulas. The bearing is
/// the initial bearing of the great circle through the observer and the
/// Kaaba, which is the direction faced in prayer; the distance is the
/// haversine great-circle distance.
/// </summary>
public static class Qibla
{
    /// <summary>Mean Earth radius in kilometres, used for the distance.</summary>
    public const double EarthRadiusKilometers = 6371.0088;

    /// <summary>Position of the Kaaba in Makkah (21.4225° N, 39.8262° E).</summary>
    public static Coordinates Kaaba { get; } = new(21.4225, 39.8262);

    /// <summary>
    /// Initial great-circle bearing from <paramref name="from"/> to the
    /// Kaaba, in degrees clockwise from true north, normalised to
    /// 0 (inclusive) to 360 (exclusive): 0 is north, 90 east, 180 south
    /// and 270 west. At the Kaaba itself the bearing is undefined and
    /// this returns 0.
    /// </summary>
    /// <param name="from">The observer's position.</param>
    /// <returns>The qibla bearing in degrees, 0 to just under 360.</returns>
    public static double BearingDegrees(Coordinates from)
    {
        double phi1 = SolarPosition.DegreesToRadians(from.Latitude);
        double phi2 = SolarPosition.DegreesToRadians(Kaaba.Latitude);
        double deltaLambda =
            SolarPosition.DegreesToRadians(Kaaba.Longitude - from.Longitude);

        double y = Math.Sin(deltaLambda) * Math.Cos(phi2);
        double x = Math.Cos(phi1) * Math.Sin(phi2)
                   - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(deltaLambda);

        double bearing = SolarPosition.RadiansToDegrees(Math.Atan2(y, x));
        double result = bearing % 360.0;
        return result < 0.0 ? result + 360.0 : result;
    }

    /// <summary>
    /// Great-circle (haversine) distance from <paramref name="from"/> to
    /// the Kaaba, in kilometres, on a sphere of
    /// <see cref="EarthRadiusKilometers"/> radius. Zero at the Kaaba.
    /// </summary>
    /// <param name="from">The observer's position.</param>
    /// <returns>The distance to the Kaaba in kilometres.</returns>
    public static double DistanceKilometers(Coordinates from)
    {
        double phi1 = SolarPosition.DegreesToRadians(from.Latitude);
        double phi2 = SolarPosition.DegreesToRadians(Kaaba.Latitude);
        double deltaPhi =
            SolarPosition.DegreesToRadians(Kaaba.Latitude - from.Latitude);
        double deltaLambda =
            SolarPosition.DegreesToRadians(Kaaba.Longitude - from.Longitude);

        double sinHalfPhi = Math.Sin(deltaPhi / 2.0);
        double sinHalfLambda = Math.Sin(deltaLambda / 2.0);
        double a = sinHalfPhi * sinHalfPhi
                   + Math.Cos(phi1) * Math.Cos(phi2)
                     * sinHalfLambda * sinHalfLambda;

        // Clamp against rounding pushing a fractionally outside 0..1
        // (near-identical or near-antipodal points) before the square root.
        a = Math.Clamp(a, 0.0, 1.0);
        return 2.0 * EarthRadiusKilometers * Math.Asin(Math.Sqrt(a));
    }
}
