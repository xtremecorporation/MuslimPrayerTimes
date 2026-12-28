using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Services;
using PrayerTimes.App.Views.Pages;

namespace PrayerTimes.App.Views;

/// <summary>
/// Settings window: General / Location / Calculation / Notifications &amp; Sound,
/// with About at the bottom — mirroring the macOS settings screens.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private static readonly Dictionary<string, Type> Pages = new()
    {
        ["general"] = typeof(GeneralPage),
        ["location"] = typeof(LocationPage),
        ["calculation"] = typeof(CalculationPage),
        ["notifications"] = typeof(NotificationsPage),
        ["focus"] = typeof(FocusPage),
        ["about"] = typeof(AboutPage),
    };

    public SettingsWindow()
    {
        InitializeComponent();
        WindowHelpers.Configure(this, $"{AppInfo.AppName} — Settings", 980, 700);
        AppServices.PickerWindowHandle = WindowHelpers.Handle(this);
        ApplyNavLabels();
        AppServices.Loc.LanguageChanged += (_, _) => DispatcherQueue.TryEnqueue(ApplyNavLabels);
        Nav.SelectedItem = Nav.MenuItems[0];
    }

    public void NavigateTo(string page)
    {
        foreach (var item in Nav.MenuItems.Concat(Nav.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if (item.Tag is string tag && tag == "keep:" + page)
            {
                Nav.SelectedItem = item;
                return;
            }
        }
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string tag } &&
            tag.StartsWith("keep:", StringComparison.Ordinal) &&
            Pages.TryGetValue(tag[5..], out var pageType) &&
            ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
        }
    }

    private void ApplyNavLabels()
    {
        var loc = AppServices.Loc;
        foreach (var item in Nav.MenuItems.Concat(Nav.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if (item.Tag is string tag && tag.StartsWith("keep:", StringComparison.Ordinal))
                item.Content = loc.Get("settings." + tag[5..]);
        }
        Title = $"{AppInfo.AppName} — {loc.Get("settings.title")}";
    }
}
