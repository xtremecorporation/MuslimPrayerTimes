using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Muslim Player: catalog-driven categories (Quran first; new categories/items
/// pushed to the GitHub catalog appear here automatically). Quran = reciter +
/// 114 surahs, streamed or saved for offline listening, with a now-playing bar.
/// </summary>
public sealed partial class PlayerPage : Page
{
    private readonly List<PlayerTrack> _tracks = new();
    private readonly DispatcherTimer _progressTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(500),
    };
    private bool _updatingSlider;
    private bool _rebuilding;
    private DateTimeOffset _downloadClickedAt;

    public PlayerPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AppServices.Catalog.CatalogChanged += OnCatalogChanged;
            AppServices.Player.StateChanged += OnPlayerStateChanged;
            AppServices.Player.TrackEnded += OnTrackEnded;
            AppServices.Loc.LanguageChanged += OnCatalogChanged;
            _progressTimer.Tick += OnProgressTick;
            _progressTimer.Start();
            RebuildCategories();
            UpdateNowPlaying();
        };
        Unloaded += (_, _) =>
        {
            AppServices.Catalog.CatalogChanged -= OnCatalogChanged;
            AppServices.Player.StateChanged -= OnPlayerStateChanged;
            AppServices.Player.TrackEnded -= OnTrackEnded;
            AppServices.Loc.LanguageChanged -= OnCatalogChanged;
            _progressTimer.Tick -= OnProgressTick;
            _progressTimer.Stop();
        };
    }

    private string Lang => AppServices.Loc.CurrentCode;
    private PlayerCategory? Category =>
        CategoryCombo.SelectedItem is ComboBoxItem { Tag: PlayerCategory category }
            ? category : null;
    private PlayerReciter? Reciter =>
        ReciterCombo.SelectedItem is ComboBoxItem { Tag: PlayerReciter reciter }
            ? reciter : null;

    private void OnCatalogChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(RebuildCategories);

    private void RebuildCategories()
    {
        SearchBox.PlaceholderText = AppServices.Loc.Get("player.searchSurah");
        _rebuilding = true;
        try
        {
            var selectedId = Category?.Id;
            CategoryCombo.Items.Clear();
            // Panel targeting: only categories for this country/city/language.
            var settings = AppServices.Settings.Current;
            var visible = AppServices.Catalog.PlayerCategories
                .Where(c => Targeting.Matches(c.Countries, c.Cities, c.Languages,
                    settings.CountryCode, settings.CityName, Lang))
                .ToList();
            foreach (var category in visible)
            {
                CategoryCombo.Items.Add(new ComboBoxItem
                {
                    Content = category.NameFor(Lang),
                    Tag = category,
                });
            }
            CategoryCombo.SelectedIndex = Math.Max(0,
                visible
                    .Select((c, i) => (c, i))
                    .FirstOrDefault(x => x.c.Id == selectedId).i);
            RebuildReciters();
        }
        finally
        {
            _rebuilding = false;
        }
        RebuildTracks();
    }

    private void RebuildReciters()
    {
        var category = Category;
        var selectedId = Reciter?.Id;
        ReciterCombo.Items.Clear();
        if (category is not null)
        {
            foreach (var reciter in category.Reciters)
            {
                ReciterCombo.Items.Add(new ComboBoxItem
                {
                    Content = reciter.NameFor(Lang),
                    Tag = reciter,
                });
            }
        }
        ReciterCombo.SelectedIndex = ReciterCombo.Items.Count == 0 ? -1 : Math.Max(0,
            (category?.Reciters ?? new List<PlayerReciter>())
                .Select((r, i) => (r, i))
                .FirstOrDefault(x => x.r.Id == selectedId).i);
        ReciterCombo.Visibility = category is { Kind: "quran" } && ReciterCombo.Items.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RebuildTracks()
    {
        _tracks.Clear();
        TrackList.Items.Clear();
        var category = Category;
        if (category is null) return;

        var search = SearchBox.Text?.Trim() ?? "";
        if (category.Kind == "quran")
        {
            if (Reciter is not { } reciter) return;
            foreach (var surah in AppServices.Player.Surahs)
            {
                if (search.Length > 0 &&
                    !surah.NameTransliteration.Contains(search, StringComparison.OrdinalIgnoreCase) &&
                    !surah.NameEnglish.Contains(search, StringComparison.OrdinalIgnoreCase) &&
                    !surah.NameArabic.Contains(search) &&
                    surah.Number.ToString() != search)
                    continue;
                var track = AppServices.Player.TrackForSurah(category, reciter, surah, Lang);
                _tracks.Add(track);
                TrackList.Items.Add(TrackRow(track,
                    $"{surah.Number}. {surah.NameTransliteration}  ·  {surah.NameArabic}",
                    AppServices.Loc.Format("player.ayahs", surah.Ayahs)));
            }
        }
        else
        {
            foreach (var item in category.Items.Where(i => Targeting.Matches(
                i.Countries, i.Cities, i.Languages,
                AppServices.Settings.Current.CountryCode,
                AppServices.Settings.Current.CityName, Lang)))
            {
                var name = item.NameFor(Lang);
                if (search.Length > 0 &&
                    !name.Contains(search, StringComparison.OrdinalIgnoreCase))
                    continue;
                var track = AppServices.Player.TrackForItem(category, item, Lang);
                _tracks.Add(track);
                TrackList.Items.Add(TrackRow(track, name, item.Credit ?? ""));
            }
        }
        HighlightCurrent();
    }

    private ListViewItem TrackRow(PlayerTrack track, string title, string subtitle)
    {
        var loc = AppServices.Loc;
        var downloaded = AppServices.Player.IsDownloaded(track);

        var grid = new Grid { Padding = new Thickness(12, 8, 12, 8), ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock { Text = title, FontSize = 15 });
        texts.Children.Add(new TextBlock
        {
            Text = subtitle + (downloaded
                ? "  ·  " + loc.Get("player.offline")
                : "  ·  " + loc.Get("player.streaming")),
            FontSize = 12,
            Opacity = 0.7,
        });
        grid.Children.Add(texts);

        var downloadButton = new Button
        {
            MinWidth = 40,
            MinHeight = 36,
            Content = new FontIcon
            {
                Glyph = downloaded ? "\uE74D" : "\uE896", // Delete / Download
                FontSize = 14,
            },
        };
        ToolTipService.SetToolTip(downloadButton,
            loc.Get(downloaded ? "player.deleteDownload" : "player.download"));
        downloadButton.Click += async (_, _) =>
        {
            _downloadClickedAt = DateTimeOffset.Now;
            await ToggleDownloadAsync(track, downloadButton);
        };
        Grid.SetColumn(downloadButton, 1);
        grid.Children.Add(downloadButton);

        var playIcon = new FontIcon { Glyph = "\uE768", FontSize = 16, Opacity = 0.75 };
        Grid.SetColumn(playIcon, 2);
        grid.Children.Add(playIcon);

        return new ListViewItem { Content = grid, Tag = track };
    }

    private async Task ToggleDownloadAsync(PlayerTrack track, Button button)
    {
        var loc = AppServices.Loc;
        if (AppServices.Player.IsDownloaded(track))
        {
            AppServices.Player.DeleteDownload(track);
            RebuildTracks();
            return;
        }
        button.IsEnabled = false;
        PlayerStatusText.Visibility = Visibility.Visible;
        try
        {
            var progress = new Progress<double>(p =>
                PlayerStatusText.Text = loc.Format("player.downloading",
                    (int)Math.Round(p * 100)));
            await AppServices.Player.DownloadAsync(track, progress);
            PlayerStatusText.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            CrashLog.Log("MuslimPlayer.Download", ex);
            PlayerStatusText.Text = loc.Get("player.downloadFailed");
        }
        finally
        {
            button.IsEnabled = true;
            RebuildTracks();
        }
    }

    // ------------------------------------------------------------------ events

    private void CategoryCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_rebuilding) return;
        RebuildReciters();
        RebuildTracks();
    }

    private void ReciterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_rebuilding) RebuildTracks();
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            RebuildTracks();
    }

    private void TrackList_ItemClick(object sender, ItemClickEventArgs e)
    {
        // The row's download button sits inside the item; its click also
        // raises ItemClick — ignore that one.
        if (DateTimeOffset.Now - _downloadClickedAt < TimeSpan.FromMilliseconds(400))
            return;
        if (e.ClickedItem is ListViewItem { Tag: PlayerTrack track })
            PlayTrack(track);
    }

    private void PlayTrack(PlayerTrack track)
    {
        PlayerStatusText.Visibility = Visibility.Collapsed;
        if (!AppServices.Player.Play(track))
        {
            PlayerStatusText.Text = AppServices.Loc.Get("player.playFailed");
            PlayerStatusText.Visibility = Visibility.Visible;
        }
        UpdateNowPlaying();
        HighlightCurrent();
    }

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (AppServices.Player.Current is null && _tracks.Count > 0)
            PlayTrack(_tracks[0]);
        else
            AppServices.Player.TogglePlayPause();
        UpdateNowPlaying();
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e) => Step(-1);
    private void NextButton_Click(object sender, RoutedEventArgs e) => Step(+1);

    private void Step(int delta)
    {
        if (_tracks.Count == 0) return;
        var current = AppServices.Player.Current;
        var index = current is null
            ? -1
            : _tracks.FindIndex(t => t.LocalPath == current.LocalPath &&
                                     t.StreamUrl == current.StreamUrl);
        var next = Math.Clamp(index + delta, 0, _tracks.Count - 1);
        PlayTrack(_tracks[next]);
    }

    private void OnTrackEnded(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            // Auto-advance within the visible list (next surah / item).
            var current = AppServices.Player.Current;
            var index = current is null
                ? -1
                : _tracks.FindIndex(t => t.LocalPath == current.LocalPath);
            if (index >= 0 && index + 1 < _tracks.Count)
                PlayTrack(_tracks[index + 1]);
            else
                UpdateNowPlaying();
        });

    private void OnPlayerStateChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(UpdateNowPlaying);

    private void UpdateNowPlaying()
    {
        var player = AppServices.Player;
        NowPlayingText.Text = player.Current?.Title ?? "—";
        NowPlayingSubText.Text = player.Current is { } track
            ? track.Subtitle + "  ·  " + AppServices.Loc.Get(
                player.IsDownloaded(track) ? "player.offline" : "player.streaming")
            : "";
        PlayPauseIcon.Glyph = player.IsPlaying ? "\uE769" : "\uE768"; // Pause / Play
    }

    private void HighlightCurrent()
    {
        var current = AppServices.Player.Current;
        TrackList.SelectedItem = current is null
            ? null
            : TrackList.Items.OfType<ListViewItem>().FirstOrDefault(item =>
                item.Tag is PlayerTrack track && track.LocalPath == current.LocalPath);
    }

    private void OnProgressTick(object? sender, object e)
    {
        var player = AppServices.Player;
        var duration = player.Duration;
        var position = player.Position;
        PositionText.Text = FormatTime(position);
        DurationText.Text = FormatTime(duration);
        if (duration > TimeSpan.Zero)
        {
            _updatingSlider = true;
            ProgressSlider.Value = position.TotalSeconds / duration.TotalSeconds * 100;
            _updatingSlider = false;
        }
    }

    private void ProgressSlider_ValueChanged(object sender,
        Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_updatingSlider) return;
        var duration = AppServices.Player.Duration;
        if (duration > TimeSpan.Zero)
            AppServices.Player.Seek(TimeSpan.FromSeconds(duration.TotalSeconds * e.NewValue / 100));
    }

    private static string FormatTime(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
        : $"{time.Minutes}:{time.Seconds:00}";
}
