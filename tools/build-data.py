#!/usr/bin/env python3
"""Build offline country/city/flag data for the Windows Prayer Times app.

Sources (rights-clear, attribution in data/DATA-LICENSE.md):
  - GeoNames countryInfo.txt + cities15000.txt  (CC BY 4.0)
  - lipis/flag-icons SVG flags                  (MIT)
Inputs are read from /tmp (downloaded separately); outputs go to ../data/.
"""
import json, os, tarfile, collections, unicodedata

ROOT = os.path.join(os.path.dirname(__file__), "..")
DATA = os.path.join(ROOT, "data")
os.makedirs(os.path.join(DATA, "flags"), exist_ok=True)

LANG_NAMES = {
    "en": "English", "bn": "বাংলা", "ar": "العربية", "tr": "Türkçe",
    "ur": "اردو", "hi": "हिन्दी", "id": "Bahasa Indonesia", "ms": "Bahasa Melayu",
    "fa": "فارسی", "fr": "Français", "es": "Español", "pt": "Português",
    "de": "Deutsch", "ru": "Русский", "zh": "中文", "ja": "日本語", "ko": "한국어",
    "it": "Italiano", "nl": "Nederlands", "pl": "Polski", "uk": "Українська",
    "ps": "پښتو", "ku": "Kurdî", "az": "Azərbaycan", "kk": "Қазақша",
    "uz": "O'zbek", "tg": "Тоҷикӣ", "ky": "Кыргызча", "tk": "Türkmen",
    "ha": "Hausa", "yo": "Yorùbá", "ig": "Igbo", "sw": "Kiswahili",
    "am": "አማርኛ", "so": "Soomaali", "ta": "தமிழ்", "te": "తెలుగు",
    "ml": "മലയാളം", "kn": "ಕನ್ನಡ", "mr": "मराठी", "gu": "ગુજરાતી",
    "pa": "ਪੰਜਾਬੀ", "ne": "नेपाली", "si": "සිංහල", "my": "မြန်မာ",
    "th": "ไทย", "vi": "Tiếng Việt", "tl": "Tagalog", "sq": "Shqip",
    "bs": "Bosanski", "hr": "Hrvatski", "sr": "Српски", "mk": "Македонски",
    "bg": "Български", "el": "Ελληνικά", "he": "עברית", "ka": "ქართული",
    "hy": "Հայերեն", "mn": "Монгол", "sv": "Svenska", "no": "Norsk",
    "da": "Dansk", "fi": "Suomi", "cs": "Čeština", "sk": "Slovenčina",
    "hu": "Magyar", "ro": "Română", "lt": "Lietuvių", "lv": "Latviešu",
    "et": "Eesti", "ga": "Gaeilge", "cy": "Cymraeg", "ca": "Català",
    "eu": "Euskara", "gl": "Galego", "is": "Íslenska", "mt": "Malti",
    "lb": "Lëtzebuergesch", "sl": "Slovenščina", "dv": "ދިވެހި",
    "ckb": "کوردیی ناوەندی", "sd": "سنڌي", "bal": "بلوچی", "prs": "دری",
}

# Calculation method by country (ISO 3166-1 alpha-2). Default: MuslimWorldLeague.
METHOD_BY_COUNTRY = {
    "TR": "Diyanet", "MY": "JAKIM", "ID": "Kemenag", "SG": "JAKIM",
    "BN": "JAKIM", "SA": "UmmAlQura", "EG": "Egyptian", "SD": "Egyptian",
    "LY": "Egyptian", "PK": "Karachi", "IN": "Karachi", "BD": "Karachi",
    "AF": "Karachi", "US": "ISNA", "CA": "ISNA", "GB": "Moonsighting",
    "IE": "Moonsighting",
}
# Countries where Hanafi Asr is the majority practice.
HANAFI = set("BD PK IN AF TR IQ SY JO LB PS KZ UZ TJ KG TM AZ AL XK BA MK ME BG RS GE AM RU CN NP LK MV MM TH KH VN PH".split())

# Bangladesh 64 district headquarters (name, lat, lon) — coordinates are
# approximate district-town locations, sufficient for prayer calculation.
BD_DISTRICTS = [
    ("Bagerhat",22.6516,89.7859),("Bandarban",22.1953,92.2184),("Barguna",22.0953,90.1121),
    ("Barishal",22.7010,90.3535),("Bhola",22.6859,90.6482),("Bogura",24.8510,89.3711),
    ("Brahmanbaria",23.9571,91.1115),("Chandpur",23.2333,90.6667),("Chapai Nawabganj",24.5965,88.2775),
    ("Chattogram",22.3569,91.7832),("Chuadanga",23.6401,88.8418),("Cox's Bazar",21.4272,92.0058),
    ("Cumilla",23.4607,91.1809),("Dhaka",23.8103,90.4125),("Dinajpur",25.6279,88.6332),
    ("Faridpur",23.6070,89.8429),("Feni",23.0159,91.3976),("Gaibandha",25.3288,89.5287),
    ("Gazipur",23.9999,90.4203),("Gopalganj",23.0050,89.8266),("Habiganj",24.3745,91.4155),
    ("Jamalpur",24.9375,89.9378),("Jashore",23.1697,89.2137),("Jhalokathi",22.6406,90.1987),
    ("Jhenaidah",23.5450,89.1726),("Joypurhat",25.0968,89.0227),("Khagrachhari",23.1193,91.9847),
    ("Khulna",22.8456,89.5403),("Kishoreganj",24.4449,90.7766),("Kurigram",25.8054,89.6362),
    ("Kushtia",23.9013,89.1205),("Lakshmipur",22.9447,90.8282),("Lalmonirhat",25.9923,89.2847),
    ("Madaripur",23.1641,90.1897),("Magura",23.4873,89.4198),("Manikganj",23.8644,90.0047),
    ("Meherpur",23.7623,88.6318),("Moulvibazar",24.4829,91.7774),("Munshiganj",23.5422,90.5305),
    ("Mymensingh",24.7471,90.4203),("Naogaon",24.7936,88.9318),("Narail",23.1725,89.5126),
    ("Narayanganj",23.6238,90.5000),("Narsingdi",23.9223,90.7151),("Natore",24.4206,89.0000),
    ("Netrokona",24.8700,90.7279),("Nilphamari",25.9318,88.8560),("Noakhali",22.8696,91.0995),
    ("Pabna",24.0064,89.2372),("Panchagarh",26.3411,88.5542),("Patuakhali",22.3596,90.3299),
    ("Pirojpur",22.5791,89.9759),("Rajbari",23.7574,89.6445),("Rajshahi",24.3745,88.6042),
    ("Rangamati",22.7324,92.2985),("Rangpur",25.7439,89.2752),("Satkhira",22.7185,89.0705),
    ("Shariatpur",23.2423,90.4348),("Sherpur",25.0205,90.0153),("Sirajganj",24.4533,89.7007),
    ("Sunamganj",25.0658,91.3950),("Sylhet",24.9045,91.8611),("Tangail",24.2513,89.9167),
    ("Thakurgaon",26.0337,88.4617),
]
assert len(BD_DISTRICTS) == 64, len(BD_DISTRICTS)

def ascii_name(s):
    return unicodedata.normalize("NFKD", s).encode("ascii", "ignore").decode()

# --- cities ---
cities = []
tz_by_country = collections.defaultdict(collections.Counter)
with open("/tmp/cities15000.txt", encoding="utf-8") as f:
    for line in f:
        p = line.rstrip("\n").split("\t")
        if len(p) < 18:
            continue
        name, lat, lon, cc, tz = p[1], float(p[4]), float(p[5]), p[8], p[17]
        pop = int(p[14] or 0)
        cities.append({"name": ascii_name(name), "country": cc,
                       "lat": round(lat, 4), "lon": round(lon, 4),
                       "timezone": tz, "population": pop})
        tz_by_country[cc][tz] += max(pop, 1)

# Ensure all 64 BD districts exist (replace near-duplicates by name).
bd_names = {c["name"].lower() for c in cities if c["country"] == "BD"}
for name, lat, lon in BD_DISTRICTS:
    if name.lower() not in bd_names:
        cities.append({"name": name, "country": "BD", "lat": lat, "lon": lon,
                       "timezone": "Asia/Dhaka", "population": 0, "district": True})
    else:
        for c in cities:
            if c["country"] == "BD" and c["name"].lower() == name.lower():
                c["district"] = True
                break

cities.sort(key=lambda c: (c["country"], -c["population"], c["name"]))

# --- countries ---
countries = []
with open("/tmp/countryInfo.txt", encoding="utf-8") as f:
    for line in f:
        if line.startswith("#") or not line.strip():
            continue
        p = line.rstrip("\n").split("\t")
        if len(p) < 16:
            continue
        code, name, capital, langs = p[0], p[4], p[5], p[15]
        if code in ("AN", "CS"):  # obsolete ISO codes, no flag / dissolved
            continue
        lang_codes = []
        for tok in langs.split(","):
            code2 = tok.strip().split("-")[0]
            if code2 and code2 not in lang_codes:
                lang_codes.append(code2)
        tz = tz_by_country[code].most_common(1)[0][0] if tz_by_country[code] else "UTC"
        countries.append({
            "code": code, "name": name, "capital": capital,
            "flag": f"flags/{code.lower()}.svg",
            "languages": [{"code": c, "name": LANG_NAMES.get(c, c)} for c in lang_codes],
            "method": METHOD_BY_COUNTRY.get(code, "MuslimWorldLeague"),
            "madhab": "Hanafi" if code in HANAFI else "Standard",
            "timezone": tz,
        })
countries.sort(key=lambda c: c["name"])

# --- flags (lipis/flag-icons, MIT) ---
flag_count = 0
with tarfile.open("/tmp/flag-icons.tar.gz") as tar:
    for m in tar.getmembers():
        if "/flags/4x3/" in m.name and m.name.endswith(".svg"):
            out = os.path.join(DATA, "flags", os.path.basename(m.name))
            with tar.extractfile(m) as src, open(out, "wb") as dst:
                dst.write(src.read())
            flag_count += 1
        if m.name.endswith("/LICENSE"):
            with tar.extractfile(m) as src:
                open(os.path.join(DATA, "flags", "LICENSE-flag-icons.txt"), "wb").write(src.read())

missing_flags = [c["code"] for c in countries
                 if not os.path.exists(os.path.join(DATA, c["flag"]))]

with open(os.path.join(DATA, "countries.json"), "w", encoding="utf-8") as f:
    json.dump(countries, f, ensure_ascii=False, separators=(",", ":"))
with open(os.path.join(DATA, "cities.json"), "w", encoding="utf-8") as f:
    json.dump(cities, f, ensure_ascii=False, separators=(",", ":"))

print(f"countries={len(countries)} cities={len(cities)} flags={flag_count}")
print(f"bd_districts_marked={sum(1 for c in cities if c.get('district'))}")
print(f"missing_flags={missing_flags}")
for fn in ("countries.json", "cities.json"):
    print(fn, os.path.getsize(os.path.join(DATA, fn)), "bytes")
