# PrayerCore

Calculation core of **Muslim Prayer Times** (Windows).
Pure C# (.NET 8, `net8.0`) prayer-time calculation library. No UI, no IO,
no network, no third-party packages. Written clean-room from the standard
published astronomy (NOAA low-precision solar position: mean longitude and
anomaly, equation of centre, apparent longitude, corrected obliquity,
declination, equation of time) and the standard hour-angle event formulas.
No code was copied from the macOS app or any other prayer library; method
angles and precaution minutes are factual parameters of the named
authorities, documented below with their verification level.

## API

```csharp
using PrayerCore;

var dhaka = new Coordinates(23.8103, 90.4125);
PrayerDayTimes times = PrayerCalculator.Calculate(
    dhaka,
    new DateOnly(2026, 1, 1),
    TimeSpan.FromHours(6),                       // caller resolves the time zone
    PrayerCalculationOptions.BangladeshDefault); // Karachi 18/18 + Hanafi

DateTimeOffset fajr = times.Fajr;                // rounded to the nearest minute
DateTimeOffset asr  = times[Prayer.Asr];

NextPrayerResult next = PrayerCalculator.GetNextPrayer(
    dhaka, DateTimeOffset.Now, TimeSpan.FromHours(6),
    PrayerCalculationOptions.BangladeshDefault);
TimeSpan countdown = next.Remaining;
```

Inputs: coordinates, date, UTC offset, calculation method, madhab
(Hanafi shadow factor 2 / Standard factor 1), high-latitude rule,
per-prayer manual adjustment minutes, and precaution minutes.
Output: the six times (Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha) as
`DateTimeOffset`, rounded to the nearest minute. A time may fall on the
neighbouring calendar day in extreme high-latitude cases; the value always
holds the true instant.

Order of adjustments: astronomical time → method's built-in minutes →
precaution minutes (added to Fajr/Dhuhr/Asr/Maghrib/Isha, subtracted from
Sunrise, i.e. always the safe side) → user's manual adjustments → rounding.
Interval-based Isha (Umm al-Qura, or Manual with an interval) is anchored to
the astronomical sunset, so a manual Maghrib shift does not move Isha.

High-latitude rules: `AngleBased` (angle/60 of the night), `MiddleOfNight`,
`OneSeventh`, `Automatic` (one-seventh above 48° latitude, middle of the
night at or below it — the common library recommendation; the macOS app's
exact Automatic resolution is unverified), and `None` (throws when the
twilight angle is never reached).
The rule caps Fajr/Isha at that share of the night and also supplies the
time when the angle is never reached. It is not applied on top of the
Moonsighting Committee method, which carries its own seasonal rule.
Polar day/night (no sunrise or sunset at all) throws
`InvalidOperationException`; choosing a convention for the poles is left to
the app layer, deliberately not invented here.

`IsRamadan` only affects Umm al-Qura (Isha = Maghrib + 120 instead of + 90).
The caller decides whether a date is in Ramadan (see Hijri below).

Ishraq is `PrayerDayTimes.Ishraq` = Sunrise + `IshraqMinutesAfterSunrise`
(default 15, the common "sun a spear's height up" convention; published
guidance commonly says 15–20 minutes). The parity notes confirm the
optional panel row but not the macOS app's exact rule, so the minutes stay
an option. Ishraq is never the highlighted next prayer.

Countdown helpers come in the two parity modes: `GetNextPrayer` /
`CountdownMode.NextPrayer` (time until the next prayer begins) and
`GetCurrentWaqt` / `CountdownMode.CurrentWaqt` (elapsed and remaining in
the running waqt; Fajr ends at Sunrise, Isha at the next Fajr). Between
Sunrise and Dhuhr no fard waqt runs, so current-waqt mode falls back to
next-prayer, exactly as the macOS app does.

Hijri dates come from `HijriCalendar`, the tabular (arithmetic) Islamic
calendar (30/29-day alternating months, 11 leap years per 30-year cycle,
civil epoch JDN 1948440), with a −2..+2 day adjustment parameter. This is
not the Umm al-Qura astronomical calendar and not moon sighting: it can
differ by a day (tabular 1 Muharram 1447 = 27 June 2025 vs Umm al-Qura
26 June 2025; tabular 1 Ramadan 1447 = 18 February 2026, agreeing with
Umm al-Qura). The adjustment setting absorbs the local difference. The
parity notes say the macOS panel shows Umm al-Qura dates; if exact parity
there is required, an Umm al-Qura table must replace or supplement this
arithmetic conversion — flagged, not silently assumed.

## Method parameters and verification

Angles are sun-depression degrees for Fajr/Isha. "Built-in minutes" are the
authority's own precaution (temkin/ihtiyati) shifts, included only where
the authority applies them. Methods without listed minutes carry none,
even though some third-party libraries add small minutes of their own
(e.g. +1 Dhuhr for MWL/ISNA in the Adhan library) — if exact parity with
such a library is ever required, that difference must be decided explicitly.

| Method | Fajr | Isha | Built-in minutes | Verification |
|---|---|---|---|---|
| Diyanet | 18° | 17° | Sunrise −7, Dhuhr +5, Asr +4, Maghrib +7 (temkin) | Angles/temkin as published for Diyanet in several independent method tables. Cross-checked: Istanbul 2026-01-01 published timetable matched within 1 min on all six times. Note: Isha is 17°, not 18°. |
| Muslim World League | 18° | 17° | — | Widely published angles. Cross-checked: London 2026-06-21 angle-based example (Fajr 02:31, Maghrib 21:22, Isha 23:27 BST) matched exactly. |
| ISNA | 15° | 15° | — | Widely published angles. Not yet cross-checked against a published North American timetable. |
| Umm al-Qura | 18.5° | Maghrib +90 (+120 Ramadan) | — | Widely published rule. Cross-checked: Makkah 2026-01-01 published timetable matched exactly on all six times. |
| Egyptian | 19.5° | 17.5° | — | Widely published angles. Not yet cross-checked against a published Egyptian timetable. |
| Karachi | 18° | 18° | — | Widely published angles; Bangladesh default with Hanafi Asr. Cross-checked: Dhaka 2026-01-01 and 2026-06-21 published timetables matched within 1 min. |
| Moonsighting Committee | 18° base | 18° base | Dhuhr +5, Maghrib +3 | Seasonal latitude/season twilight functions (general shafaq) implemented from the committee's published coefficients; Fajr = later of 18° time and seasonal bound, Isha = earlier; one-seventh of the night at \|lat\| ≥ 55. Ahmer/abyad shafaq variants are NOT implemented. Not yet cross-checked against an official committee timetable. |
| JAKIM | 17.5° | 18° | Dhuhr +3, Asr +2, Maghrib +2, Isha +2 (ihtiyati) | Parameters as specified for this project. Published descriptions differ: older method lists give JAKIM Fajr 20°, current e-Solat-based lists give 18°. Against a published Kuala Lumpur timetable (2026-01-01) these parameters land within 1 min on all six times, but the 17.5° Fajr angle itself is not independently verified as JAKIM's official value. |
| Kemenag | 20° | 18° | Fajr +2, Dhuhr +3, Asr +2, Maghrib +3, Isha +2 (ihtiyati) | Angles widely published; ihtiyati set as specified for this project. Cross-checked: Jakarta 2026-01-01 published Kemenag timetable matched within 1 min except Sunrise (+2), because the specified set has no Sunrise ihtiyati (official tables move Terbit earlier). |
| Manual | user angle | user angle or interval | — | User-defined; validated (0 < angle ≤ 30). Also exposes the parity manual-editor fields: Sunrise/Maghrib horizon angle (default 0.833°) and an Asr shadow-factor override. |

## Tests

`tests/PrayerCore.Tests` (xUnit) checks the calculation against published
timetables (each expected value carries its source in a comment, with a
±2 minute tolerance — published tables differ by a minute or two through
rounding, exact city point, and precaution conventions, so tighter claims
would be false precision), plus manual adjustment, precaution, Ramadan
interval, high-latitude rules, next-prayer/countdown, and validation.

`tests/PrayerCore.Tests/verify.py` is an independent Python mirror of the
same formulas; running it prints computed vs published times for every
reference case, so the expected values can be re-checked without .NET.
