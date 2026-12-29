using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views;

/// <summary>
/// First-run setup wizard: Rayhan's Country (flags+search) -> Language -> City
/// steps first, then the seven macOS onboarding steps in the same order
/// (Welcome, Location, Calculation, Notifications, Display, Focus, Done) —
/// docs/parity.md section 4. Branded rail with step tracker; every control
/// writes straight to settings, so closing midway keeps the choices.
/// Skip setup / Back / Continue / Get Started / Finish.
/// </summary>
public sealed partial class SetupWizardWindow : Window
{
    private const int StepCount = 10;
    private int _step; // 0 country 1 language 2 city 3 welcome 4 location
                       // 5 calculation 6 notifications 7 display 8 focus 9 done
    private List<SoundOption> _wizardSoundOptions = new();
    private Country? _country;
    private City? _city;
    private LanguageInfo? _language;
    private List<LanguageInfo> _languageOptions = new();
    private bool _manualCoordinates;
    private bool _loading = true;

    public event EventHandler? Completed;

    public SetupWizardWindow()
    {
        InitializeComponent();
        WindowHelpers.Configure(this, AppInfo.AppName, 920, 740, resizable: false);
        AppServices.PickerWindowHandle = WindowHelpers.Handle(this);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
            AppIconImage.Source = new BitmapImage(new Uri(iconPath));

        RefreshCountryList("");
        InitLaterSteps();
        UpdateStepUi();
        _loading = false;
    }

    // ------------------------------------------------------------------ steps

    private static readonly string[] StepKeys =
    {
        "country", "language", "city", "welcome", "location",
        "calculation", "notifications", "display", "focus", "done",
    };

    private void UpdateStepUi()
    {
        var loc = AppServices.Loc;
        RailAppName.Text = AppInfo.AppName;
        RailTagline.Text = loc.Get("about.tagline");

        // Step tracker in the branded rail.
        StepTracker.Children.Clear();
        for (var i = 0; i < StepCount; i++)
        {
            StepTracker.Children.Add(new TextBlock
            {
                Text = (i < _step ? "✓  " : i == _step ? "●  " : "○  ") +
                       loc.Get("wizard.step." + StepKeys[i]),
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    Microsoft.UI.Colors.White),
                Opacity = i == _step ? 1.0 : 0.65,
                FontSize = 13,
                FontWeight = i == _step
                    ? Microsoft.UI.Text.FontWeights.SemiBold
                    : Microsoft.UI.Text.FontWeights.Normal,
            });
        }

        StepTitleText.Text = _step == 3
            ? loc.Format("wizard.welcome", AppInfo.AppName)
            : _step == 9
                ? loc.Get("wizard.done.title")
                : loc.Get("wizard." + StepKeys[_step] + ".title");
        StepHintText.Text = loc.Get("wizard." + StepKeys[_step] + ".hint");
        StepProgress.Value = _step + 1;

        CountryStep.Visibility = Vis(0);
        LanguageStep.Visibility = Vis(1);
        CityStep.Visibility = Vis(2);
        WelcomeStep.Visibility = Vis(3);
        LocationStep.Visibility = Vis(4);
        CalculationStep.Visibility = Vis(5);
        NotificationsStep.Visibility = Vis(6);
        DisplayStep.Visibility = Vis(7);
        FocusStep.Visibility = Vis(8);
        DoneStep.Visibility = Vis(9);

        BackButton.Visibility = _step > 0 ? Visibility.Visible : Visibility.Collapsed;
        SkipButton.Visibility = _step < 9 ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = loc.Get(_step switch
        {
            9 => "wizard.finish",
            3 => "wizard.getStarted",
            _ => "wizard.next",
        });
        NextButton.IsEnabled = _step switch
        {
            0 => _country is not null,
            1 => _language is not null,
            2 => _city is not null || _manualCoordinates,
            _ => true,
        };

        SummaryText.Text = string.Join("  •  ", new[]
        {
            _country?.Name, _language?.NativeName, _city?.Name,
        }.Where(x => !string.IsNullOrWhiteSpace(x)));

        if (_step == 3)
            WelcomeBenefits.Text = loc.Get("wizard.welcome.benefits");
        if (_step == 4)
            WizardLocationSummary.Text = loc.Format("location.current") + ": " +
                AppServices.Settings.Current.LocationDisplay + "  •  " +
                $"{AppServices.Settings.Current.Latitude:F4}, {AppServices.Settings.Current.Longitude:F4}";
        if (_step == 9)
            DoneSummary.Text = BuildDoneSummary();

        loc.Apply(Root);
        NextButton.Content = loc.Get(_step switch
        {
            9 => "wizard.finish",
            3 => "wizard.getStarted",
            _ => "wizard.next",
        });
    }

    private Visibility Vis(int step) =>
        _step == step ? Visibility.Visible : Visibility.Collapsed;

    private string BuildDoneSummary()
    {
        var loc = AppServices.Loc;
        var settings = AppServices.Settings.Current;
        string today;
        try
        {
            var day = AppServices.Schedule.Today;
            today = string.Join("   •   ", Enum.GetValues<PrayerName>()
                .Where(x => day.Times.ContainsKey(x))
                .Select(x => $"{loc.PrayerName(x)} " +
                    Helpers.TimeFormat.Format(day[x], settings.Use24HourTime, loc.Culture)));
        }
        catch { today = ""; }
        return loc.Format("wizard.done.summary",
            settings.LocationDisplay,
            CalculationMethods.ById(settings.CalculationMethodId).DisplayName,
            settings.Madhab.ToString(),
            loc.Get(settings.FocusEnabled ? "wizard.done.focusOn" : "wizard.done.focusOff"),
            today);
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0) _step--;
        UpdateStepUi();
    }

    private async void SkipButton_Click(object sender, RoutedEventArgs e) =>
        await FinishAsync();

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_step < StepCount - 1)
        {
            _step++;
            if (_step == 1) BuildLanguageList();
            if (_step == 2) RefreshCityList("");
            UpdateStepUi();
            return;
        }
        await FinishAsync();
    }

    private void StepList_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (NextButton.IsEnabled) NextButton_Click(sender, new RoutedEventArgs());
    }

    private async Task FinishAsync()
    {
        var settings = AppServices.Settings.Current;
        if (_country is not null)
        {
            settings.CountryCode = _country.Code;
            settings.CountryName = _country.Name;
            if (!string.IsNullOrWhiteSpace(_country.Method))
                settings.CalculationMethodId = CalculationMethods.ById(_country.Method).Id;
            if (Enum.TryParse<Madhab>(_country.Madhab, ignoreCase: true, out var madhab))
                settings.Madhab = madhab;
            if (!string.IsNullOrWhiteSpace(_country.Timezone))
                settings.TimeZoneId = _country.Timezone;
        }
        if (_language is not null)
        {
            settings.LanguageCode = _language.Code;
            if (!_language.TranslationAvailable)
                await AppServices.Catalog.EnsureLanguagePackAsync(_language.Code);
            AppServices.Loc.SetLanguage(_language.Code);
        }
        if (_city is not null)
        {
            settings.CityName = _city.Name;
            settings.Latitude = _city.Lat;
            settings.Longitude = _city.Lon;
            if (!string.IsNullOrWhiteSpace(_city.Timezone))
                settings.TimeZoneId = _city.Timezone;
        }
        else if (_manualCoordinates)
        {
            settings.Latitude = Math.Clamp(LatitudeBox.Value, -90, 90);
            settings.Longitude = Math.Clamp(LongitudeBox.Value, -180, 180);
        }

        // Bangladesh timetables (Islamic Foundation / local mosques) announce
        // Dhuhr a few minutes after solar noon; match that by default.
        // Adjustable any time in Calculation settings.
        if (string.Equals(settings.CountryCode, "BD", StringComparison.OrdinalIgnoreCase))
            settings.Adjustments.TryAdd("Dhuhr", 3);

        settings.SetupCompleted = true;
        AppServices.Settings.Save();
        AutoStartService.SetEnabled(settings.AutoStart);
        AppServices.RefreshWindows?.Invoke();

        Completed?.Invoke(this, EventArgs.Empty);
        Close();
    }

    // ------------------------------------------------------------------ country

    private void RefreshCountryList(string query)
    {
        var countries = AppServices.Data.Countries
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                        c.Code.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        CountryList.ItemsSource = countries;
        if (_country is not null)
            CountryList.SelectedItem = countries.FirstOrDefault(c => c.Code == _country.Code);
    }

    private void CountrySearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        _loading = true;
        RefreshCountryList(CountrySearch.Text.Trim());
        _loading = false;
    }

    private void CountryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CountryList.SelectedItem is not Country country) return;
        if (_country?.Code != country.Code)
        {
            _country = country;
            _city = null; // city belongs to the previous country
            _language = null;
        }
        UpdateStepUi();
    }

    private void CountryList_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (_country is not null) NextButton_Click(sender, new RoutedEventArgs());
    }

    // ------------------------------------------------------------------ language

    private void BuildLanguageList()
    {
        var loc = AppServices.Loc;
        var all = loc.AvailableLanguages();
        var ordered = new List<LanguageInfo>();

        // English + the country's own language(s) first (plan: setup step 2).
        var english = all.FirstOrDefault(l => l.Code == "en");
        if (english is not null) ordered.Add(english);
        if (_country is not null)
        {
            foreach (var countryLanguage in _country.Languages)
            {
                var info = all.FirstOrDefault(l =>
                    string.Equals(l.Code, countryLanguage.Code, StringComparison.OrdinalIgnoreCase));
                if (info is not null && ordered.All(o => o.Code != info.Code))
                    ordered.Add(info);
                else if (info is null && ordered.All(o => o.Code != countryLanguage.Code))
                {
                    // Language we have no pack/UI entry for yet: still list it honestly.
                    ordered.Add(new LanguageInfo(
                        countryLanguage.Code, countryLanguage.Name, countryLanguage.Name,
                        TranslationAvailable: false, IsRtl: false));
                }
            }
        }
        foreach (var language in all)
        {
            if (ordered.All(o => o.Code != language.Code))
                ordered.Add(language);
        }

        _languageOptions = ordered;
        LanguageStep.ItemsSource = ordered.Select(l =>
            l.TranslationAvailable
                ? $"{l.NativeName}  ({l.EnglishName})"
                : $"{l.NativeName}  ({l.EnglishName})  —  {loc.Get("general.language.englishForNow")}")
            .ToList();

        // Pre-select the country's first language when it has a translation,
        // otherwise English — the user can always change it.
        var preferred = ordered.Skip(1).FirstOrDefault(l => l.TranslationAvailable) ?? english;
        _loading = true;
        LanguageStep.SelectedIndex = preferred is null ? 0 : ordered.IndexOf(preferred);
        _language = preferred;
        _loading = false;
    }

    private async void LanguageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageStep.SelectedIndex < 0) return;
        _language = _languageOptions[LanguageStep.SelectedIndex];

        // Switch the whole app (and this wizard) to the chosen language immediately.
        if (!_language.TranslationAvailable)
            await AppServices.Catalog.EnsureLanguagePackAsync(_language.Code);
        AppServices.Loc.SetLanguage(_language.Code);
        UpdateStepUi();
    }

    private void LanguageList_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (_language is not null) NextButton_Click(sender, new RoutedEventArgs());
    }

    // ------------------------------------------------------------------ city

    private void RefreshCityList(string query)
    {
        if (_country is null)
        {
            CityList.ItemsSource = null;
            return;
        }
        var cities = AppServices.Data.CitiesOf(_country.Code)
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Take(300)
            .ToList();
        CityList.ItemsSource = cities;
        if (_city is not null)
            CityList.SelectedItem = cities.FirstOrDefault(c => c.Name == _city.Name);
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
        _city = city;
        _manualCoordinates = false;
        _loading = true;
        LatitudeBox.Value = city.Lat;
        LongitudeBox.Value = city.Lon;
        _loading = false;
        UpdateStepUi();
    }

    private void CityList_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (_city is not null) NextButton_Click(sender, new RoutedEventArgs());
    }

    private void Coordinates_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        // Hand-typed coordinates count as the location choice.
        _manualCoordinates = true;
        _city = null;
        UpdateStepUi();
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
                _manualCoordinates = true;
                var nearest = AppServices.Data.NearestCity(latitude, longitude);
                _city = nearest is not null &&
                        string.Equals(nearest.Country, _country?.Code, StringComparison.OrdinalIgnoreCase)
                    ? nearest
                    : null;
                _loading = true;
                LatitudeBox.Value = latitude;
                LongitudeBox.Value = longitude;
                _loading = false;
                DetectStatus.Text = loc.Format("location.detected",
                    _city?.Name ?? "", latitude.ToString("F4"), longitude.ToString("F4"));
                UpdateStepUi();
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

    // ------------------------------------------------------------------ later steps

    private void InitLaterSteps()
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        _loading = true;

        WizardModeAutomatic.IsChecked = settings.LocationMode == LocationMode.Automatic;
        WizardModeManual.IsChecked = settings.LocationMode == LocationMode.Manual;

        WizardSourceCalculated.IsChecked = settings.TimeSource == TimeSource.Calculated;
        WizardSourceManual.IsChecked = settings.TimeSource == TimeSource.ManualFixed;
        WizardAutoMethodToggle.IsOn = settings.AutoDetectMethod;
        WizardMethodCombo.ItemsSource = CalculationMethods.All
            .Select(m => $"{m.DisplayName}  ({m.Detail})").ToList();
        WizardMethodCombo.SelectedIndex = Math.Max(0, CalculationMethods.All.ToList()
            .FindIndex(m => m.Id == settings.CalculationMethodId));
        WizardMadhabHanafi.IsChecked = settings.Madhab == Madhab.Hanafi;
        WizardMadhabStandard.IsChecked = settings.Madhab == Madhab.Standard;
        WizardAdhanBeforeBox.Value = settings.AdhanBeforeJamaatMinutes;

        WizardNotificationsToggle.IsOn = settings.NotificationsEnabled;
        _wizardSoundOptions = AppServices.Catalog
            .OptionsFor(SoundCategories.Notification, loc.CurrentCode).ToList();
        WizardDefaultSoundCombo.ItemsSource = _wizardSoundOptions
            .Select(o => o.DisplayName).ToList();
        WizardDefaultSoundCombo.SelectedIndex = Math.Max(0, _wizardSoundOptions
            .FindIndex(o => o.Id == settings.DefaultSound.Id));
        WizardFullAdhanToggle.IsOn = settings.DefaultPlayFullAdhan;

        WizardLabelStyleCombo.ItemsSource = Enum.GetValues<TrayLabelStyle>()
            .Select(style => loc.Get("labelStyle." + style)).ToList();
        WizardLabelStyleCombo.SelectedIndex = (int)settings.LabelStyle;
        WizardLabelStylePreview.Text =
            loc.Get("labelStyle." + settings.LabelStyle + ".description");
        WizardCountdownModeCombo.ItemsSource = Enum.GetValues<CountdownMode>()
            .Select(m => loc.Get("countdownMode." + m)).ToList();
        WizardCountdownModeCombo.SelectedIndex = (int)settings.CountdownMode;
        WizardHijriToggle.IsOn = settings.ShowHijriDate;
        WizardIshraqToggle.IsOn = settings.ShowIshraq;

        WizardFocusToggle.IsOn = settings.FocusEnabled;
        WizardFocusTriggerCombo.ItemsSource = Enum.GetValues<FocusTrigger>()
            .Select(t => loc.Get("focus.trigger." + t)).ToList();
        WizardFocusTriggerCombo.SelectedIndex = (int)settings.FocusTrigger;

        _loading = false;
    }

    private void SaveWizardChoice() => AppServices.Settings.Save();

    private void WizardMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.LocationMode = WizardModeAutomatic.IsChecked == true
            ? LocationMode.Automatic : LocationMode.Manual;
        SaveWizardChoice();
    }

    private void WizardTimeSource_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.TimeSource = WizardSourceManual.IsChecked == true
            ? TimeSource.ManualFixed : TimeSource.Calculated;
        SaveWizardChoice();
    }

    private void WizardAutoMethodToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var settings = AppServices.Settings.Current;
        settings.AutoDetectMethod = WizardAutoMethodToggle.IsOn;
        if (settings.AutoDetectMethod && !string.IsNullOrWhiteSpace(_country?.Method))
        {
            settings.CalculationMethodId = CalculationMethods.ById(_country.Method).Id;
            _loading = true;
            WizardMethodCombo.SelectedIndex = Math.Max(0, CalculationMethods.All.ToList()
                .FindIndex(m => m.Id == settings.CalculationMethodId));
            _loading = false;
        }
        SaveWizardChoice();
    }

    private void WizardMethodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WizardMethodCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.CalculationMethodId =
            CalculationMethods.All[WizardMethodCombo.SelectedIndex].Id;
        AppServices.Settings.Current.AutoDetectMethod = false;
        _loading = true;
        WizardAutoMethodToggle.IsOn = false;
        _loading = false;
        SaveWizardChoice();
    }

    private void WizardMadhab_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.Madhab = WizardMadhabHanafi.IsChecked == true
            ? Madhab.Hanafi : Madhab.Standard;
        SaveWizardChoice();
    }

    private void WizardAdhanBeforeBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.AdhanBeforeJamaatMinutes =
            Math.Clamp((int)Math.Round(args.NewValue), 0, 60);
        SaveWizardChoice();
    }

    private void WizardNotificationsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.NotificationsEnabled = WizardNotificationsToggle.IsOn;
        SaveWizardChoice();
    }

    private async void WizardDefaultSoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WizardDefaultSoundCombo.SelectedIndex < 0) return;
        var option = _wizardSoundOptions[WizardDefaultSoundCombo.SelectedIndex];
        if (option.Source == SoundSource.Silent)
        {
            AppServices.Settings.Current.DefaultSound = SoundChoice.Silent();
            SaveWizardChoice();
            return;
        }
        if (option.CatalogEntry is null) return;
        if (!option.IsDownloaded)
        {
            try { await AppServices.Catalog.EnsureDownloadedAsync(option.CatalogEntry); }
            catch { return; }
        }
        AppServices.Settings.Current.DefaultSound = new SoundChoice
        {
            Source = option.Source, Id = option.Id, DisplayName = option.DisplayName,
        };
        SaveWizardChoice();
    }

    private void WizardFullAdhanToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.DefaultPlayFullAdhan = WizardFullAdhanToggle.IsOn;
        SaveWizardChoice();
    }

    private void WizardSampleButton_Click(object sender, RoutedEventArgs e)
    {
        var loc = AppServices.Loc;
        var (prayer, at, _) = AppServices.Schedule.NextPrayer();
        AppServices.Notifications.Show(
            loc.Format("alert.prayer.title", loc.PrayerName(prayer)),
            loc.Format("alert.prayer.body", loc.PrayerName(prayer),
                Helpers.TimeFormat.Format(at, AppServices.Settings.Current.Use24HourTime, loc.Culture),
                AppServices.Settings.Current.LocationDisplay),
            "sample-notification");
    }

    private void WizardLabelStyleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WizardLabelStyleCombo.SelectedIndex < 0) return;
        var style = (TrayLabelStyle)WizardLabelStyleCombo.SelectedIndex;
        AppServices.Settings.Current.LabelStyle = style;
        WizardLabelStylePreview.Text =
            AppServices.Loc.Get("labelStyle." + style + ".description");
        SaveWizardChoice();
        AppServices.RefreshWindows?.Invoke();
    }

    private void WizardCountdownModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WizardCountdownModeCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.CountdownMode =
            (CountdownMode)WizardCountdownModeCombo.SelectedIndex;
        SaveWizardChoice();
    }

    private void WizardHijriToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.ShowHijriDate = WizardHijriToggle.IsOn;
        SaveWizardChoice();
    }

    private void WizardIshraqToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.ShowIshraq = WizardIshraqToggle.IsOn;
        SaveWizardChoice();
    }

    private void WizardFocusToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.FocusEnabled = WizardFocusToggle.IsOn;
        SaveWizardChoice();
    }

    private void WizardFocusTriggerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WizardFocusTriggerCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.FocusTrigger =
            (FocusTrigger)WizardFocusTriggerCombo.SelectedIndex;
        SaveWizardChoice();
    }
}
