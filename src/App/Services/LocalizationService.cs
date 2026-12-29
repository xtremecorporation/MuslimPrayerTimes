using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PrayerTimes.App.Models;

namespace PrayerTimes.App.Services;

/// <summary>
/// Language packs: flat JSON dictionaries, one file per language.
///   Assets\Languages\en.json, bn.json, ar.json, ...   (bundled)
///   %LocalAppData%\PrayerTimes\Data\Languages\xx.json (catalog update, wins over bundled)
/// Format: { "app.nextPrayer": "Next prayer", "prayer.fajr": "Fajr", ... }
/// A missing key falls back to English, then to the key itself — never a crash, never a
/// half-translated guess. Languages without a pack are listed with
/// TranslationAvailable=false and the UI says English will be used for now.
///
/// XAML controls opt in with Tag="key"; <see cref="Apply"/> walks the visual tree and sets
/// Text / Content / Header / PlaceholderText. Dynamic strings use <see cref="Get"/>.
/// </summary>
public sealed class LocalizationService
{
    /// <summary>
    /// Languages the app knows about. The first release ships packs for the macOS set
    /// (Bangla, English, Arabic, Turkish) plus the large Muslim-majority countries;
    /// availability is detected from the pack files actually present, so adding a pack
    /// (bundled or via catalog) needs no code change.
    /// </summary>
    private static readonly (string Code, string English, string Native, bool Rtl)[] KnownLanguages =
    {
        ("en", "English",    "English",    false),
        ("bn", "Bangla",     "বাংলা",       false),
        ("ar", "Arabic",     "العربية",     true),
        ("tr", "Turkish",    "Türkçe",     false),
        ("ur", "Urdu",       "اردو",        true),
        ("hi", "Hindi",      "हिन्दी",       false),
        ("id", "Indonesian", "Bahasa Indonesia", false),
        ("ms", "Malay",      "Bahasa Melayu",    false),
        ("fa", "Persian",    "فارسی",       true),
        ("fr", "French",     "Français",   false),
        ("ps", "Pashto",     "پښتو",        true),
        ("ha", "Hausa",      "Hausa",      false),
        ("sw", "Swahili",    "Kiswahili",  false),
        ("de", "German",     "Deutsch",    false),
        ("es", "Spanish",    "Español",    false),
        ("ru", "Russian",    "Русский",    false),
        ("zh", "Chinese",    "中文",         false),
        ("ja", "Japanese",   "日本語",       false),
        ("ko", "Korean",     "한국어",       false),
        ("pt", "Portuguese", "Português",  false),
        ("it", "Italian",    "Italiano",   false),
        ("nl", "Dutch",      "Nederlands", false),
        ("pl", "Polish",     "Polski",     false),
        ("uz", "Uzbek",      "O'zbek",     false),
        ("kk", "Kazakh",     "Қазақша",     false),
        ("az", "Azerbaijani","Azərbaycan", false),
        ("ta", "Tamil",      "தமிழ்",        false),
        ("te", "Telugu",     "తెలుగు",      false),
        ("ml", "Malayalam",  "മലയാളം",      false),
        ("th", "Thai",       "ไทย",         false),
        ("vi", "Vietnamese", "Tiếng Việt", false),
        ("so", "Somali",     "Soomaali",   false),
        ("am", "Amharic",    "አማርኛ",       false),
        ("ku", "Kurdish",    "Kurdî",      false),
        ("sd", "Sindhi",     "سنڌي",        true),
        ("pa", "Punjabi",    "ਪੰਜਾਬੀ",      false),
        ("gu", "Gujarati",   "ગુજરાતી",     false),
        ("mr", "Marathi",    "मराठी",       false),
        ("ne", "Nepali",     "नेपाली",      false),
        ("si", "Sinhala",    "සිංහල",       false),
        ("my", "Burmese",    "မြန်မာ",       false),
        ("km", "Khmer",      "ខ្មែរ",        false),
        ("lo", "Lao",        "ລາວ",         false),
        ("ka", "Georgian",   "ქართული",     false),
        ("hy", "Armenian",   "Հայերեն",     false),
        ("he", "Hebrew",     "עברית",       true),
        ("el", "Greek",      "Ελληνικά",    false),
        ("sv", "Swedish",    "Svenska",    false),
        ("da", "Danish",     "Dansk",      false),
        ("no", "Norwegian",  "Norsk",      false),
        ("fi", "Finnish",    "Suomi",      false),
        ("cs", "Czech",      "Čeština",    false),
        ("sk", "Slovak",     "Slovenčina", false),
        ("hu", "Hungarian",  "Magyar",     false),
        ("ro", "Romanian",   "Română",     false),
        ("bg", "Bulgarian",  "Български",  false),
        ("sr", "Serbian",    "Српски",     false),
        ("hr", "Croatian",   "Hrvatski",   false),
        ("bs", "Bosnian",    "Bosanski",   false),
        ("sq", "Albanian",   "Shqip",      false),
        ("mk", "Macedonian", "Македонски", false),
        ("uk", "Ukrainian",  "Українська", false),
        ("be", "Belarusian", "Беларуская", false),
        ("lt", "Lithuanian", "Lietuvių",   false),
        ("lv", "Latvian",    "Latviešu",   false),
        ("et", "Estonian",   "Eesti",      false),
        ("sl", "Slovenian",  "Slovenščina",false),
        ("tg", "Tajik",      "Тоҷикӣ",     false),
        ("tk", "Turkmen",    "Türkmen",    false),
        ("ky", "Kyrgyz",     "Кыргызча",   false),
        ("mn", "Mongolian",  "Монгол",     false),
        ("dv", "Dhivehi",    "ދިވެހި",       true),
        ("ug", "Uyghur",     "ئۇيغۇرچە",    true),
        ("bo", "Tibetan",    "བོད་ཡིག",     false),
        ("dz", "Dzongkha",   "རྫོང་ཁ",      false),
        ("ti", "Tigrinya",   "ትግርኛ",       false),
        ("om", "Oromo",      "Afaan Oromoo", false),
        ("yo", "Yoruba",     "Yorùbá",     false),
        ("ig", "Igbo",       "Igbo",       false),
        ("zu", "Zulu",       "isiZulu",    false),
        ("xh", "Xhosa",      "isiXhosa",   false),
        ("af", "Afrikaans",  "Afrikaans",  false),
        ("eu", "Basque",     "Euskara",    false),
        ("ca", "Catalan",    "Català",     false),
        ("gl", "Galician",   "Galego",     false),
        ("cy", "Welsh",      "Cymraeg",    false),
        ("ga", "Irish",      "Gaeilge",    false),
        ("is", "Icelandic",  "Íslenska",   false),
        ("mt", "Maltese",    "Malti",      false),
        ("lb", "Luxembourgish", "Lëtzebuergesch", false),
        ("ht", "Haitian Creole", "Kreyòl",  false),
        ("mg", "Malagasy",   "Malagasy",   false),
        ("fj", "Fijian",     "Vosa Vakaviti", false),
        ("sm", "Samoan",     "Gagana Samoa", false),
        ("to", "Tongan",     "Lea Faka-Tonga", false),
        ("mi", "Māori",      "Te Reo Māori", false),
        ("haw","Hawaiian",   "ʻŌlelo Hawaiʻi", false),
        ("ceb","Cebuano",    "Cebuano",    false),
        ("tl", "Tagalog",    "Tagalog",    false),
        ("jv", "Javanese",   "Basa Jawa",  false),
        ("su", "Sundanese",  "Basa Sunda", false),
        ("mad","Madurese",   "Bhâsa Madhurâ", false),
        ("min","Minangkabau","Baso Minangkabau", false),
        ("ace","Acehnese",   "Bahsa Acèh", false),
        ("ban","Balinese",   "Basa Bali",  false),
        ("bug","Buginese",   "Basa Ugi",   false),
    };

    private readonly SettingsService _settings;
    private Dictionary<string, string> _strings = new();
    private Dictionary<string, string> _english = new();

    public string CurrentCode { get; private set; } = "en";
    public bool IsRtl { get; private set; }
    public CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

    public event EventHandler? LanguageChanged;

    public LocalizationService(SettingsService settings) => _settings = settings;

    /// <summary>All known languages with real pack availability, English first.</summary>
    public IReadOnlyList<LanguageInfo> AvailableLanguages()
    {
        var seen = new HashSet<string>();
        var list = new List<LanguageInfo>();
        foreach (var (code, english, native, rtl) in KnownLanguages)
        {
            if (!seen.Add(code)) continue;
            list.Add(new LanguageInfo(code, english, native, PackExists(code), rtl));
        }
        return list;
    }

    public LanguageInfo? LanguageByCode(string? code) =>
        code is null ? null
        : AvailableLanguages().FirstOrDefault(l =>
            string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));

    public void SetLanguage(string code)
    {
        CurrentCode = string.IsNullOrWhiteSpace(code) ? "en" : code.ToLowerInvariant();
        _english = LoadPack("en");
        _strings = CurrentCode == "en" ? _english : LoadPack(CurrentCode);
        var info = LanguageByCode(CurrentCode);
        IsRtl = info?.IsRtl ?? false;
        try { Culture = CultureInfo.GetCultureInfo(CurrentCode); }
        catch { Culture = CultureInfo.InvariantCulture; }
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Localized string; falls back to English, then to the key.</summary>
    public string Get(string key)
    {
        if (_strings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value)) return value;
        if (_english.TryGetValue(key, out var english) && !string.IsNullOrEmpty(english)) return english;
        return key;
    }

    public string Format(string key, params object[] args)
    {
        try { return string.Format(Culture, Get(key), args); }
        catch { return Get(key); }
    }

    public string PrayerName(PrayerName prayer) => Get("prayer." + prayer.ToString().ToLowerInvariant());

    /// <summary>Sets FlowDirection + all Tag="key" texts under <paramref name="root"/>.</summary>
    public void Apply(FrameworkElement root)
    {
        root.FlowDirection = IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyRecursive(root);
    }

    private void ApplyRecursive(DependencyObject node)
    {
        if (node is FrameworkElement element && element.Tag is string key &&
            key.Contains('.') && !key.StartsWith("keep:", StringComparison.Ordinal))
        {
            var text = Get(key);
            switch (element)
            {
                case TextBlock textBlock: textBlock.Text = text; break;
                case Button button: button.Content = text; break;
                case ToggleSwitch toggle: toggle.Header = text; break;
                case CheckBox checkBox: checkBox.Content = text; break;
                case RadioButton radio: radio.Content = text; break;
                case TextBox textBox: textBox.PlaceholderText = text; break;
                case ComboBox combo: combo.Header = text; break;
                case NumberBox number: number.Header = text; break;
                case Slider slider: slider.Header = text; break;
                case NavigationViewItem navItem: navItem.Content = text; break;
                case Expander expander: expander.Header = text; break;
                case CalendarDatePicker picker: picker.Header = text; break;
                case AutoSuggestBox suggest: suggest.PlaceholderText = text; break;
                case InfoBar infoBar: infoBar.Title = text; break;
            }
        }

        // Walk the LOGICAL tree, not only the visual tree: right after
        // Frame.Navigate the visual tree is not realized yet, which used to
        // leave whole pages (Tools, Home/Qibla titles) without any labels.
        foreach (var child in LogicalChildren(node))
            ApplyRecursive(child);
    }

    private static IEnumerable<DependencyObject> LogicalChildren(DependencyObject node)
    {
        var seen = new HashSet<DependencyObject>();
        var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
            if (seen.Add(child)) yield return child;
        }
        IEnumerable<object?> logical = node switch
        {
            Panel panel => panel.Children,
            Border border => new object?[] { border.Child },
            ScrollViewer scroll => new object?[] { scroll.Content },
            ContentControl content => new object?[] { content.Content },
            _ => Array.Empty<object?>(),
        };
        foreach (var item in logical)
            if (item is DependencyObject child && seen.Add(child))
                yield return child;
    }

    private bool PackExists(string code) => FindPackPath(code) is not null;

    private string? FindPackPath(string code)
    {
        var candidates = new[]
        {
            Path.Combine(_settings.UserDataDirectory, "Data", "Languages", code + ".json"),
            Path.Combine(AppContext.BaseDirectory, "Assets", "Languages", code + ".json"),
            Path.Combine(AppContext.BaseDirectory, "Data", "Languages", code + ".json"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private Dictionary<string, string> LoadPack(string code)
    {
        var path = FindPackPath(code);
        if (path is null) return new Dictionary<string, string>();
        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                   ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }
}
