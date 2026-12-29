using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Calculation settings: method (the macOS ten), madhab, high-latitude rule,
/// manual angles, per-prayer minute adjustments and precaution minutes,
/// with a live preview of today's times.
/// </summary>
public sealed partial class CalculationPage : Page
{
    private bool _loading = true;
    private readonly Dictionary<PrayerName, NumberBox> _adjustmentBoxes = new();

    public CalculationPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _loading = true;
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;

        SourceCalculated.IsChecked = settings.TimeSource == TimeSource.Calculated;
        SourceManual.IsChecked = settings.TimeSource == TimeSource.ManualFixed;
        ManualFixedPanel.Visibility = settings.TimeSource == TimeSource.ManualFixed
            ? Visibility.Visible : Visibility.Collapsed;
        BuildManualFixedBoxes();
        AdhanBeforeJamaatBox.Value = settings.AdhanBeforeJamaatMinutes;
        FollowWaqtToggle.IsOn = settings.FollowWaqtForSunrise;
        AutoDetectMethodToggle.IsOn = settings.AutoDetectMethod;
        HorizonAngleBox.Value = settings.ManualHorizonAngle;
        ShadowFactorBox.Value = settings.ManualAsrShadowFactor;

        MethodCombo.ItemsSource = CalculationMethods.All
            .Select(m => $"{m.DisplayName}  ({m.Detail})")
            .ToList();
        MethodCombo.SelectedIndex = Math.Max(0,
            CalculationMethods.All.ToList().FindIndex(m => m.Id == settings.CalculationMethodId));
        UpdateMethodUi();

        FajrAngleBox.Value = settings.ManualFajrAngle;
        IshaAngleBox.Value = settings.ManualIshaAngle;
        IshaIntervalBox.Value = settings.ManualIshaIntervalMinutes;

        MadhabHanafi.IsChecked = settings.Madhab == Madhab.Hanafi;
        MadhabStandard.IsChecked = settings.Madhab == Madhab.Standard;

        HighLatitudeCombo.ItemsSource = Enum.GetValues<HighLatitudeRule>()
            .Select(rule => loc.Get("highLatitude." + rule))
            .ToList();
        HighLatitudeCombo.SelectedIndex = (int)settings.HighLatitudeRule;

        BuildAdjustmentBoxes();
        PrecautionBox.Value = settings.PrecautionMinutes;

        loc.Apply(this);
        _loading = false;
        UpdatePreview();
    }

    private void BuildManualFixedBoxes()
    {
        ManualFixedGrid.Children.Clear();
        var prayers = Enum.GetValues<PrayerName>()
            .Where(p => p != PrayerName.Sunrise).ToArray();
        for (var i = 0; i < prayers.Length; i++)
        {
            var prayer = prayers[i];
            var settings = AppServices.Settings.Current;
            var initial = settings.ManualFixedTimes.TryGetValue(prayer.ToString(), out var text) &&
                          TimeOnly.TryParse(text, out var parsed)
                ? parsed
                : new TimeOnly(12, 0);
            var picker = new TimePicker
            {
                Header = AppServices.Loc.PrayerName(prayer),
                ClockIdentifier = settings.Use24HourTime ? "24HourClock" : "12HourClock",
                Time = initial.ToTimeSpan(),
            };
            picker.TimeChanged += (_, args) =>
            {
                if (_loading) return;
                AppServices.Settings.Current.ManualFixedTimes[prayer.ToString()] =
                    TimeOnly.FromTimeSpan(args.NewTime).ToString("HH:mm");
                AppServices.Settings.Save();
                UpdatePreview();
            };
            Grid.SetRow(picker, i / 3);
            Grid.SetColumn(picker, i % 3);
            ManualFixedGrid.Children.Add(picker);
        }
    }

    private void TimeSource_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.TimeSource = SourceManual.IsChecked == true
            ? TimeSource.ManualFixed
            : TimeSource.Calculated;
        AppServices.Settings.Save();
        ManualFixedPanel.Visibility = SourceManual.IsChecked == true
            ? Visibility.Visible : Visibility.Collapsed;
        UpdatePreview();
    }

    private void AdhanBeforeJamaatBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.AdhanBeforeJamaatMinutes =
            Math.Clamp((int)Math.Round(args.NewValue), 0, 60);
        AppServices.Settings.Save();
    }

    private void FollowWaqtToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.FollowWaqtForSunrise = FollowWaqtToggle.IsOn;
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void AutoDetectMethodToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var settings = AppServices.Settings.Current;
        settings.AutoDetectMethod = AutoDetectMethodToggle.IsOn;
        if (settings.AutoDetectMethod)
        {
            var country = AppServices.Data.CountryByCode(settings.CountryCode);
            if (!string.IsNullOrWhiteSpace(country?.Method))
            {
                settings.CalculationMethodId = CalculationMethods.ById(country.Method).Id;
                _loading = true;
                MethodCombo.SelectedIndex = Math.Max(0, CalculationMethods.All.ToList()
                    .FindIndex(m => m.Id == settings.CalculationMethodId));
                _loading = false;
                UpdateMethodUi();
            }
        }
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void BuildAdjustmentBoxes()
    {
        AdjustmentsGrid.Children.Clear();
        _adjustmentBoxes.Clear();
        var prayers = Enum.GetValues<PrayerName>();
        for (var i = 0; i < prayers.Length; i++)
        {
            var prayer = prayers[i];
            var box = new NumberBox
            {
                Header = AppServices.Loc.PrayerName(prayer),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Minimum = -60,
                Maximum = 60,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                Value = AppServices.Settings.Current.AdjustmentFor(prayer),
            };
            box.ValueChanged += (_, args) =>
            {
                if (_loading || double.IsNaN(args.NewValue)) return;
                AppServices.Settings.Current.SetAdjustment(prayer, (int)Math.Round(args.NewValue));
                AppServices.Settings.Save();
                UpdatePreview();
            };
            Grid.SetRow(box, i / 3);
            Grid.SetColumn(box, i % 3);
            AdjustmentsGrid.Children.Add(box);
            _adjustmentBoxes[prayer] = box;
        }
    }

    private void UpdateMethodUi()
    {
        var method = CalculationMethods.All.ElementAtOrDefault(MethodCombo.SelectedIndex)
                     ?? CalculationMethods.All[0];
        MethodDetail.Text = method.Detail;
        ManualPanel.Visibility = method.Id == "Manual" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void MethodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MethodCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.CalculationMethodId =
            CalculationMethods.All[MethodCombo.SelectedIndex].Id;
        // Picking a method by hand turns auto-detect off (parity).
        if (AppServices.Settings.Current.AutoDetectMethod)
        {
            AppServices.Settings.Current.AutoDetectMethod = false;
            _loading = true;
            AutoDetectMethodToggle.IsOn = false;
            _loading = false;
        }
        AppServices.Settings.Save();
        UpdateMethodUi();
        UpdatePreview();
    }

    private void Manual_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        var settings = AppServices.Settings.Current;
        settings.ManualFajrAngle = FajrAngleBox.Value;
        settings.ManualIshaAngle = IshaAngleBox.Value;
        settings.ManualIshaIntervalMinutes = (int)Math.Round(IshaIntervalBox.Value);
        settings.ManualHorizonAngle = HorizonAngleBox.Value;
        settings.ManualAsrShadowFactor = Math.Clamp((int)Math.Round(ShadowFactorBox.Value), 1, 2);
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void Madhab_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.Madhab =
            MadhabHanafi.IsChecked == true ? Madhab.Hanafi : Madhab.Standard;
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void HighLatitudeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || HighLatitudeCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.HighLatitudeRule =
            (HighLatitudeRule)HighLatitudeCombo.SelectedIndex;
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void PrecautionBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.PrecautionMinutes = (int)Math.Round(args.NewValue);
        AppServices.Settings.Save();
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        try
        {
            var settings = AppServices.Settings.Current;
            var loc = AppServices.Loc;
            var today = AppServices.Schedule.Today;
            PreviewText.Text = string.Join("   •   ",
                Enum.GetValues<PrayerName>()
                    .Where(p => today.Times.ContainsKey(p))
                    .Select(p => $"{loc.PrayerName(p)} {TimeFormat.Format(today[p], settings.Use24HourTime, loc.Culture)}"));
        }
        catch
        {
            PreviewText.Text = AppServices.Loc.Get("panel.unavailable");
        }
    }
}
