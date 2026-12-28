using System;

namespace PrayerCore;

/// <summary>A date in the Islamic (Hijri) calendar.</summary>
/// <param name="Year">Hijri year (AH), 1 or later.</param>
/// <param name="Month">Month, 1 (Muharram) to 12 (Dhu al-Hijjah).</param>
/// <param name="Day">Day of month, 1 to 29 or 30 depending on the month.</param>
public readonly record struct HijriDate(int Year, int Month, int Day)
{
    /// <summary>English transliteration of the month name.</summary>
    public string MonthName => HijriCalendar.MonthNames[Month - 1];

    /// <inheritdoc/>
    public override string ToString() => $"{Day} {MonthName} {Year} AH";
}

/// <summary>
/// Conversion between Gregorian dates and the Hijri calendar.
///
/// For 1356-1500 AH (13 March 1937 to 16 November 2077) this is the
/// Umm al-Qura calendar — the published Saudi calendar the macOS app
/// shows — implemented from its published month-length table (each
/// month 29 or 30 days; the table below encodes, per year, which
/// months have 30). It agrees with the Umm al-Qura data in
/// System.Globalization.UmAlQuraCalendar, which the App's panel uses,
/// so core and panel always show the same date.
///
/// Outside that range there is no published Umm al-Qura table, so the
/// tabular (arithmetic) Islamic calendar is used as a fallback:
/// months alternate 30/29 days, Dhu al-Hijjah gains a 30th day in
/// 11 leap years of every 30-year cycle (10631 days), and 1 Muharram
/// 1 AH is Julian day number 1948440 (the civil epoch). The tabular
/// calendar can differ from Umm al-Qura / moon sighting by a day, so
/// at the two table boundaries the fallback may repeat or skip a
/// Hijri date relative to the table; within each regime conversion
/// round-trips exactly.
///
/// The panel's -2..+2 day adjustment absorbs local moon-sighting
/// differences; it is applied by shifting the Gregorian date before
/// conversion, in both regimes.
/// </summary>
public static class HijriCalendar
{
    /// <summary>Julian day number of 1 Muharram 1 AH (civil epoch, tabular).</summary>
    private const long EpochJulianDayNumber = 1948440;

    /// <summary>First Hijri year covered by the Umm al-Qura table.</summary>
    public const int UmmAlQuraFirstYear = 1356;

    /// <summary>Last Hijri year covered by the Umm al-Qura table.</summary>
    public const int UmmAlQuraLastYear = 1500;

    /// <summary>Julian day number of 1 Muharram 1356 AH (13 March 1937).</summary>
    private const long UmmAlQuraEpochJulianDayNumber = 2428606;

    /// <summary>
    /// Umm al-Qura month lengths, 1356-1500 AH: one 12-bit mask per
    /// year, bit (month - 1) set when that month has 30 days (clear
    /// means 29). Transcribed from the published Umm al-Qura calendar
    /// (the same month starts as System.Globalization.UmAlQuraCalendar).
    /// </summary>
    private static readonly ushort[] UmmAlQuraMonthMasks =
    {
        0xEC9, 0xD92, 0xD25, 0xA4D, 0x2AD, 0x56D, 0xB6A, 0xB52, 0xAA5, 0xA4B,
        0x497, 0x937, 0x2B6, 0x575, 0xD6A, 0xD52, 0xA96, 0x92D, 0x25D, 0x4DD,
        0xADA, 0x5D4, 0xDA9, 0xD52, 0xAAA, 0x4D6, 0x9B6, 0x374, 0x769, 0x752,
        0x6A5, 0x54B, 0xAAB, 0x55A, 0xAD5, 0xDD2, 0xDA4, 0xD49, 0xA95, 0x52D,
        0xA5D, 0x55A, 0xAD5, 0x6AA, 0x695, 0x52B, 0xA57, 0x4AE, 0x976, 0x56C,
        0xB55, 0xAAA, 0xA55, 0x4AD, 0x95D, 0x2DA, 0x5D9, 0xDB2, 0xBA4, 0xB4A,
        0xA55, 0x2B5, 0x575, 0xB6A, 0xBD2, 0xBC4, 0xB89, 0xA95, 0x52D, 0x5AD,
        0xB6A, 0x6D4, 0xDC9, 0xD92, 0xAA6, 0x956, 0x2AE, 0x56D, 0x36A, 0xB55,
        0xAAA, 0x94D, 0x49D, 0x95D, 0x2BA, 0x5B5, 0x5AA, 0xD55, 0xA9A, 0x92E,
        0x26E, 0x55D, 0xADA, 0x6D4, 0x6A5, 0x54B, 0xA97, 0x54E, 0xAAE, 0x5AC,
        0xBA9, 0xD92, 0xB25, 0x64B, 0xCAB, 0x55A, 0xB55, 0x6D2, 0xEA5, 0xE4A,
        0xA95, 0x52D, 0xAAD, 0x36C, 0x759, 0x6D2, 0x695, 0x52D, 0xA5B, 0x4BA,
        0x9BA, 0x3B4, 0xB69, 0xB52, 0xAA6, 0x4B6, 0x96D, 0x2EC, 0x6D9, 0xEB2,
        0xD54, 0xD2A, 0xA56, 0x4AE, 0x96D, 0xD6A, 0xB54, 0xB29, 0xA93, 0x52B,
        0xA57, 0x536, 0xAB5, 0x6AA, 0xE93,
    };

    /// <summary>
    /// Days from 1 Muharram 1356 to 1 Muharram of each table year,
    /// plus one trailing entry for the day after 1500 AH ends.
    /// </summary>
    private static readonly int[] UmmAlQuraDaysBeforeYear = BuildDaysBeforeYear();

    private static int[] BuildDaysBeforeYear()
    {
        var days = new int[UmmAlQuraMonthMasks.Length + 1];
        for (int i = 0; i < UmmAlQuraMonthMasks.Length; i++)
        {
            days[i + 1] = days[i] + YearLengthFromMask(UmmAlQuraMonthMasks[i]);
        }

        return days;
    }

    private static int YearLengthFromMask(ushort mask)
    {
        int length = 29 * 12;
        for (int month = 0; month < 12; month++)
        {
            if ((mask & (1 << month)) != 0)
            {
                length++;
            }
        }

        return length;
    }

    private static bool InUmmAlQuraRange(int year) =>
        year >= UmmAlQuraFirstYear && year <= UmmAlQuraLastYear;

    /// <summary>English transliterations of the twelve month names.</summary>
    public static readonly string[] MonthNames =
    {
        "Muharram", "Safar", "Rabi' al-Awwal", "Rabi' al-Thani",
        "Jumada al-Ula", "Jumada al-Akhirah", "Rajab", "Sha'ban",
        "Ramadan", "Shawwal", "Dhu al-Qa'dah", "Dhu al-Hijjah",
    };

    /// <summary>
    /// Converts a Gregorian date to its Hijri date: Umm al-Qura for
    /// 1356-1500 AH, tabular outside that range.
    /// </summary>
    /// <param name="date">Gregorian calendar date.</param>
    /// <param name="adjustmentDays">
    /// Local adjustment, -2 to +2 days, added to the Gregorian date before
    /// converting (positive shows a later Hijri date).
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Adjustment outside -2..+2, or the date is before 1 Muharram 1 AH.
    /// </exception>
    public static HijriDate FromGregorian(DateOnly date, int adjustmentDays = 0)
    {
        ValidateAdjustment(adjustmentDays);
        long julianDayNumber = JulianDayNumber(date.AddDays(adjustmentDays));

        long tableDays = julianDayNumber - UmmAlQuraEpochJulianDayNumber;
        if (tableDays >= 0 && tableDays < UmmAlQuraDaysBeforeYear[^1])
        {
            int yearIndex = Array.BinarySearch(UmmAlQuraDaysBeforeYear, (int)tableDays);
            if (yearIndex < 0)
            {
                yearIndex = ~yearIndex - 1;
            }

            int year = UmmAlQuraFirstYear + yearIndex;
            int dayOfYear = (int)tableDays - UmmAlQuraDaysBeforeYear[yearIndex];
            ushort mask = UmmAlQuraMonthMasks[yearIndex];
            int month = 1;
            while (true)
            {
                int monthLength = (mask & (1 << (month - 1))) != 0 ? 30 : 29;
                if (dayOfYear < monthLength)
                {
                    return new HijriDate(year, month, dayOfYear + 1);
                }

                dayOfYear -= monthLength;
                month++;
            }
        }

        return TabularFromJulianDayNumber(julianDayNumber, date);
    }

    /// <summary>
    /// Converts a Hijri date back to its Gregorian date; the exact
    /// inverse of <see cref="FromGregorian"/> for the same adjustment
    /// (Umm al-Qura for 1356-1500 AH, tabular outside).
    /// </summary>
    /// <param name="hijri">Hijri date to convert.</param>
    /// <param name="adjustmentDays">Local adjustment, -2 to +2 days.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Adjustment outside -2..+2, or the Hijri date does not exist
    /// (for example 30 Safar in a year whose Safar has 29 days).
    /// </exception>
    public static DateOnly ToGregorian(HijriDate hijri, int adjustmentDays = 0)
    {
        ValidateAdjustment(adjustmentDays);
        if (hijri.Year < 1 || hijri.Month < 1 || hijri.Month > 12
            || hijri.Day < 1 || hijri.Day > DaysInMonth(hijri.Year, hijri.Month))
        {
            throw new ArgumentOutOfRangeException(
                nameof(hijri), hijri, "This Hijri date does not exist.");
        }

        long julianDayNumber;
        if (InUmmAlQuraRange(hijri.Year))
        {
            int yearIndex = hijri.Year - UmmAlQuraFirstYear;
            ushort mask = UmmAlQuraMonthMasks[yearIndex];
            int daysBeforeMonth = 0;
            for (int month = 1; month < hijri.Month; month++)
            {
                daysBeforeMonth += (mask & (1 << (month - 1))) != 0 ? 30 : 29;
            }

            julianDayNumber = UmmAlQuraEpochJulianDayNumber
                + UmmAlQuraDaysBeforeYear[yearIndex]
                + daysBeforeMonth
                + (hijri.Day - 1);
        }
        else
        {
            julianDayNumber = EpochJulianDayNumber
                + DaysBeforeYear(hijri.Year)
                + DaysBeforeMonth(hijri.Month)
                + (hijri.Day - 1);
        }

        return DateFromJulianDayNumber(julianDayNumber).AddDays(-adjustmentDays);
    }

    /// <summary>Whether a Hijri year is a 355-day leap year.</summary>
    /// <param name="year">Hijri year.</param>
    public static bool IsLeapYear(int year) => DaysInYear(year) == 355;

    /// <summary>Number of days in a Hijri year (354 or 355).</summary>
    /// <param name="year">Hijri year.</param>
    public static int DaysInYear(int year) =>
        InUmmAlQuraRange(year)
            ? YearLengthFromMask(UmmAlQuraMonthMasks[year - UmmAlQuraFirstYear])
            : (int)(DaysBeforeYear(year + 1L) - DaysBeforeYear(year));

    /// <summary>Number of days in a Hijri month (29 or 30).</summary>
    /// <param name="year">Hijri year.</param>
    /// <param name="month">Month, 1 to 12.</param>
    /// <exception cref="ArgumentOutOfRangeException">Month outside 1..12.</exception>
    public static int DaysInMonth(int year, int month)
    {
        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(
                nameof(month), month, "Month must be between 1 and 12.");
        }

        if (InUmmAlQuraRange(year))
        {
            ushort mask = UmmAlQuraMonthMasks[year - UmmAlQuraFirstYear];
            return (mask & (1 << (month - 1))) != 0 ? 30 : 29;
        }

        if (month == 12)
        {
            return IsLeapYear(year) ? 30 : 29;
        }

        return month % 2 == 1 ? 30 : 29;
    }

    private static HijriDate TabularFromJulianDayNumber(long julianDayNumber, DateOnly originalDate)
    {
        long daysSinceEpoch = julianDayNumber - EpochJulianDayNumber;
        if (daysSinceEpoch < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(originalDate), originalDate, "Date is before 1 Muharram 1 AH.");
        }

        // Estimate the year from the 10631-day / 30-year cycle, then correct
        // by at most a year in either direction.
        long year = (30 * daysSinceEpoch + 10646) / 10631;
        if (year < 1)
        {
            year = 1;
        }

        while (DaysBeforeYear(year + 1) <= daysSinceEpoch)
        {
            year++;
        }

        while (DaysBeforeYear(year) > daysSinceEpoch)
        {
            year--;
        }

        long dayOfYear = daysSinceEpoch - DaysBeforeYear(year); // 0-based
        long month = Math.Min(12, dayOfYear * 2 / 59 + 1);
        while (month < 12 && DaysBeforeMonth(month + 1) <= dayOfYear)
        {
            month++;
        }

        while (DaysBeforeMonth(month) > dayOfYear)
        {
            month--;
        }

        long day = dayOfYear - DaysBeforeMonth(month) + 1;
        return new HijriDate((int)year, (int)month, (int)day);
    }

    private static void ValidateAdjustment(int adjustmentDays)
    {
        if (adjustmentDays < -2 || adjustmentDays > 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(adjustmentDays), adjustmentDays,
                "Hijri day adjustment must be between -2 and +2 days.");
        }
    }

    /// <summary>
    /// Tabular days from 1 Muharram 1 AH to 1 Muharram of
    /// <paramref name="year"/>: 354 per year plus the leap days of the
    /// 30-year cycle (leap years 2, 5, 7, 10, 13, 16, 18, 21, 24, 26,
    /// 29 of each cycle).
    /// </summary>
    private static long DaysBeforeYear(long year) =>
        354 * (year - 1) + (11 * year + 3) / 30;

    /// <summary>Tabular days from 1 Muharram to the first of <paramref name="month"/> (alternating 30/29).</summary>
    private static long DaysBeforeMonth(long month) =>
        (59 * (month - 1) + 1) / 2; // ceiling of 29.5 * (month - 1)

    /// <summary>Julian day number of a Gregorian date (Fliegel-Van Flandern).</summary>
    private static long JulianDayNumber(DateOnly date)
    {
        long a = (14 - date.Month) / 12;
        long y = date.Year + 4800 - a;
        long m = date.Month + 12 * a - 3;
        return date.Day
            + (153 * m + 2) / 5
            + 365 * y
            + y / 4
            - y / 100
            + y / 400
            - 32045;
    }

    /// <summary>Gregorian date of a Julian day number (Fliegel-Van Flandern).</summary>
    private static DateOnly DateFromJulianDayNumber(long julianDayNumber)
    {
        long a = julianDayNumber + 32044;
        long b = (4 * a + 3) / 146097;
        long c = a - 146097 * b / 4;
        long d = (4 * c + 3) / 1461;
        long e = c - 1461 * d / 4;
        long m = (5 * e + 2) / 153;
        long day = e - (153 * m + 2) / 5 + 1;
        long month = m + 3 - 12 * (m / 10);
        long year = 100 * b + d - 4800 + m / 10;
        return new DateOnly((int)year, (int)month, (int)day);
    }
}
