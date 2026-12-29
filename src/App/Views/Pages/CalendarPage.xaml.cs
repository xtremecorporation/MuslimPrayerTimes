using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Calendar: a whole month of prayer times, month navigation, today highlighted.
/// Ramadan days add Sehri (ends at Fajr) and Iftar (at Maghrib) columns.
/// </summary>
public sealed partial class CalendarPage : Page
{
    private static readonly UmAlQuraCalendar Hijri = new();
    private DateOnly _month; // first day of the shown month

    public CalendarPage()
    {
        InitializeComponent();
        _month = FirstOfMonth(AppServices.Schedule.NowAtLocation);
        Loaded += (_, _) =>
        {
            AppServices.Settings.SettingsChanged += OnChanged;
            AppServices.Loc.LanguageChanged += OnChanged;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            AppServices.Settings.SettingsChanged -= OnChanged;
            AppServices.Loc.LanguageChanged -= OnChanged;
        };
    }

    private void OnChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(Refresh);

    private static DateOnly FirstOfMonth(DateTimeOffset date) =>
        new(date.Year, date.Month, 1);

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        _month = _month.AddMonths(-1);
        Refresh();
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        _month = _month.AddMonths(1);
        Refresh();
    }

    private void TodayButton_Click(object sender, RoutedEventArgs e)
    {
        _month = FirstOfMonth(AppServices.Schedule.NowAtLocation);
        Refresh();
    }

    private bool IsRamadan(DateOnly date)
    {
        try
        {
            var adjusted = date.AddDays(
                Math.Clamp(AppServices.Settings.Current.HijriAdjustmentDays, -2, 2));
            return Hijri.GetMonth(adjusted.ToDateTime(TimeOnly.MinValue)) == 9;
        }
        catch
        {
            return false;
        }
    }

    private void Refresh()
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        var schedule = AppServices.Schedule;
        var today = DateOnly.FromDateTime(schedule.NowAtLocation.DateTime);
        var daysInMonth = DateTime.DaysInMonth(_month.Year, _month.Month);
        var anyRamadan = Enumerable.Range(0, daysInMonth)
            .Any(i => IsRamadan(_month.AddDays(i)));

        MonthText.Text = _month.ToDateTime(TimeOnly.MinValue)
            .ToString("MMMM yyyy", loc.Culture);
        RamadanNote.Visibility = anyRamadan ? Visibility.Visible : Visibility.Collapsed;

        TablePanel.Children.Clear();
        TablePanel.Children.Add(HeaderRow(anyRamadan));

        for (var i = 0; i < daysInMonth; i++)
        {
            var date = _month.AddDays(i);
            PrayerDay day;
            try { day = schedule.GetDay(date); }
            catch { continue; }
            TablePanel.Children.Add(DayRow(date, day, date == today, anyRamadan));
        }

        // Bring today's highlighted row into view (it sits below the fold
        // late in the month). Same schedule service as Home, so the Dhuhr
        // precaution (+3 for Bangladesh) matches everywhere.
        if (_month.Year == today.Year && _month.Month == today.Month)
        {
            var todayIndex = today.Day; // header row + (day - 1)
            DispatcherQueue.TryEnqueue(() =>
            {
                if (todayIndex < TablePanel.Children.Count &&
                    TablePanel.Children[todayIndex] is FrameworkElement row)
                    row.StartBringIntoView(new BringIntoViewOptions
                    {
                        VerticalAlignmentRatio = 0.5,
                    });
            });
        }
    }

    private Grid HeaderRow(bool ramadan)
    {
        var loc = AppServices.Loc;
        var headers = new List<string> { loc.Get("calendar.date") };
        if (ramadan) headers.Add(loc.Get("calendar.sehri"));
        headers.AddRange(Enum.GetValues<PrayerName>().Select(loc.PrayerName));
        if (ramadan) headers.Add(loc.Get("calendar.iftar"));

        var grid = MakeGrid(headers.Count);
        for (var i = 0; i < headers.Count; i++)
        {
            var text = Cell(headers[i], header: true);
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }
        return grid;
    }

    private Border DayRow(DateOnly date, PrayerDay day, bool isToday, bool ramadanColumn)
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;
        var ramadan = ramadanColumn && IsRamadan(date);
        string Time(PrayerName prayer) => day.Times.TryGetValue(prayer, out var at)
            ? TimeFormat.Format(at, settings.Use24HourTime, loc.Culture)
            : "—";

        var cells = new List<string>
        {
            date.ToDateTime(TimeOnly.MinValue).ToString("ddd d", loc.Culture),
        };
        if (ramadanColumn) cells.Add(ramadan ? Time(PrayerName.Fajr) : "—");
        cells.AddRange(Enum.GetValues<PrayerName>().Select(Time));
        if (ramadanColumn) cells.Add(ramadan ? Time(PrayerName.Maghrib) : "—");

        var grid = MakeGrid(cells.Count);
        for (var i = 0; i < cells.Count; i++)
        {
            var text = Cell(cells[i], header: false, bold: isToday);
            if (isToday) text.Foreground = new SolidColorBrush(Colors.White);
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }

        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = isToday
                ? (Brush)Application.Current.Resources["BrandGreenBrush"]
                : null,
            Child = grid,
        };
    }

    private static Grid MakeGrid(int columns)
    {
        var grid = new Grid { Padding = new Thickness(12, 8, 12, 8), ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        for (var i = 1; i < columns; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
                MinWidth = 76,
            });
        return grid;
    }

    private static TextBlock Cell(string text, bool header, bool bold = false) => new()
    {
        Text = text,
        FontSize = header ? 12 : 14,
        FontWeight = header || bold ? FontWeights.SemiBold : FontWeights.Normal,
        Opacity = header ? 0.7 : 1.0,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
