using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Location settings: country (flag + search), city (search), manual coordinates,
/// timezone, and Windows auto-detect. Choosing a country applies its default
/// calculation method, madhab and timezone (changeable afterwards in Calculation).
/// </summary>
public sealed partial class LocationPage : Page
{
    private bool _loading = true;
    private Country? _selectedCountry;

    public LocationPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _loading = true;
        var settings = AppServices.Settings.Current;

        ModeAutomatic.IsChecked = settings.LocationMode == LocationMode.Automatic;
        ModeManual.IsChecked = settings.LocationMode == LocationMode.Manual;
        ElevationBox.Value = settings.ElevationMeters;
        TzFollowSystem.IsChecked = settings.TimeZoneMode == TimeZoneMode.FollowSystem;
        TzExplicit.IsChecked = settings.TimeZoneMode == TimeZoneMode.Explicit;
        HijriAdjustmentBox.Value = settings.HijriAdjustmentDays;
        UpdateHijriPreview();
        _selectedCountry = AppServices.Data.CountryByCode(settings.CountryCode);
        RefreshCountryList("");
        RefreshCityList("");
        LatitudeBox.Value = settings.Latitude;
        LongitudeBox.Value = settings.Longitude;

        var zones = TimeZoneInfo.GetSystemTimeZones().Select(z => z.Id).ToList();
        if (!zones.Contains(settings.TimeZoneId)) zones.Insert(0, settings.TimeZoneId);
        TimeZoneCombo.ItemsSource = zones;
        TimeZoneCombo.SelectedItem = settings.TimeZoneId;

        UpdateCurrentLocationBar();
        AppServices.Loc.Apply(this);
        _loading = false;
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        // Automatic -> Manual keeps the detected coordinates (parity).
        AppServices.Settings.Current.LocationMode =
            ModeAutomatic.IsChecked == true ? LocationMode.Automatic : LocationMode.Manual;
        AppServices.Settings.Save();
    }

    private void TzMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var settings = AppServices.Settings.Current;
        settings.TimeZoneMode = TzFollowSystem.IsChecked == true
            ? TimeZoneMode.FollowSystem
            : TimeZoneMode.Explicit;
        if (settings.TimeZoneMode == TimeZoneMode.FollowSystem)
            settings.TimeZoneId = TimeZoneInfo.Local.Id;
        AppServices.Settings.Save();
        _loading = true;
        TimeZoneCombo.SelectedItem = settings.TimeZoneId;
        _loading = false;
        UpdateCurrentLocationBar();
    }

    private void ElevationBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.ElevationMeters = args.NewValue;
        AppServices.Settings.Save();
    }

    private void HijriAdjustmentBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.HijriAdjustmentDays =
            Math.Clamp((int)Math.Round(args.NewValue), -2, 2);
        AppServices.Settings.Save();
        UpdateHijriPreview();
    }

    private void UpdateHijriPreview()
    {
        var settings = AppServices.Settings.Current;
        HijriPreviewText.Text = AppServices.Loc.Format("location.hijriToday",
            Helpers.HijriDate.Format(
                AppServices.Schedule.NowAtLocation, settings.HijriAdjustmentDays,
                AppServices.Loc));
    }

    private void UpdateCurrentLocationBar()
    {
        var settings = AppServices.Settings.Current;
        CurrentLocationBar.Title = AppServices.Loc.Get("location.current");
        CurrentLocationBar.Message =
            $"{settings.LocationDisplay}  •  {settings.Latitude:F4}, {settings.Longitude:F4}  •  {settings.TimeZoneId}";

        // Warn when timezone and longitude disagree wildly (parity).
        try
        {
            var offsetHours = AppServices.Schedule.TimeZone
                .GetUtcOffset(DateTimeOffset.Now).TotalHours;
            var solarHours = settings.Longitude / 15.0;
            var mismatch = Math.Abs(offsetHours - solarHours) > 2.5;
            MismatchBar.IsOpen = mismatch;
            if (mismatch)
            {
                MismatchBar.Title = AppServices.Loc.Get("location.mismatch.title");
                MismatchBar.Message = AppServices.Loc.Get("location.mismatch.body");
            }
        }
        catch { MismatchBar.IsOpen = false; }
    }

    private void RefreshCountryList(string query)
    {
        var countries = AppServices.Data.Countries
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                        c.Code.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        CountryList.ItemsSource = countries;
        if (_selectedCountry is not null)
            CountryList.SelectedItem = countries.FirstOrDefault(c => c.Code == _selectedCountry.Code);
    }

    private void RefreshCityList(string query)
    {
        if (_selectedCountry is null)
        {
            CityList.ItemsSource = null;
            CityCountText.Text = AppServices.Loc.Get("location.city.chooseCountryFirst");
            return;
        }

        var all = AppServices.Data.CitiesOf(_selectedCountry.Code);
        var filtered = all
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Take(200)
            .ToList();
        CityList.ItemsSource = filtered;
        CityCountText.Text = AppServices.Loc.Format("location.city.count", filtered.Count, all.Count);

        var settings = AppServices.Settings.Current;
        CityList.SelectedItem = filtered.FirstOrDefault(c => c.Name == settings.CityName);
    }

    private void CountrySearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        _loading = true;           // list refill must not re-apply country defaults
        RefreshCountryList(CountrySearch.Text.Trim());
        _loading = false;
    }

    private void CountryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CountryList.SelectedItem is not Country country) return;
        _selectedCountry = country;

        var settings = AppServices.Settings.Current;
        settings.CountryCode = country.Code;
        settings.CountryName = country.Name;
        // Country defaults: method, madhab, timezone (plan: setup step 1).
        if (!string.IsNullOrWhiteSpace(country.Method))
            settings.CalculationMethodId = CalculationMethods.ById(country.Method).Id;
        if (Enum.TryParse<Madhab>(country.Madhab, ignoreCase: true, out var madhab))
            settings.Madhab = madhab;
        if (!string.IsNullOrWhiteSpace(country.Timezone))
            settings.TimeZoneId = country.Timezone;
        AppServices.Settings.Save();

        CountryNote.Visibility = Visibility.Visible;
        CountryNote.Text = AppServices.Loc.Format("location.country.defaultsApplied",
            CalculationMethods.ById(settings.CalculationMethodId).DisplayName,
            settings.Madhab.ToString(), settings.TimeZoneId);

        _loading = true;
        TimeZoneCombo.SelectedItem = settings.TimeZoneId;
        RefreshCityList(CitySearch.Text.Trim());
        _loading = false;
        UpdateCurrentLocationBar();
    }

    private void CitySearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        _loading = true;
        RefreshCityList(CitySearch.Text.Trim());
        _loading = false;
    }

    private void CityList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CityList.SelectedItem is not City city) return;
        var settings = AppServices.Settings.Current;
        settings.CityName = city.Name;
        settings.Latitude = city.Lat;
        settings.Longitude = city.Lon;
        settings.UseAutoLocation = false;
        if (!string.IsNullOrWhiteSpace(city.Timezone))
            settings.TimeZoneId = city.Timezone;
        AppServices.Settings.Save();

        _loading = true;
        LatitudeBox.Value = city.Lat;
        LongitudeBox.Value = city.Lon;
        TimeZoneCombo.SelectedItem = settings.TimeZoneId;
        _loading = false;
        UpdateCurrentLocationBar();
    }

    private void Coordinates_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        var settings = AppServices.Settings.Current;
        settings.Latitude = Math.Clamp(LatitudeBox.Value, -90, 90);
        settings.Longitude = Math.Clamp(LongitudeBox.Value, -180, 180);
        settings.UseAutoLocation = false;
        AppServices.Settings.Save();
        UpdateCurrentLocationBar();
    }

    private void TimeZoneCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TimeZoneCombo.SelectedItem is not string zone) return;
        AppServices.Settings.Current.TimeZoneId = zone;
        AppServices.Settings.Save();
        UpdateCurrentLocationBar();
    }

    private async void DetectButton_Click(object sender, RoutedEventArgs e)
    {
        var loc = AppServices.Loc;
        DetectButton.IsEnabled = false;
        DetectProgress.Visibility = Visibility.Visible;
        DetectProgress.IsActive = true;
        DetectStatus.Text = loc.Get("location.detecting");
        try
        {
            var (result, latitude, longitude) = await LocationService.DetectAsync();
            if (result == LocationService.DetectResult.Success)
            {
                var settings = AppServices.Settings.Current;
                var nearest = AppServices.Data.NearestCity(latitude, longitude);
                settings.Latitude = latitude;
                settings.Longitude = longitude;
                settings.UseAutoLocation = true;
                settings.LocationMode = LocationMode.Automatic;
                // Auto-detect locks the timezone to the detected place (parity).
                settings.TimeZoneMode = TimeZoneMode.Explicit;
                settings.TimeZoneId = nearest?.Timezone ?? TimeZoneInfo.Local.Id;

                if (nearest is not null)
                {
                    settings.CityName = nearest.Name;
                    var country = AppServices.Data.CountryByCode(nearest.Country);
                    if (country is not null)
                    {
                        settings.CountryCode = country.Code;
                        settings.CountryName = country.Name;
                        _selectedCountry = country;
                    }
                }
                AppServices.Settings.Save();
                DetectStatus.Text = loc.Format("location.detected",
                    settings.LocationDisplay, latitude.ToString("F4"), longitude.ToString("F4"));
                Load();
            }
            else
            {
                DetectStatus.Text = loc.Get(result == LocationService.DetectResult.Denied
                    ? "location.detectDenied"
                    : "location.detectUnavailable");
            }
        }
        finally
        {
            DetectButton.IsEnabled = true;
            DetectProgress.IsActive = false;
            DetectProgress.Visibility = Visibility.Collapsed;
        }
    }
}
