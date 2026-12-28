namespace PrayerTimes.App.Helpers;

/// <summary>
/// Short Qur'an verses / hadith shown on the Focus Mode overlay (one per block,
/// chosen at random, with source — parity 3.5). The macOS list was not verified
/// from source, so this is our own small, checked collection in English and Bangla;
/// other languages fall back to English.
/// </summary>
public static class FocusVerses
{
    public sealed record Verse(string English, string Bangla, string Source);

    private static readonly Verse[] Verses =
    {
        new("Indeed, prayer has been decreed upon the believers at specified times.",
            "নিশ্চয়ই নামাজ মুমিনদের উপর নির্দিষ্ট সময়ে ফরজ করা হয়েছে।",
            "Qur'an 4:103"),
        new("Maintain with care the obligatory prayers, and stand before Allah, devoutly obedient.",
            "তোমরা নামাজসমূহের যত্ন নাও, বিশেষ করে মধ্যবর্তী নামাজের, এবং আল্লাহর সামনে বিনীতভাবে দাঁড়াও।",
            "Qur'an 2:238"),
        new("Indeed, prayer prohibits immorality and wrongdoing, and the remembrance of Allah is greater.",
            "নিশ্চয়ই নামাজ অশ্লীলতা ও মন্দ কাজ থেকে বিরত রাখে, আর আল্লাহর স্মরণই সর্বশ্রেষ্ঠ।",
            "Qur'an 29:45"),
        new("And establish prayer for My remembrance.",
            "আর আমার স্মরণের জন্য নামাজ কায়েম করো।",
            "Qur'an 20:14"),
        new("Seek help through patience and prayer. Indeed, Allah is with the patient.",
            "ধৈর্য ও নামাজের মাধ্যমে সাহায্য চাও। নিশ্চয়ই আল্লাহ ধৈর্যশীলদের সঙ্গে আছেন।",
            "Qur'an 2:153"),
        new("The first thing a person will be judged for on the Day of Resurrection is the prayer.",
            "কিয়ামতের দিন বান্দার সর্বপ্রথম যে আমলের হিসাব নেওয়া হবে তা হলো নামাজ।",
            "Hadith — Tirmidhi"),
        new("Prayer is light.",
            "নামাজ হলো আলো।",
            "Hadith — Muslim"),
    };

    public static (string Text, string Source) Random(string languageCode)
    {
        var verse = Verses[System.Random.Shared.Next(Verses.Length)];
        return (languageCode == "bn" ? verse.Bangla : verse.English, verse.Source);
    }
}
