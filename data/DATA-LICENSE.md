# Data sources & licenses

| Data | Source | License |
|---|---|---|
| `countries.json` (দেশ, রাজধানী, ভাষা) | GeoNames `countryInfo.txt` — https://www.geonames.org/ | CC BY 4.0 |
| `cities.json` (শহর, coordinates, timezone) | GeoNames `cities15000.txt` — https://www.geonames.org/ | CC BY 4.0 |
| `flags/*.svg` (পতাকা) | lipis/flag-icons — https://github.com/lipis/flag-icons | MIT (see `flags/LICENSE-flag-icons.txt`) |
| বাংলাদেশের ৬৪ জেলার তালিকা ও আনুমানিক coordinates | নিজেদের সংকলন (`tools/build-data.py`) | — |
| দেশ অনুযায়ী calculation method / madhab mapping | নিজেদের সংকলন (`tools/build-data.py`) | — |

GeoNames data © GeoNames contributors, CC BY 4.0 অনুযায়ী কৃতিত্বসহ
ব্যবহৃত। Data আবার বানাতে: GeoNames থেকে `countryInfo.txt` ও
`cities15000.txt` এবং flag-icons tarball `/tmp`-তে রেখে
`python3 tools/build-data.py` চালাও।
