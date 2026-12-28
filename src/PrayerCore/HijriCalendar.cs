using System;

namespace PrayerCore;

/// <summary>A date in the tabular (arithmetic) Islamic calendar.</summary>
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
/// Conversion between Gregorian dates and the tabular (arithmetic) Islamic
/// calendar: months alternate 30/29 days, Dhu al-Hijjah gains a 30th day in
/// 11 leap years of every 30-year cycle (10631 days), and 1 Muharram 1 AH
/// is Julian day number 1948440 (the civil epoch, Friday 16 July 622 Julian
/// / 19 July 622 proleptic Gregorian).
///
/// This is an arithmetic calendar, not the Umm al-Qura astronomical
/// calendar and not moon sighting: it can differ from either by a day
/// (for example tabular 1 Muharram 1447 is 27 June 2025 while Umm al-Qura
/// gives 26 June 2025). The panel's -2..+2 day adjustment exists exactly
/// to absorb that local difference; it is applied by shifting the
/// Gregorian date before conversion.
/// </summary>
public static class HijriCalendar
{
    /// <summary>Julian day number of 1 Muharram 1 AH (civil epoch).</summary>
    private const long EpochJulianDayNumber = 1948440;

    /// <summary>English transliterations of the twelve month names.</summary>
    public static readonly string[] MonthNames =
    {
        "Muharram", "Safar", "Rabi' al-Awwal", "Rabi' al-Thani",
        "Jumada al-Ula", "Jumada al-Akhirah", "Rajab", "Sha'ban",
        "Ramadan", "Shawwal", "Dhu al-Qa'dah", "Dhu al-Hijjah",
    };

    /// <summary>
    /// Converts a Gregorian date to its tabular Hijri date.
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
        long daysSinceEpoch =
            JulianDayNumber(date.AddDays(adjustmentDays)) - EpochJulianDayNumber;
        if (daysSinceEpoch < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(date), date, "Date is before 1 Muharram 1 AH.");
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

    /// <summary>
    /// Converts a tabular Hijri date back to its Gregorian date; the exact
    /// inverse of <see cref="FromGregorian"/> for the same adjustment.
    /// </summary>
    /// <param name="hijri">Hijri date to convert.</param>
    /// <param name="adjustmentDays">Local adjustment, -2 to +2 days.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Adjustment outside -2..+2, or the Hijri date does not exist
    /// (for example 30 Safar, or 30 Dhu al-Hijjah in a common year).
    /// </exception>
    public static DateOnly ToGregorian(HijriDate hijri, int adjustmentDays = 0)
    {
        ValidateAdjustment(adjustmentDays);
        if (hijri.Year < 1 || hijri.Month < 1 || hijri.Month > 12
            || hijri.Day < 1 || hijri.Day > DaysInMonth(hijri.Year, hijri.Month))
        {
            throw new ArgumentOutOfRangeException(
                nameof(hijri), hijri, "This Hijri date does not exist in the tabular calendar.");
        }

        long julianDayNumber = EpochJulianDayNumber
            + DaysBeforeYear(hijri.Year)
            + DaysBeforeMonth(hijri.Month)
            + (hijri.Day - 1);
        return DateFromJulianDayNumber(julianDayNumber).AddDays(-adjustmentDays);
    }

    /// <summary>Whether a Hijri year is a 355-day leap year in the 30-year cycle.</summary>
    /// <param name="year">Hijri year.</param>
    public static bool IsLeapYear(int year) => DaysInYear(year) == 355;

    /// <summary>Number of days in a Hijri year (354 or 355).</summary>
    /// <param name="year">Hijri year.</param>
    public static int DaysInYear(int year) =>
        (int)(DaysBeforeYear(year + 1L) - DaysBeforeYear(year));

    /// <summary>Number of days in a Hijri month (29 or 30).</summary>
    /// <param name="year">Hijri year (only matters for Dhu al-Hijjah).</param>
    /// <param name="month">Month, 1 to 12.</param>
    /// <exception cref="ArgumentOutOfRangeException">Month outside 1..12.</exception>
    public static int DaysInMonth(int year, int month)
    {
        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(
                nameof(month), month, "Month must be between 1 and 12.");
        }

        if (month == 12)
        {
            return IsLeapYear(year) ? 30 : 29;
        }

        return month % 2 == 1 ? 30 : 29;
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
    /// Days from 1 Muharram 1 AH to 1 Muharram of <paramref name="year"/>:
    /// 354 per year plus the leap days of the 30-year cycle
    /// (leap years 2, 5, 7, 10, 13, 16, 18, 21, 24, 26, 29 of each cycle).
    /// </summary>
    private static long DaysBeforeYear(long year) =>
        354 * (year - 1) + (11 * year + 3) / 30;

    /// <summary>Days from 1 Muharram to the first of <paramref name="month"/> (alternating 30/29).</summary>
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
