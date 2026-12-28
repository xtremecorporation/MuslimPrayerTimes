using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using PrayerTimes.App.Services;
using Windows.System;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// About panel, styled like the X-TREME website product information:
/// icon, name, tagline, version/build, "Made with ❤️ in Bangladesh",
/// X-TREME CORPORATION, website/GitHub buttons, update check, credits,
/// license and privacy. All identity text comes from AppInfo.
/// </summary>
public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
        AppServices.Updates.StateChanged += OnUpdateStateChanged;
        Unloaded += (_, _) => AppServices.Updates.StateChanged -= OnUpdateStateChanged;
    }

    private void Load()
    {
        var loc = AppServices.Loc;

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
            AppIconImage.Source = new BitmapImage(new Uri(iconPath));

        AppNameText.Text = AppInfo.AppName;
        TaglineText.Text = loc.Get("about.tagline");
        VersionText.Text = AppInfo.VersionLine;
        MadeWithText.Text = AppInfo.MadeWithLine;
        CompanyText.Text = AppInfo.CompanyName;
        CreditsText.Text = loc.Get("about.credits.body");
        SoundCreditsText.Text = BuildSoundCredits();

        var lastCheck = AppServices.Settings.Current.LastUpdateCheckUtc;
        UpdateStatus.Text = lastCheck is null
            ? ""
            : loc.Format("about.lastChecked",
                lastCheck.Value.ToLocalTime().ToString("g", loc.Culture));

        loc.Apply(this);
        UpdateUpdateUi();
    }

    private string BuildSoundCredits()
    {
        var lines = AppServices.Catalog.Sounds
            .Select(s => (Name: s.NameFor(AppServices.Loc.CurrentCode), s.Credit, s.License))
            .Where(s => !string.IsNullOrWhiteSpace(s.Credit))
            .Select(s => $"• {s.Name} — {s.Credit}" +
                         (string.IsNullOrWhiteSpace(s.License) ? "" : $" ({s.License})"));
        return string.Join("\n", lines);
    }

    private async void WebsiteButton_Click(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri(AppInfo.WebsiteUrl));

    private async void GitHubButton_Click(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri(AppInfo.GitHubUrl));

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        var loc = AppServices.Loc;
        UpdateButton.IsEnabled = false;
        UpdateStatus.Text = loc.Get("update.checking");
        var status = await AppServices.Updates.CheckAndDownloadAsync(manual: true);
        UpdateStatus.Text = status switch
        {
            "upToDate" => loc.Get("update.upToDate"),
            "downloaded" => loc.Format("update.ready.body",
                AppServices.Updates.PendingVersion ?? ""),
            "notInstalled" => loc.Get("update.notInstalled"),
            "busy" => loc.Get("update.checking"),
            _ => loc.Get("update.failed"),
        };
        UpdateButton.IsEnabled = true;
        UpdateUpdateUi();
    }

    private void RestartUpdateButton_Click(object sender, RoutedEventArgs e) =>
        AppServices.Updates.RestartToUpdate();

    private void OnUpdateStateChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(UpdateUpdateUi);

    private void UpdateUpdateUi()
    {
        var updates = AppServices.Updates;
        UpdateProgress.Visibility = updates.IsDownloading
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateProgress.Value = updates.DownloadPercent;
        if (updates.IsDownloading)
            UpdateStatus.Text = AppServices.Loc.Format(
                "update.downloading", updates.DownloadPercent);
        RestartUpdateButton.Visibility = updates.HasPendingUpdate
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (updates.HasPendingUpdate)
            RestartUpdateButton.Content = AppServices.Loc.Format(
                "menu.restartToUpdate", updates.PendingVersion ?? "");
    }
}
