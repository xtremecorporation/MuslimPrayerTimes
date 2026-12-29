using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;
using Windows.Storage.Pickers;
using Windows.System;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Notifications (parity 3.4 + plan extras):
///  - master switch, sample notification, Windows notification settings shortcut
///  - Defaults section: default sound, play full adhan, early reminder, iqamah offset
///  - per-prayer matrix: Notify / Adhan / Remind toggles
///  - per-prayer override drawer: sound, reminder, iqamah — each inherit-or-own,
///    with the effective inherited value shown; plus volume/fade-in (plan extras)
/// Sounds come from the remote catalog; catalog picks download hash-verified.
/// Sunrise never gets adhan/iqamah. Offsets are 0–45 minutes.
/// </summary>
public sealed partial class NotificationsPage : Page
{
    private bool _loading = true;
    private List<SoundOption> _defaultOptions = new();

    public NotificationsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
        AppServices.Catalog.CatalogChanged += OnCatalogChanged;
        AppServices.Audio.PlaybackStateChanged += OnPlaybackStateChanged;
        Unloaded += (_, _) =>
        {
            AppServices.Catalog.CatalogChanged -= OnCatalogChanged;
            AppServices.Audio.PlaybackStateChanged -= OnPlaybackStateChanged;
        };
    }

    private AppSettings Settings => AppServices.Settings.Current;

    private void Load()
    {
        _loading = true;
        MasterToggle.IsOn = Settings.NotificationsEnabled;
        ToastToggle.IsOn = Settings.ToastNotificationsEnabled;
        MissedToggle.IsOn = Settings.NotifyMissedPrayers;
        QuietFullscreenToggle.IsOn = Settings.QuietAdhanWhenFullscreen;

        _defaultOptions = AppServices.Catalog
            .OptionsFor(SoundCategories.Notification, AppServices.Loc.CurrentCode).ToList();
        DefaultSoundCombo.ItemsSource = _defaultOptions.Select(OptionLabel).ToList();
        DefaultSoundCombo.SelectedIndex = SelectedOptionIndex(_defaultOptions, Settings.DefaultSound);
        DefaultFullAdhanToggle.IsOn = Settings.DefaultPlayFullAdhan;
        DefaultReminderBox.Value = Settings.DefaultReminderMinutes;
        DefaultIqamahBox.Value = Settings.DefaultIqamahMinutes;

        AppServices.Loc.Apply(this);
        _loading = false;
        BuildMatrix();
    }

    // ------------------------------------------------------------------ matrix

    private void BuildMatrix()
    {
        _loading = true;
        MatrixPanel.Children.Clear();
        foreach (var prayer in Enum.GetValues<PrayerName>())
            MatrixPanel.Children.Add(BuildPrayerCard(prayer));
        _loading = false;
    }

    private Border BuildPrayerCard(PrayerName prayer)
    {
        var loc = AppServices.Loc;
        var alert = Settings.For(prayer);
        var isSunrise = prayer == PrayerName.Sunrise;

        var header = new Grid { ColumnSpacing = 16 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = new TextBlock
        {
            Text = loc.PrayerName(prayer),
            FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(name);

        ToggleSwitch MatrixToggle(string label, bool isOn, bool enabled, Action<bool> apply)
        {
            var toggle = new ToggleSwitch
            {
                Header = label,
                IsOn = isOn,
                IsEnabled = enabled,
                MinWidth = 0,
            };
            toggle.Toggled += (_, _) =>
            {
                if (_loading) return;
                apply(toggle.IsOn);
                AppServices.Settings.Save();
            };
            return toggle;
        }

        var notifyToggle = MatrixToggle(loc.Get("notifications.notify"), alert.Notify, true,
            on => alert.Notify = on);
        var adhanToggle = MatrixToggle(loc.Get("notifications.adhan"),
            alert.Adhan, !isSunrise, on => alert.Adhan = on);
        var remindToggle = MatrixToggle(loc.Get("notifications.remind"), alert.Remind, true,
            on =>
            {
                alert.Remind = on;
                // Parity: enabling Remind with an effective lead of 0 sets 15 minutes.
                if (on && alert.EffectiveReminderMinutes(Settings) == 0)
                {
                    alert.ReminderMinutesOverride = 15;
                    BuildMatrix();
                }
            });
        Grid.SetColumn(notifyToggle, 1);
        Grid.SetColumn(adhanToggle, 2);
        Grid.SetColumn(remindToggle, 3);
        header.Children.Add(notifyToggle);
        header.Children.Add(adhanToggle);
        header.Children.Add(remindToggle);

        var drawer = BuildDrawer(prayer, alert, isSunrise);
        var expander = new Expander
        {
            Header = loc.Get("notifications.overrides"),
            Content = drawer,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(header);
        panel.Children.Add(expander);
        return new Border
        {
            Style = (Style)Application.Current.Resources["CardStyle"],
            Child = panel,
        };
    }

    private StackPanel BuildDrawer(PrayerName prayer, PrayerAlertSettings alert, bool isSunrise)
    {
        var loc = AppServices.Loc;
        var category = SoundCategories.For(prayer, AlertKind.PrayerTime);
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(0, 10, 0, 0) };

        // ---- Sound override (inherit or own) ----
        var options = AppServices.Catalog.OptionsFor(category, loc.CurrentCode).ToList();
        var inheritLabel = loc.Format("notifications.inherit",
            alert.EffectivePrayerSound(Settings, prayer).DisplayName ??
            Settings.DefaultSound.DisplayName ?? "");
        var labels = new List<string> { inheritLabel };
        labels.AddRange(options.Select(OptionLabel));
        var soundCombo = new ComboBox
        {
            Header = loc.Get("notifications.sound"),
            MinWidth = 380,
            ItemsSource = labels,
            SelectedIndex = alert.SoundOverride is null
                ? 0
                : SelectedOptionIndex(options, alert.SoundOverride) + 1,
        };
        var progress = new ProgressBar
        {
            Minimum = 0, Maximum = 1, Width = 240, Visibility = Visibility.Collapsed,
        };
        var status = new TextBlock { FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap };
        if (alert.SoundOverride?.Source == SoundSource.CustomFile)
            status.Text = loc.Format("notifications.customFile.current",
                Path.GetFileName(alert.SoundOverride.CustomFilePath ?? ""));

        soundCombo.SelectionChanged += async (_, _) =>
        {
            if (_loading || soundCombo.SelectedIndex < 0) return;
            if (soundCombo.SelectedIndex == 0)
            {
                alert.SoundOverride = null;
                AppServices.Settings.Save();
                BuildMatrix();
                return;
            }
            var option = options[soundCombo.SelectedIndex - 1];
            if (option.Source == SoundSource.Silent)
            {
                alert.SoundOverride = SoundChoice.Silent();
                AppServices.Settings.Save();
                BuildMatrix();
                return;
            }
            if (option.CatalogEntry is null) return;
            if (!option.IsDownloaded)
            {
                progress.Visibility = Visibility.Visible;
                soundCombo.IsEnabled = false;
                try
                {
                    var reporter = new Progress<double>(v => progress.Value = v);
                    await AppServices.Catalog.EnsureDownloadedAsync(option.CatalogEntry, reporter);
                }
                catch
                {
                    status.Text = loc.Get("notifications.downloadFailed");
                    progress.Visibility = Visibility.Collapsed;
                    soundCombo.IsEnabled = true;
                    BuildMatrix();
                    return;
                }
                progress.Visibility = Visibility.Collapsed;
                soundCombo.IsEnabled = true;
            }
            alert.SoundOverride = new SoundChoice
            {
                Source = option.Source,
                Id = option.Id,
                DisplayName = option.DisplayName,
            };
            AppServices.Settings.Save();
            BuildMatrix();
        };

        var previewButton = new Button { Content = loc.Get("notifications.preview") };
        previewButton.Click += async (_, _) =>
        {
            var choice = alert.EffectivePrayerSound(Settings, prayer);
            if (choice.Source == SoundSource.Silent)
            {
                status.Text = loc.Get("notifications.silent.note");
                return;
            }
            var entry = AppServices.Catalog.ById(choice.Id);
            if (entry is not null && !AppServices.Catalog.IsDownloaded(entry))
            {
                try { await AppServices.Catalog.EnsureDownloadedAsync(entry); }
                catch
                {
                    status.Text = loc.Get("notifications.downloadFailed");
                    return;
                }
            }
            var path = AppServices.Catalog.ResolvePlayablePath(choice, category);
            if (!AppServices.Audio.Play(path, loc.Get("notifications.preview"),
                    alert.Volume, fadeInSeconds: 0))
                status.Text = loc.Get("notifications.playFailed");
        };

        var customButton = new Button { Content = loc.Get("notifications.customFile") };
        customButton.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, AppServices.PickerWindowHandle);
            foreach (var ext in new[] { ".mp3", ".wav", ".m4a", ".aac", ".wma", ".flac", ".ogg" })
                picker.FileTypeFilter.Add(ext);
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            alert.SoundOverride = new SoundChoice
            {
                Source = SoundSource.CustomFile,
                DisplayName = file.Name,
                CustomFilePath = file.Path,
            };
            AppServices.Settings.Save();
            BuildMatrix();
        };

        var deleteButton = new Button { Content = loc.Get("notifications.deleteDownload") };
        var selectedEntry = alert.SoundOverride is null
            ? null
            : AppServices.Catalog.ById(alert.SoundOverride.Id);
        deleteButton.Visibility = selectedEntry is { Bundled: false } &&
                                  AppServices.Catalog.IsDownloaded(selectedEntry)
            ? Visibility.Visible
            : Visibility.Collapsed;
        deleteButton.Click += (_, _) =>
        {
            if (selectedEntry is not null)
            {
                AppServices.Catalog.DeleteDownloaded(selectedEntry);
                BuildMatrix();
            }
        };

        panel.Children.Add(soundCombo);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        buttons.Children.Add(previewButton);
        buttons.Children.Add(customButton);
        buttons.Children.Add(deleteButton);
        panel.Children.Add(buttons);
        panel.Children.Add(progress);
        panel.Children.Add(status);

        // ---- Reminder / iqamah overrides (inherit or own, 0–45) ----
        panel.Children.Add(OverrideMinutes(
            loc.Get("notifications.reminderOverride"),
            alert.ReminderMinutesOverride,
            Settings.DefaultReminderMinutes,
            value =>
            {
                alert.ReminderMinutesOverride = value;
                AppServices.Settings.Save();
            }));
        if (!isSunrise)
        {
            panel.Children.Add(OverrideMinutes(
                loc.Get("notifications.iqamahOverride"),
                alert.IqamahMinutesOverride,
                Settings.DefaultIqamahMinutes,
                value =>
                {
                    alert.IqamahMinutesOverride = value;
                    AppServices.Settings.Save();
                }));
        }

        // ---- Volume / fade-in (plan extras) ----
        var volume = new Slider
        {
            Header = loc.Get("notifications.volume"),
            Minimum = 0, Maximum = 100, StepFrequency = 1,
            Value = Math.Round(alert.Volume * 100),
        };
        volume.ValueChanged += (_, args) =>
        {
            if (_loading) return;
            alert.Volume = Math.Clamp(args.NewValue / 100.0, 0, 1);
            AppServices.Settings.Save();
        };
        panel.Children.Add(volume);

        var fade = new Slider
        {
            Header = loc.Get("notifications.fadeIn"),
            Minimum = 0, Maximum = 60, StepFrequency = 1,
            Value = alert.FadeInSeconds,
        };
        fade.ValueChanged += (_, args) =>
        {
            if (_loading) return;
            alert.FadeInSeconds = (int)Math.Round(args.NewValue);
            AppServices.Settings.Save();
        };
        panel.Children.Add(fade);

        return panel;
    }

    /// <summary>Inherit toggle + minutes box (0–45) for reminder/iqamah overrides.</summary>
    private StackPanel OverrideMinutes(
        string header, int? overrideValue, int defaultValue, Action<int?> apply)
    {
        var loc = AppServices.Loc;
        var panel = new StackPanel { Spacing = 6 };
        var inheritToggle = new ToggleSwitch
        {
            Header = $"{header} — {loc.Format("notifications.inherit", defaultValue.ToString())}",
            IsOn = overrideValue is null,
        };
        var box = new NumberBox
        {
            Width = 200,
            Minimum = 0,
            Maximum = 45,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Value = overrideValue ?? defaultValue,
            IsEnabled = overrideValue is not null,
        };
        inheritToggle.Toggled += (_, _) =>
        {
            if (_loading) return;
            box.IsEnabled = !inheritToggle.IsOn;
            apply(inheritToggle.IsOn ? null : (int)Math.Round(box.Value));
        };
        box.ValueChanged += (_, args) =>
        {
            if (_loading || double.IsNaN(args.NewValue) || inheritToggle.IsOn) return;
            apply(Math.Clamp((int)Math.Round(args.NewValue), 0, 45));
        };
        panel.Children.Add(inheritToggle);
        panel.Children.Add(box);
        return panel;
    }

    private string OptionLabel(SoundOption option)
    {
        var loc = AppServices.Loc;
        return option.Source switch
        {
            SoundSource.Silent => loc.Get("sound.silent"),
            SoundSource.Bundled => $"{option.DisplayName}  •  {loc.Get("sound.bundled")}",
            SoundSource.Catalog when option.IsDownloaded =>
                $"{option.DisplayName}  •  {loc.Get("sound.downloaded")}",
            SoundSource.Catalog => $"{option.DisplayName}  •  {loc.Get("sound.tapToDownload")}",
            _ => option.DisplayName,
        };
    }

    private static int SelectedOptionIndex(List<SoundOption> options, SoundChoice choice)
    {
        if (choice.Source == SoundSource.Silent)
            return Math.Max(0, options.FindIndex(o => o.Source == SoundSource.Silent));
        return Math.Max(0, options.FindIndex(o =>
            string.Equals(o.Id, choice.Id, StringComparison.OrdinalIgnoreCase)));
    }

    // ------------------------------------------------------------------ defaults

    private async void DefaultSoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DefaultSoundCombo.SelectedIndex < 0) return;
        var option = _defaultOptions[DefaultSoundCombo.SelectedIndex];
        if (option.Source == SoundSource.Silent)
        {
            Settings.DefaultSound = SoundChoice.Silent();
            AppServices.Settings.Save();
            BuildMatrix();
            return;
        }
        if (option.CatalogEntry is null) return;
        if (!option.IsDownloaded)
        {
            try { await AppServices.Catalog.EnsureDownloadedAsync(option.CatalogEntry); }
            catch
            {
                CatalogStatus.Text = AppServices.Loc.Get("notifications.downloadFailed");
                Load();
                return;
            }
        }
        Settings.DefaultSound = new SoundChoice
        {
            Source = option.Source,
            Id = option.Id,
            DisplayName = option.DisplayName,
        };
        AppServices.Settings.Save();
        BuildMatrix();
    }

    private void DefaultFullAdhanToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.DefaultPlayFullAdhan = DefaultFullAdhanToggle.IsOn;
        AppServices.Settings.Save();
        BuildMatrix();
    }

    private void DefaultReminderBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        Settings.DefaultReminderMinutes = Math.Clamp((int)Math.Round(args.NewValue), 0, 45);
        AppServices.Settings.Save();
        BuildMatrix();
    }

    private void DefaultIqamahBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        Settings.DefaultIqamahMinutes = Math.Clamp((int)Math.Round(args.NewValue), 0, 45);
        AppServices.Settings.Save();
        BuildMatrix();
    }

    // ------------------------------------------------------------------ master

    private void MasterToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.NotificationsEnabled = MasterToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void ToastToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.ToastNotificationsEnabled = ToastToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void MissedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.NotifyMissedPrayers = MissedToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void QuietFullscreenToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Settings.QuietAdhanWhenFullscreen = QuietFullscreenToggle.IsOn;
        AppServices.Settings.Save();
    }

    private void SampleButton_Click(object sender, RoutedEventArgs e)
    {
        // Same wording as a real prayer notification, with the app icon (parity).
        var loc = AppServices.Loc;
        var (prayer, at, _) = AppServices.Schedule.NextPrayer();
        var name = loc.PrayerName(prayer);
        var time = Helpers.TimeFormat.Format(at, Settings.Use24HourTime, loc.Culture);
        AppServices.Notifications.Show(
            loc.Format("alert.prayer.title", name),
            loc.Format("alert.prayer.body", name, time, Settings.LocationDisplay),
            "sample-notification");
    }

    private async void WindowsSettingsButton_Click(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri("ms-settings:notifications"));

    private async void RefreshCatalogButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshCatalogButton.IsEnabled = false;
        CatalogStatus.Text = AppServices.Loc.Get("notifications.catalogRefreshing");
        var ok = await AppServices.Catalog.RefreshAsync();
        CatalogStatus.Text = AppServices.Loc.Get(ok
            ? "notifications.catalogRefreshed"
            : "notifications.catalogRefreshFailed");
        RefreshCatalogButton.IsEnabled = true;
        Load();
    }

    private void StopPreviewButton_Click(object sender, RoutedEventArgs e) =>
        AppServices.Audio.Stop();

    private void OnCatalogChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() => { if (!_loading) Load(); });

    private void OnPlaybackStateChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
            StopPreviewButton.Visibility = AppServices.Audio.IsPlaying
                ? Visibility.Visible
                : Visibility.Collapsed);
}
