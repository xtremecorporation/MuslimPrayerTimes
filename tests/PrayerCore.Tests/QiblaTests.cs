using Xunit;

namespace PrayerCore.Tests;

/// <summary>
/// Qibla bearing and distance against independently computed great-circle
/// values (initial bearing and haversine distance to the Kaaba at
/// 21.4225, 39.8262, Earth radius 6371.0088 km). Expected bearings:
/// Dhaka 277.57, London 118.99, New York 58.48 degrees; Dhaka distance
/// about 5172 km.
/// </summary>
public class QiblaTests
{
    [Theory]
    [InlineData(23.8103, 90.4125, 277.6)]   // Dhaka
    [InlineData(51.5074, -0.1278, 119.0)]   // London
    [InlineData(40.7128, -74.0060, 58.5)]   // New York
    public void BearingDegrees_KnownCities_MatchesGreatCircle(
        double latitude, double longitude, double expectedDegrees)
    {
        double bearing = Qibla.BearingDegrees(new Coordinates(latitude, longitude));

        Assert.InRange(bearing, expectedDegrees - 0.5, expectedDegrees + 0.5);
    }

    [Fact]
    public void BearingDegrees_DueNorthOfKaaba_Is180()
    {
        // Same longitude as the Kaaba, ten degrees further north: the
        // Kaaba lies due south.
        var northOfKaaba = new Coordinates(Qibla.Kaaba.Latitude + 10.0, Qibla.Kaaba.Longitude);

        double bearing = Qibla.BearingDegrees(northOfKaaba);

        Assert.InRange(bearing, 179.999, 180.001);
    }

    [Fact]
    public void BearingDegrees_AlwaysNormalisedTo0To360()
    {
        // A spread of positions, including the southern hemisphere and
        // both sides of the antimeridian.
        var positions = new[]
        {
            new Coordinates(23.8103, 90.4125),    // Dhaka
            new Coordinates(-33.8688, 151.2093),  // Sydney
            new Coordinates(-22.9068, -43.1729),  // Rio de Janeiro
            new Coordinates(64.1466, -21.9426),   // Reykjavik
            new Coordinates(1.3521, 103.8198),    // Singapore
            new Coordinates(35.6762, 139.6503),   // Tokyo
        };

        foreach (Coordinates position in positions)
        {
            double bearing = Qibla.BearingDegrees(position);
            Assert.InRange(bearing, 0.0, 360.0);
            Assert.True(bearing < 360.0, $"bearing {bearing} must be below 360");
        }
    }

    [Fact]
    public void DistanceKilometers_FromDhaka_IsAbout5172Km()
    {
        double distance = Qibla.DistanceKilometers(new Coordinates(23.8103, 90.4125));

        Assert.InRange(distance, 5100.0, 5250.0);
    }

    [Fact]
    public void DistanceKilometers_AtKaaba_IsZero()
    {
        Assert.Equal(0.0, Qibla.DistanceKilometers(Qibla.Kaaba));
    }
}
