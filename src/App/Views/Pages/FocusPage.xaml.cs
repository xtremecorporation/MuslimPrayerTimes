using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>Focus Mode settings (parity 3.5) with a 10-second preview.</summary>
public sealed partial class FocusPage : Page
{
    private bool _loading = true;

    public FocusPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _loading = true;
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        EnableToggle.IsOn = settings.FocusEnabled;
        DurationBox.Value = settings.FocusDurationMinutes;
        BlurCombo.ItemsSource = Enum.GetValues<FocusBlur>()
            .Select(b => loc.Get("focus.blur." + b)).ToList();
        BlurCombo.SelectedIndex = (int)settings.FocusBlur;
        TriggerCombo.ItemsSource = Enum.GetValues<FocusTrigger>()
            .Select(t => loc.Get("focus.trigger." + t)).ToList();
        TriggerCombo.SelectedIndex = (int)settings.FocusTrigger;
        EmergencyToggle.IsOn = settings.FocusEmergencyExit;
        loc.Apply(this);
        _loading = false;
    }

    private void EnableToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.FocusEnabled = EnableToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void DurationBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.Current.FocusDurationMinutes =
            Math.Clamp((int)Math.Round(args.NewValue), 2, 45);
        AppServices.Settings.Save();
    }

    private void BlurCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || BlurCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.FocusBlur = (FocusBlur)BlurCombo.SelectedIndex;
        AppServices.Settings.Save();
    }

    private void TriggerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TriggerCombo.SelectedIndex < 0) return;
        AppServices.Settings.Current.FocusTrigger = (FocusTrigger)TriggerCombo.SelectedIndex;
        AppServices.Settings.Save();
    }

    private void EmergencyToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.Current.FocusEmergencyExit = EmergencyToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void TryButton_Click(object sender, RoutedEventArgs e)
    {
        // 10-second preview with the next prayer (parity: "Try it for 10 seconds").
        var (prayer, _, _) = AppServices.Schedule.NextPrayer();
        AppServices.ShowFocus?.Invoke(
            prayer == PrayerName.Sunrise ? PrayerName.Dhuhr : prayer,
            durationMinutes: 10.0 / 60.0);
    }
}
