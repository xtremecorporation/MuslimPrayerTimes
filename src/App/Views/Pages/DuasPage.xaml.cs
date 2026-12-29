using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>Duas &amp; the 99 names: name of the day, Quranic duas with
/// references, and the full 99 names with meanings.</summary>
public sealed partial class DuasPage : Page
{
    public DuasPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AppServices.Loc.LanguageChanged += OnLanguageChanged;
            Build();
        };
        Unloaded += (_, _) => AppServices.Loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(Build);

    private string Meaning(string en, string bn) =>
        AppServices.Loc.CurrentCode == "bn" ? bn : en;

    private void Build()
    {
        var loc = AppServices.Loc;
        loc.Apply(this);

        var dayOfYear = AppServices.Schedule.NowAtLocation.DayOfYear;
        var daily = DuaData.Names[(dayOfYear - 1) % DuaData.Names.Count];
        DailyNameArabic.Text = daily.Arabic;
        DailyNameText.Text =
            $"{daily.Transliteration} — {Meaning(daily.MeaningEn, daily.MeaningBn)}";

        DuasPanel.Children.Clear();
        foreach (var dua in DuaData.Duas)
        {
            var stack = new StackPanel { Spacing = 8 };
            stack.Children.Add(new TextBlock
            {
                Text = dua.Arabic,
                FontSize = 22,
                TextWrapping = TextWrapping.Wrap,
                FlowDirection = FlowDirection.RightToLeft,
                TextAlignment = TextAlignment.Right,
            });
            stack.Children.Add(new TextBlock
            {
                Text = Meaning(dua.MeaningEn, dua.MeaningBn),
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
            });
            stack.Children.Add(new TextBlock
            {
                Text = dua.Reference,
                FontSize = 12,
                Opacity = 0.7,
            });
            var card = new Border { Child = stack, Padding = new Thickness(24, 20, 24, 20) };
            card.Style = (Style)Application.Current.Resources["CardStyle"];
            DuasPanel.Children.Add(card);
        }

        NamesPanel.Children.Clear();
        for (var i = 0; i < DuaData.Names.Count; i++)
        {
            var name = DuaData.Names[i];
            var grid = new Grid
            {
                Padding = new Thickness(8, 8, 8, 8),
                ColumnSpacing = 16,
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var number = new TextBlock
            {
                Text = (i + 1).ToString(loc.Culture),
                Opacity = 0.6,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var translit = new TextBlock
            {
                Text = name.Transliteration,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var meaning = new TextBlock
            {
                Text = Meaning(name.MeaningEn, name.MeaningBn),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var arabic = new TextBlock
            {
                Text = name.Arabic,
                FontSize = 20,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(number, 0);
            Grid.SetColumn(translit, 1);
            Grid.SetColumn(meaning, 2);
            Grid.SetColumn(arabic, 3);
            grid.Children.Add(number);
            grid.Children.Add(translit);
            grid.Children.Add(meaning);
            grid.Children.Add(arabic);
            NamesPanel.Children.Add(grid);
        }
    }
}
