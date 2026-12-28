using System;

namespace PrayerCore;

/// <summary>A geographic position in decimal degrees.</summary>
public readonly record struct Coordinates
{
    /// <summary>Creates a position, validating the ranges.</summary>
    /// <param name="latitude">Latitude in degrees, -90 (south pole) to 90 (north pole).</param>
    /// <param name="longitude">Longitude in degrees, -180 to 180, east positive.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is NaN, infinite, or out of range.</exception>
    public Coordinates(double latitude, double longitude)
    {
        if (!double.IsFinite(latitude) || latitude < -90.0 || latitude > 90.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(latitude), latitude, "Latitude must be between -90 and 90 degrees.");
        }

        if (!double.IsFinite(longitude) || longitude < -180.0 || longitude > 180.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(longitude), longitude, "Longitude must be between -180 and 180 degrees.");
        }

        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>Latitude in degrees, north positive.</summary>
    public double Latitude { get; }

    /// <summary>Longitude in degrees, east positive.</summary>
    public double Longitude { get; }
}
