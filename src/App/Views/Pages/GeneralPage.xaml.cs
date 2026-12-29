using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>General settings: language, theme, tray label style, auto-start, updates.</summary>
public sealed partial class GeneralPage : Page
{
    private bool _loading = true;
    private List<LanguageInfo> _languages = new();

    public GeneralPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _loading = true;
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;

        // "Follow system" first (parity), then every known language.
        _languages = new List<LanguageInfo>
        {
            new("system", "Follow system", loc.Get("general.language.system"), true, false),
        }.Concat(loc.AvailableLanguages()).ToList();
        LanguageCombo.ItemsSource = _languages
            .Select(l => l.Code == "system"
                ? l.NativeName
                : l.TranslationAvailable
                ? $"{l.NativeName} ({l.EnglishName})"
                : $"{l.NativeName} ({l.EnglishName}) — {loc.Get("general.language.englishForNow")}")
            .ToList();
        LanguageCombo.SelectedIndex = Math.Max(0,
            _languages.FindIndex(l => l.Code == settings.LanguageCode));
        UpdateLanguageNote();

        ThemeSystem.IsChecked = settings.Theme == AppTheme.System;
        ThemeLight.IsChecked = settings.Theme == AppTheme.Light;
        ThemeDark.IsChecked = settings.Theme == AppTheme.Dark;

        LabelStyleCombo.ItemsSource = Enum.GetValues<TrayLabelStyle>()
            .Select(style => loc.Get("labelStyle." + style))
            .ToList();
        LabelStyleCombo.SelectedIndex = (int)settings.LabelStyle;
        UpdateLabelStylePreview();

        CountdownModeCombo.ItemsSource = Enum.GetValues<CountdownMode>()
            .Select(m => loc.Get("countdownMode." + m)).ToList();
        CountdownModeCombo.SelectedIndex = (int)settings.CountdownMode;
        ShowIshraqToggle.IsOn = settings.ShowIshraq;
        ShowHijriToggle.IsOn = settings.ShowHijriDate;
        Use24HourToggle.IsOn = settings.Use24HourTime;
        ShowSecondsToggle.IsOn = settings.ShowSecondsInCountdown;
        AutoStartToggle.IsOn = settings.AutoStart;
        AutoUpdateToggle.IsOn = settings.AutoCheckForUpdates;
        TelemetryToggle.IsOn = settings.TelemetryEnabled;
        CacheToggle.IsOn = settings.BackgroundCacheEnabled;

        loc.Apply(this);
        _loading = false;
    }

    private async void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageCombo.SelectedIndex < 0) return;
        var language = _languages[LanguageCombo.SelectedIndex];
        var settings = AppServices.Settings.Current;
        settings.LanguageCode = language.Code;
        AppServices.Settings.Save();

        // If a pack exists in the catalog, download it first (hash-verified), then switch.
        if (language.Code != "system" && !language.TranslationAvailable)
            await AppServices.Catalog.EnsureLanguagePackAsync(language.Code);

        AppServices.Loc.SetLanguage(ResolveLanguageCode(language.Code));
        AppServices.RefreshWindows?.Invoke();
        Load(); // re-label this page in the new language
    }

    /// <summary>"system" resolves to the Windows UI language when we have a pack.</summary>
    public static string ResolveLanguageCode(string code)
    {
        if (code != "system") return code;
        var system = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return AppServices.Loc.LanguageByCode(system)?.TranslationAvailable == true
            ? system
            : "en";
    }

    private void CountdownModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CountdownModeCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.CountdownMode =
            (CountdownMode)CountdownModeCombo.SelectedIndex;
        AppServices.Settings.Save();
        AppServices.RefreshWindows?.Invoke();
    }

    private void ShowIshraqToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.ShowIshraq = ShowIshraqToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void ShowHijriToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.ShowHijriDate = ShowHijriToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void RunSetupButton_Click(object sender, RoutedEventArgs e) =>
        AppServices.OpenSetup?.Invoke();

    private void UpdateLanguageNote()
    {
        var language = _languages.ElementAtOrDefault(LanguageCombo.SelectedIndex);
        var show = language is { TranslationAvailable: false };
        LanguageNote.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
            LanguageNote.Text = AppServices.Loc.Format(
                "general.language.notYetTranslated", language!.EnglishName);
    }

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.Theme =
            ThemeLight.IsChecked == true ? AppTheme.Light
            : ThemeDark.IsChecked == true ? AppTheme.Dark
            : AppTheme.System;
        AppServices.Settings.Save();
        AppServices.RefreshWindows?.Invoke();
    }

    private void LabelStyleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LabelStyleCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.LabelStyle = (TrayLabelStyle)LabelStyleCombo.SelectedIndex;
        AppServices.Settings.Save();
        UpdateLabelStylePreview();
        AppServices.RefreshWindows?.Invoke();
    }

    private void UpdateLabelStylePreview()
    {
        var style = (TrayLabelStyle)Math.Max(0, LabelStyleCombo.SelectedIndex);
        LabelStylePreview.Text = AppServices.Loc.Get("labelStyle." + style + ".description");
    }

    private void Use24HourToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.Use24HourTime = Use24HourToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void ShowSecondsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.ShowSecondsInCountdown = ShowSecondsToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void AutoStartToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.AutoStart = AutoStartToggle.IsOn;
        AppServices.Settings.Save();
        AutoStartService.SetEnabled(AutoStartToggle.IsOn);
    }

    private void AutoUpdateToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.AutoCheckForUpdates = AutoUpdateToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void TelemetryToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.TelemetryEnabled = TelemetryToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void CacheToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.BackgroundCacheEnabled = CacheToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void ClearCacheButton_Click(object sender, RoutedEventArgs e) =>
        AppServices.PlayerCache.Clear();
}
