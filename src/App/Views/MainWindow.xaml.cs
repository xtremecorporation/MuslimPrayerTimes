using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Services;
using PrayerTimes.App.Views.Pages;

namespace PrayerTimes.App.Views;

/// <summary>
/// The full functional main window (double-click the app icon / tray icon):
/// Home, Qibla, Calendar and Muslim Player in the side list, Settings pinned
/// at the bottom with its pages underneath. The tray panel stays as it was.
/// </summary>
public sealed partial class MainWindow : Window
{
    private static readonly Dictionary<string, Type> Pages = new()
    {
        ["home"] = typeof(HomePage),
        ["qibla"] = typeof(QiblaPage),
        ["calendar"] = typeof(CalendarPage),
        ["player"] = typeof(PlayerPage),
        ["duas"] = typeof(DuasPage),
        ["tools"] = typeof(ToolsPage),
        ["general"] = typeof(GeneralPage),
        ["location"] = typeof(LocationPage),
        ["calculation"] = typeof(CalculationPage),
        ["notifications"] = typeof(NotificationsPage),
        ["focus"] = typeof(FocusPage),
        ["about"] = typeof(AboutPage),
    };

    private static readonly HashSet<string> SettingsPages = new()
    {
        "general", "location", "calculation", "notifications", "focus", "about",
    };

    public MainWindow()
    {
        InitializeComponent();
        WindowHelpers.Configure(this, AppInfo.AppName, 1120, 760);
        AppServices.PickerWindowHandle = WindowHelpers.Handle(this);
        AppNameText.Text = AppInfo.AppName;
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(logoPath))
            LogoImage.Source = new BitmapImage(new Uri(logoPath));
        ApplyNavLabels();
        RefreshHint();
        AppServices.Loc.LanguageChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            ApplyNavLabels();
            RefreshHint();
        });
        AppServices.Scheduler.Tick += (_, _) => DispatcherQueue.TryEnqueue(RefreshHint);
        Nav.SelectedItem = Nav.MenuItems[0];
    }

    /// <summary>Opens a section: home/qibla/calendar/player or a settings page id.</summary>
    public void NavigateTo(string? section)
    {
        var target = string.IsNullOrWhiteSpace(section) ? "home" : section;
        if (target == "settings") target = "general";
        foreach (var item in AllItems())
        {
            if (item.Tag is string tag && tag == target)
            {
                if (SettingsPages.Contains(target))
                    ExpandSettings();
                Nav.SelectedItem = item;
                NavigateFrame(target);
                return;
            }
        }
    }

    private IEnumerable<NavigationViewItem> AllItems()
    {
        foreach (var item in Nav.MenuItems.OfType<NavigationViewItem>())
            yield return item;
        foreach (var item in Nav.FooterMenuItems.OfType<NavigationViewItem>())
        {
            yield return item;
            foreach (var child in item.MenuItems.OfType<NavigationViewItem>())
                yield return child;
        }
    }

    private void ExpandSettings()
    {
        foreach (var item in Nav.FooterMenuItems.OfType<NavigationViewItem>())
            if (item.Tag as string == "settings")
                item.IsExpanded = true;
    }

    private void Nav_SelectionChanged(NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string tag })
            NavigateFrame(tag);
    }

    // Footer child items (Focus Mode, About, ...) did not always move the
    // highlight, leaving a stale section lit. Invoking an item always
    // selects exactly that item and opens its page.
    private void Nav_ItemInvoked(NavigationView sender,
        NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is NavigationViewItem { Tag: string tag } item &&
            Pages.ContainsKey(tag))
        {
            if (SettingsPages.Contains(tag))
                ExpandSettings();
            Nav.SelectedItem = item;
            NavigateFrame(tag);
        }
    }

    private void NavigateFrame(string tag)
    {
        if (Pages.TryGetValue(tag, out var pageType) &&
            ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
            if (ContentFrame.Content is FrameworkElement root)
            {
                AppServices.Loc.Apply(root);
                root.Loaded += (_, _) => AppServices.Loc.Apply(root);
            }
        }
    }

    private void RefreshHint()
    {
        try
        {
            var settings = AppServices.Settings.Current;
            var loc = AppServices.Loc;
            var (nextPrayer, nextAt, _) = AppServices.Schedule.NextPrayer();
            NextPrayerHint.Text =
                $"{loc.PrayerName(nextPrayer)} · " +
                TimeFormat.Format(nextAt, settings.Use24HourTime, loc.Culture);
        }
        catch
        {
            NextPrayerHint.Text = "";
        }
    }

    private void ApplyNavLabels()
    {
        var loc = AppServices.Loc;
        foreach (var item in AllItems())
        {
            if (item.Tag is not string tag) continue;
            item.Content = tag switch
            {
                "home" => loc.Get("nav.home"),
                "qibla" => loc.Get("nav.qibla"),
                "calendar" => loc.Get("nav.calendar"),
                "player" => loc.Get("nav.player"),
                "duas" => loc.Get("nav.duas"),
                "tools" => loc.Get("nav.tools"),
                "settings" => loc.Get("nav.settings"),
                _ => loc.Get("settings." + tag),
            };
        }
        Title = AppInfo.AppName;
    }
}
