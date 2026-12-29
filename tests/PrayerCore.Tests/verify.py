#!/usr/bin/env python3
"""
Python mirror of the PrayerCore calculation, used to cross-check the C#
implementation and the expected values in the xUnit tests.

The astronomy is the standard low-precision solar-position method published
by NOAA (mean longitude/anomaly, equation of centre, apparent longitude,
obliquity, declination, equation of time), re-implemented here from the
formulas. Each prayer event is refined iteratively: guess a local time,
evaluate the sun there, recompute the event, repeat.

Run:  python3 verify.py
It prints the computed times for every test case used in the xUnit suite,
next to the published reference values, with the difference in minutes.
"""

import math
from datetime import date, timedelta

# --------------------------------------------------------------------------
# Solar position (NOAA low-precision formulas)
# --------------------------------------------------------------------------

def julian_day(year, month, day, utc_hours):
    """Julian day for a Gregorian date plus a UTC time-of-day in hours."""
    if month <= 2:
        year -= 1
        month += 12
    a = year // 100
    b = 2 - a + a // 4
    jd = (int(365.25 * (year + 4716)) + int(30.6001 * (month + 1))
          + day + b - 1524.5)
    return jd + utc_hours / 24.0


def sun_position(jd):
    """Return (declination_degrees, equation_of_time_minutes)."""
    t = (jd - 2451545.0) / 36525.0  # Julian centuries since J2000.0

    mean_long = (280.46646 + t * (36000.76983 + 0.0003032 * t)) % 360.0
    mean_anom = 357.52911 + t * (35999.05029 - 0.0001537 * t)
    ecc = 0.016708634 - t * (0.000042037 + 0.0000001267 * t)

    m = math.radians(mean_anom)
    centre = ((1.914602 - t * (0.004817 + 0.000014 * t)) * math.sin(m)
              + (0.019993 - 0.000101 * t) * math.sin(2 * m)
              + 0.000289 * math.sin(3 * m))
    true_long = mean_long + centre

    omega = 125.04 - 1934.136 * t
    apparent_long = true_long - 0.00569 - 0.00478 * math.sin(math.radians(omega))

    mean_obliq = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0
    obliq = mean_obliq + 0.00256 * math.cos(math.radians(omega))

    decl = math.degrees(math.asin(
        math.sin(math.radians(obliq)) * math.sin(math.radians(apparent_long))))

    var_y = math.tan(math.radians(obliq) / 2.0) ** 2
    l0 = math.radians(mean_long)
    eot = 4.0 * math.degrees(
        var_y * math.sin(2 * l0)
        - 2.0 * ecc * math.sin(m)
        + 4.0 * ecc * var_y * math.sin(m) * math.cos(2 * l0)
        - 0.5 * var_y * var_y * math.sin(4 * l0)
        - 1.25 * ecc * ecc * math.sin(2 * m))
    return decl, eot


# --------------------------------------------------------------------------
# Prayer calculation (mirror of PrayerCalculator)
# --------------------------------------------------------------------------

# method -> (fajr_angle, isha_angle or None, isha_interval or None,
#            adjustments dict in minutes)
METHODS = {
    "Diyanet":            (18.0, 17.0, None, {"Sunrise": -7, "Dhuhr": 5, "Asr": 4, "Maghrib": 7}),
    "MuslimWorldLeague":  (18.0, 17.0, None, {}),
    "Isna":               (15.0, 15.0, None, {}),
    "UmmAlQura":          (18.5, None, 90,   {}),
    "UmmAlQuraRamadan":   (18.5, None, 120,  {}),
    "Egyptian":           (19.5, 17.5, None, {}),
    "Karachi":            (18.0, 18.0, None, {}),
    "Moonsighting":       (18.0, 18.0, None, {"Dhuhr": 5, "Maghrib": 3}),
    "Jakim":              (17.5, 18.0, None, {"Dhuhr": 3, "Asr": 2, "Maghrib": 2, "Isha": 2}),
    "Kemenag":            (20.0, 18.0, None, {"Fajr": 2, "Dhuhr": 3, "Asr": 2, "Maghrib": 3, "Isha": 2}),
}

PRAYERS = ["Fajr", "Sunrise", "Dhuhr", "Asr", "Maghrib", "Isha"]


def _seasonal_minutes(lat, d, fajr):
    """Moonsighting Committee seasonal twilight length in minutes."""
    a_lat = abs(lat)
    if fajr:
        a = 75 + 28.65 / 55.0 * a_lat
        b = 75 + 19.44 / 55.0 * a_lat
        c = 75 + 32.74 / 55.0 * a_lat
        dd = 75 + 48.10 / 55.0 * a_lat
    else:  # Isha, general shafaq
        a = 75 + 25.60 / 55.0 * a_lat
        b = 75 + 2.05 / 55.0 * a_lat
        c = 75 - 9.21 / 55.0 * a_lat
        dd = 75 + 6.14 / 55.0 * a_lat

    doy = d.timetuple().tm_yday
    if lat >= 0:
        dyy = doy + 10
        if dyy >= 365:
            dyy -= 365
    else:
        dyy = doy - 172
        if dyy < 0:
            dyy += 365

    if dyy < 91:
        return a + (b - a) / 91.0 * dyy
    if dyy < 137:
        return b + (c - b) / 46.0 * (dyy - 91)
    if dyy < 183:
        return c + (dd - c) / 46.0 * (dyy - 137)
    if dyy < 229:
        return dd + (c - dd) / 46.0 * (dyy - 183)
    if dyy < 275:
        return c + (b - c) / 46.0 * (dyy - 229)
    return b + (a - b) / 91.0 * (dyy - 275)


def calculate(lat, lon, d, utc_offset_hours, method, hanafi=False,
              high_lat_rule="AngleBased", manual=None, precaution=0):
    fajr_angle, isha_angle, isha_interval, method_adj = METHODS[method]
    manual = manual or {}

    def sun_at(local_minutes):
        utc_hours = local_minutes / 60.0 - utc_offset_hours
        return sun_position(julian_day(d.year, d.month, d.day, utc_hours))

    def transit(local_minutes):
        _, eot = sun_at(local_minutes)
        return 720.0 - eot - 4.0 * lon + 60.0 * utc_offset_hours

    def hour_angle_minutes(altitude_deg, local_minutes):
        decl, _ = sun_at(local_minutes)
        phi = math.radians(lat)
        delta = math.radians(decl)
        cos_h = ((math.sin(math.radians(altitude_deg)) - math.sin(phi) * math.sin(delta))
                 / (math.cos(phi) * math.cos(delta)))
        if cos_h < -1.0 or cos_h > 1.0:
            return None
        return 4.0 * math.degrees(math.acos(cos_h))

    def refine(guess, fn):
        value = guess
        for _ in range(3):
            nxt = fn(value)
            if nxt is None:
                return None
            value = nxt
        return value

    noon = refine(720.0, transit)

    def morning(altitude):
        def step(guess):
            ha = hour_angle_minutes(altitude, guess)
            return None if ha is None else transit(guess) - ha
        return refine(noon - 360.0, step)

    def evening(altitude):
        def step(guess):
            ha = hour_angle_minutes(altitude, guess)
            return None if ha is None else transit(guess) + ha
        return refine(noon + 360.0, step)

    sunrise = morning(-0.833)
    sunset = evening(-0.833)
    fajr = morning(-fajr_angle)
    isha = evening(-isha_angle) if isha_angle is not None else None

    factor = 2.0 if hanafi else 1.0

    def asr_step(guess):
        decl, _ = sun_at(guess)
        altitude = math.degrees(math.atan(
            1.0 / (factor + math.tan(math.radians(abs(lat - decl))))))
        ha = hour_angle_minutes(altitude, guess)
        return None if ha is None else transit(guess) + ha

    asr = refine(noon + 180.0, asr_step)

    night = 1440.0 - (sunset - sunrise)

    if method == "Moonsighting":
        if abs(lat) >= 55.0:
            fajr = sunrise - night / 7.0
            isha = sunset + night / 7.0
        else:
            seasonal_fajr = sunrise - _seasonal_minutes(lat, d, True)
            seasonal_isha = sunset + _seasonal_minutes(lat, d, False)
            fajr = seasonal_fajr if fajr is None else max(fajr, seasonal_fajr)
            isha = seasonal_isha if isha is None else min(isha, seasonal_isha)
    elif high_lat_rule != "None":
        def portion(angle):
            if high_lat_rule == "AngleBased":
                return angle / 60.0 * night
            if high_lat_rule == "MiddleOfNight":
                return night / 2.0
            if high_lat_rule == "OneSeventh":
                return night / 7.0
            raise ValueError(high_lat_rule)

        fajr_limit = sunrise - portion(fajr_angle)
        fajr = fajr_limit if fajr is None else max(fajr, fajr_limit)
        if isha_angle is not None:
            isha_limit = sunset + portion(isha_angle)
            isha = isha_limit if isha is None else min(isha, isha_limit)

    if isha_interval is not None:
        isha = sunset + isha_interval

    raw = {"Fajr": fajr, "Sunrise": sunrise, "Dhuhr": noon,
           "Asr": asr, "Maghrib": sunset, "Isha": isha}

    result = {}
    for name in PRAYERS:
        value = raw[name]
        value += method_adj.get(name, 0)
        value += -precaution if name == "Sunrise" else precaution
        value += manual.get(name, 0)
        result[name] = value
    return result


def fmt(minutes):
    total = int(math.floor(minutes + 0.5))  # round to nearest minute
    total %= 1440
    return f"{total // 60:02d}:{total % 60:02d}"


def to_minutes(hhmm):
    h, m = hhmm.split(":")
    return int(h) * 60 + int(m)


# --------------------------------------------------------------------------
# Reference cases: (label, lat, lon, date, utc offset, method, hanafi,
#                   high-lat rule, published times or None, source note)
# --------------------------------------------------------------------------

CASES = [
    ("Dhaka 2026-01-01 Karachi/Hanafi", 23.8103, 90.4125, date(2026, 1, 1), 6,
     "Karachi", True, "AngleBased",
     ["05:20", "06:41", "12:03", "15:47", "17:23", "18:44"],
     "prayertimetable.org Dhaka 2026 (Karachi, Hanafi)"),
    ("Dhaka 2026-06-21 Karachi/Hanafi", 23.8103, 90.4125, date(2026, 6, 21), 6,
     "Karachi", True, "AngleBased",
     ["03:44", "05:12", "12:00", "16:41", "18:49", "20:16"],
     "prayertimetoday.net Dhaka June 2026 (Karachi, Hanafi)"),
    ("Makkah 2026-01-01 UmmAlQura", 21.4225, 39.8262, date(2026, 1, 1), 3,
     "UmmAlQura", False, "AngleBased",
     ["05:37", "06:59", "12:24", "15:29", "17:50", "19:20"],
     "prayertimetable.org Makkah 2026 (Umm al-Qura, standard Asr)"),
    ("Istanbul 2026-01-01 Diyanet", 41.0082, 28.9784, date(2026, 1, 1), 3,
     "Diyanet", False, "AngleBased",
     ["06:50", "08:22", "13:13", "15:33", "17:53", "19:20"],
     "prayertimetable.org Istanbul 2026 (Diyanet, standard Asr)"),
    ("Kuala Lumpur 2026-01-01 Jakim", 3.1390, 101.6869, date(2026, 1, 1), 8,
     "Jakim", False, "AngleBased",
     ["06:05", "07:18", "13:20", "16:42", "19:16", "20:31"],
     "al-habib.info Taman Maluri KL Jan 2026 (JAKIM criterion)"),
    ("Jakarta 2026-01-01 Kemenag", -6.2088, 106.8456, date(2026, 1, 1), 7,
     "Kemenag", False, "AngleBased",
     ["04:19", "05:40", "11:58", "15:25", "18:12", "19:28"],
     "quranqu.id Jakarta 2026 (Kemenag RI, Shafi'i Asr)"),
    ("London 2026-06-21 MWL AngleBased", 51.5074, -0.1278, date(2026, 6, 21), 1,
     "MuslimWorldLeague", False, "AngleBased",
     ["02:31", "04:43", None, None, "21:22", "23:27"],
     "qiblafinderonline.org London MWL angle-based example (BST)"),
    ("London 2026-06-21 MWL MiddleOfNight", 51.5074, -0.1278, date(2026, 6, 21), 1,
     "MuslimWorldLeague", False, "MiddleOfNight",
     ["01:02", "04:43", "13:02", "17:25", "21:23", "01:02"],
     "prayertimetoday.net London June 2026 (middle-of-night style)"),
    ("London 2026-06-21 MWL OneSeventh", 51.5074, -0.1278, date(2026, 6, 21), 1,
     "MuslimWorldLeague", False, "OneSeventh",
     None, "no published reference collected; sanity print only"),
    ("Dhaka 2026-12-21 Karachi/Hanafi", 23.8103, 90.4125, date(2026, 12, 21), 6,
     "Karachi", True, "AngleBased",
     None, "no published reference collected; sanity print only"),
    # Worldwide spread (2026-12-29): DST, high latitude, southern
    # hemisphere, both sides of the date line.
    ("Rajapur 2026-12-29 Karachi/Hanafi", 22.32, 90.22, date(2026, 12, 29), 6,
     "Karachi", True, "AngleBased",
     ["05:18", "06:38", "12:01", "15:49", "17:25", "18:44"],
     "Karachi/Hanafi cross-check vs Dhaka tables same day"),
    ("Dhaka 2026-12-29 Karachi/Hanafi", 23.8103, 90.4125, date(2026, 12, 29), 6,
     "Karachi", True, "AngleBased",
     ["05:19", "06:40", "12:01", "15:45", "17:21", "18:42"],
     "muslimtimetable.com / salahtable.com Dhaka 29 Dec 2026"),
    ("New York 2026-07-01 ISNA DST", 40.7128, -74.0060, date(2026, 7, 1), -4,
     "Isna", False, "AngleBased",
     ["03:50", "05:29", "13:00", "17:00", "20:32", "22:10"],
     "prayertimetoday.net New York July 2026 (ISNA, EDT)"),
    ("Sydney 2026-01-01 MWL DST southern", -33.8688, 151.2093, date(2026, 1, 1), 11,
     "MuslimWorldLeague", False, "AngleBased",
     ["04:04", "05:48", "12:59", "16:43", "20:10", "21:46"],
     "prayertimetoday.net Sydney Jan 2026 (MWL, AEDT)"),
    ("Auckland 2026-01-01 MWL date-line east", -36.8485, 174.7633, date(2026, 1, 1), 13,
     "MuslimWorldLeague", False, "AngleBased",
     ["04:14", "06:05", "13:25", "17:16", "20:43", "22:27"],
     "prayertimetable.org Auckland 2026 (MWL, NZDT)"),
    ("Honolulu 2026-01-01 ISNA date-line west", 21.3069, -157.8583, date(2026, 1, 1), -10,
     "Isna", False, "AngleBased",
     ["06:04", "07:09", "12:35", "15:40", "18:01", "19:07"],
     "prayertimetoday.net Honolulu Jan 2026 (ISNA, HST)"),
    ("Reykjavik 2026-12-21 MWL high latitude", 64.1466, -21.9426, date(2026, 12, 21), 0,
     "MuslimWorldLeague", False, "AngleBased",
     ["07:54", "11:22", "13:26", "13:47", "15:30", "18:48"],
     "masjid4all.com Reykjavik Dec 2026 (MWL)"),
    ("Cape Town 2026-06-21 MWL southern winter", -33.9249, 18.4241, date(2026, 6, 21), 2,
     "MuslimWorldLeague", False, "AngleBased",
     ["06:22", "07:50", "12:50", "15:27", "17:45", "19:09"],
     "al-habib.info Cape Town June 2026 (MWL)"),
]


def main():
    for (label, lat, lon, d, offset, method, hanafi, rule,
         published, source) in CASES:
        times = calculate(lat, lon, d, offset, method, hanafi, rule)
        print(f"\n{label}")
        print(f"  source: {source}")
        for name in PRAYERS:
            computed = fmt(times[name])
            if published is None:
                print(f"  {name:8s} computed {computed}")
            else:
                ref = published[PRAYERS.index(name)]
                if ref is None:
                    print(f"  {name:8s} computed {computed}   published   --")
                else:
                    diff = to_minutes(computed) - to_minutes(ref)
                    # wrap around midnight for Isha past 00:00
                    if diff > 720:
                        diff -= 1440
                    elif diff < -720:
                        diff += 1440
                    print(f"  {name:8s} computed {computed}   published {ref}   diff {diff:+d} min")


if __name__ == "__main__":
    main()
