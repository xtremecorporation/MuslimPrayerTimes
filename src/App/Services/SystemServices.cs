using Microsoft.Win32;
using Windows.Devices.Geolocation;

namespace PrayerTimes.App.Services;

/// <summary>
/// Auto-start at Windows sign-in. Unpackaged apps cannot use the packaged StartupTask
/// API, so this uses the classic per-user Run registry key (no admin rights needed).
/// Velopack keeps the exe path stable across updates (...\<PackId>\current\...),
/// so the registered path stays valid.
/// </summary>
public static class AutoStartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(AppInfo.AutoStartValueName) is string;
        }
        catch { return false; }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                    key.SetValue(AppInfo.AutoStartValueName, $"\"{exePath}\" --tray");
            }
            else
            {
                key.DeleteValue(AppInfo.AutoStartValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Registry write failed (policy etc.) — the setting stays as the user chose;
            // the app simply will not auto-start. Never crash over this.
        }
    }
}

/// <summary>
/// Windows location service (auto-detect). Permission is requested from the user;
/// coordinates stay on the device and are only used for the prayer calculation.
/// </summary>
public static class LocationService
{
    public enum DetectResult { Success, Denied, Unavailable, Error }

    public static async Task<(DetectResult Result, double Latitude, double Longitude)> DetectAsync()
    {
        try
        {
            var access = await Geolocator.RequestAccessAsync();
            if (access != GeolocationAccessStatus.Allowed)
                return (DetectResult.Denied, 0, 0);

            var geolocator = new Geolocator { DesiredAccuracyInMeters = 1000 };
            var position = await geolocator.GetGeopositionAsync(
                maximumAge: TimeSpan.FromMinutes(10),
                timeout: TimeSpan.FromSeconds(20));
            var coordinate = position.Coordinate.Point.Position;
            return (DetectResult.Success, coordinate.Latitude, coordinate.Longitude);
        }
        catch (UnauthorizedAccessException)
        {
            return (DetectResult.Denied, 0, 0);
        }
        catch
        {
            return (DetectResult.Unavailable, 0, 0);
        }
    }
}
