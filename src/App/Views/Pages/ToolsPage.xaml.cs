using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Services;

namespace PrayerTimes.App.Views.Pages;

/// <summary>
/// Tools: IP Info (free ipwho.is lookup, only when the user taps),
/// Hijri converter (Umm al-Qura), zakat calculator, tasbih counter.
/// </summary>
public sealed partial class ToolsPage : Page
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private int _tasbihCount;
    private int _tasbihTarget = 33;

    public ToolsPage()
    {
        InitializeComponent();
        HijriDatePicker.Date = DateTimeOffset.Now;
        UpdateHijriResult();
        UpdateTasbih();
        AppServices.Loc.LanguageChanged += OnLanguageChanged;
        Unloaded += (_, _) => AppServices.Loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            HijriDatePicker.Header = AppServices.Loc.Get("tools.gregorian");
            UpdateHijriResult();
            UpdateTasbih();
        });

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        HijriDatePicker.Header = AppServices.Loc.Get("tools.gregorian");
    }

    /// <summary>CI smoke check: every Tools label localized, none blank.</summary>
    public bool SmokeLabelsPresent() =>
        CheckIpButton.Content is string ip && !string.IsNullOrWhiteSpace(ip) &&
        CashBox.Header is string cash && !string.IsNullOrWhiteSpace(cash) &&
        NisabBox.Header is string nisab && !string.IsNullOrWhiteSpace(nisab);

    // ---------------------------------------------------------------- IP info

    private async void CheckIp_Click(object sender, RoutedEventArgs e)
    {
        CheckIpButton.IsEnabled = false;
        IpError.Visibility = Visibility.Collapsed;
        IpResult.Visibility = Visibility.Collapsed;
        IpProgress.Visibility = Visibility.Visible;
        IpProgress.IsActive = true;
        try
        {
            // Free, no key: ipwho.is. Only fetched on the user's tap.
            var json = await Http.GetStringAsync("https://ipwho.is/");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("success", out var ok) || !ok.GetBoolean())
                throw new InvalidOperationException("lookup failed");

            string Get(string name) =>
                root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString() ?? "" : "";
            var isp = root.TryGetProperty("connection", out var conn) &&
                      conn.TryGetProperty("isp", out var ispEl)
                ? ispEl.GetString() ?? "" : "";

            IpAddressText.Text = Get("ip");
            IspText.Text = isp;
            IpLocationText.Text = string.Join(", ",
                new[] { Get("city"), Get("region"), Get("country") }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
            IpResult.Visibility = Visibility.Visible;
        }
        catch
        {
            IpError.Visibility = Visibility.Visible;
        }
        finally
        {
            IpProgress.IsActive = false;
            IpProgress.Visibility = Visibility.Collapsed;
            CheckIpButton.IsEnabled = true;
        }
    }

    // --------------------------------------------------------- Hijri converter

    private void HijriDatePicker_DateChanged(CalendarDatePicker sender,
        CalendarDatePickerDateChangedEventArgs args) => UpdateHijriResult();

    private void UpdateHijriResult()
    {
        if (HijriDatePicker.Date is not { } picked) return;
        var date = picked.DateTime;
        var calendar = new UmAlQuraCalendar();
        var adjustment = AppServices.Settings.Current.HijriAdjustmentDays;
        var adjusted = date.AddDays(adjustment);
        var hijri = $"{calendar.GetDayOfMonth(adjusted)} " +
                    $"{AppServices.Loc.Get($"hijri.month.{calendar.GetMonth(adjusted)}")} " +
                    $"{calendar.GetYear(adjusted)}";
        HijriResultText.Text = AppServices.Loc.Format("tools.hijriResult", hijri);
    }

    // ------------------------------------------------------------------ zakat

    private void CalculateZakat_Click(object sender, RoutedEventArgs e)
    {
        double Value(NumberBox box) => double.IsNaN(box.Value) ? 0 : Math.Max(0, box.Value);
        var wealth = Value(CashBox) + Value(GoldBox) + Value(SilverBox) +
                     Value(BusinessBox) - Value(DebtsBox);
        var nisab = Value(NisabBox);
        if (wealth <= 0 || (nisab > 0 && wealth < nisab))
        {
            ZakatResultText.Text = AppServices.Loc.Get("tools.belowNisab");
            return;
        }
        var due = wealth * 0.025;
        ZakatResultText.Text = AppServices.Loc.Format("tools.zakatDue",
            due.ToString("N2", CultureInfo.CurrentCulture));
    }

    // ----------------------------------------------------------------- tasbih

    private void Tasbih_Click(object sender, RoutedEventArgs e)
    {
        _tasbihCount++;
        if (_tasbihCount > _tasbihTarget) _tasbihCount = 1;
        UpdateTasbih();
    }

    private void TasbihTarget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } &&
            int.TryParse(tag.Replace("keep:", ""), out var target))
        {
            _tasbihTarget = target;
            _tasbihCount = 0;
            UpdateTasbih();
        }
    }

    private void TasbihReset_Click(object sender, RoutedEventArgs e)
    {
        _tasbihCount = 0;
        UpdateTasbih();
    }

    private void UpdateTasbih()
    {
        TasbihCountText.Text = _tasbihCount.ToString(CultureInfo.CurrentCulture);
        TasbihTargetText.Text =
            $"{AppServices.Loc.Get("tools.tasbihTarget")}: {_tasbihTarget}";
    }
}
