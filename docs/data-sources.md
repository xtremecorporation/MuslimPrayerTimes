# Data Source গবেষণা — দেশ, শহর, জেলা, ভাষা, method mapping

তারিখ: ২০২৬-১২-২৯
এটি শুধু গবেষণা নথি — কোনো data download বা bundle করা হয়নি।
আকার যেখানে repo/API থেকে যাচাই করা, সেখানে সংখ্যা দেওয়া; বাকি জায়গায়
"আনুমানিক/অযাচাই" লেখা। Bundle করার আগে প্রতিটি উৎসের license আবার
মূল পৃষ্ঠা থেকে যাচাই করতে হবে।

## সুপারিশের সারাংশ

| প্রয়োজন | সুপারিশ করা উৎস | License | Offline bundle |
|---|---|---|---|
| দেশের তালিকা (নাম, ISO code, ভাষা, রাজধানী, lat/lng) | mledoze/countries `countries.json` থেকে ছাঁটা নিজস্ব তালিকা | ODbL-1.0 (share-alike, নিচে সতর্কতা) | হ্যাঁ, ছাঁটার পর ছোট |
| পতাকা | lipis/flag-icons 4:3 SVG (শুধু দরকারি দেশগুলো) | MIT | হ্যাঁ |
| বিশ্বের শহর (coordinates, timezone, জনসংখ্যা) | GeoNames `cities15000` থেকে ছাঁটা তালিকা | CC BY 4.0 (কৃতিত্ব বাধ্যতামূলক) | হ্যাঁ |
| বাংলাদেশের ৬৪ জেলা | bayeziddev/Bangladesh-geocode `districts.json` অথবা GeoNames admin2 | MIT (repo-র দাবি) / CC BY 4.0 | হ্যাঁ, ~১০ KB |
| দেশ→ভাষা | mledoze `languages` + Unicode CLDR supplemental | ODbL-1.0 / Unicode License v3 | হ্যাঁ |
| Timezone তালিকা ও নিয়ম | IANA tz database (Windows-এর নিজের timezone API-র পাশাপাশি IANA নামের mapping) | Public domain (data) | হ্যাঁ |
| দেশ→calculation method + madhab | নিজস্ব mapping table (কোনো তৈরি মুক্ত dataset নেই) — Mac-এর mapping ভিত্তি করে বাড়ানো | নিজস্ব | হ্যাঁ |

## ১. দেশের তালিকা

### mledoze/countries — সুপারিশ (সতর্কতাসহ)
- URL: https://github.com/mledoze/countries
- License: **ODbL-1.0** (Open Database License) — repo-তে যাচাই করা
- আকার: `countries.json` ১,৩৯৯,৭৫১ byte (~১.৪ MB, যাচাই করা); আমাদের
  দরকারি field (name common/official/native, cca2/cca3/ccn3, capital,
  languages, latlng, region, independent) ছাঁটলে আনুমানিক ১৫০–৩০০ KB
  (অযাচাই, ছাঁটার পর মাপতে হবে)
- Offline bundle: হ্যাঁ
- **সতর্কতা:** ODbL share-alike — derivative database প্রকাশ্যে বিতরণ
  করলে সেই database-টুকু ODbL-এ দিতে ও কৃতিত্ব রাখতে হয়। App-এর কোডে
  এর প্রভাব পড়ে না, কিন্তু data file আলাদা করে ODbL নোটিশসহ রাখতে হবে
  এবং About-এ কৃতিত্ব দিতে হবে। Rayhan-এর "নিজের প্রোডাক্ট নিজের license"
  নীতির সঙ্গে মেলাতে চাইলে বিকল্প: শুধু তথ্যের ধারণা নিয়ে নিজস্ব তালিকা
  হাতে যাচাই করে বানানো (দেশের নাম/code তথ্য হিসেবে copyright-এর বাইরে,
  কিন্তু সংকলনের অধিকার ODbL-এর আওতায়) — সিদ্ধান্ত দরকার।
- সব entity স্বাধীন দেশ নয়; `independent` field দিয়ে ছাঁটতে হবে।
  Setup-এ কোনগুলো দেখানো হবে (শুধু স্বাধীন দেশ, নাকি territory-সহ)
  সিদ্ধান্ত দরকার — prayer app-এর জন্য territory-সহ রাখাই ভালো, কারণ
  সেখানেও মানুষ নামাজ পড়ে।

### REST Countries — বিকল্প, bundle-এর জন্য নয়
- URL: https://restcountries.com (API v3.1); source repo MPL-2.0
- Field: name, cca2/cca3/ccn3, capital, languages, latlng, timezones
  (UTC offset আকারে, IANA নাম নয়), flags URL
- Offline bundle: API থেকে একবার নিয়ে bundle করা কারিগরিভাবে সম্ভব,
  কিন্তু data-র মূল উৎস mledoze-ঘরানারই; license শৃঙ্খল অস্পষ্ট।
  Runtime-এ API ডাকা যাবে না (offline প্রতিশ্রুতি ভাঙবে)।
- সুপারিশ: ব্যবহার না করা; mledoze সরাসরি নেওয়াই পরিষ্কার।

### GeoNames countryInfo — হালকা বিকল্প
- URL: https://download.geonames.org/export/dump/ (`countryInfo.txt`)
- License: CC BY 4.0
- Field: ISO code, দেশের নাম, রাজধানী, মহাদেশ, ভাষা code, প্রতিবেশী
- আকার: ছোট (আনুমানিক কয়েক দশ KB, অযাচাই)
- Offline bundle: হ্যাঁ। শহরের data-র সঙ্গে একই উৎস হলে কৃতিত্ব এক জায়গায়
  থাকে। Native নাম/অনুবাদ এতে নেই — সেটা CLDR থেকে আসতে পারে।

## ২. পতাকা

### lipis/flag-icons — সুপারিশ
- URL: https://github.com/lipis/flag-icons
- License: **MIT** (যাচাই করা) — bundle ও বাণিজ্যিক ব্যবহারে বাধা নেই,
  license notice রাখতে হবে
- আকার: `flags/4x3`-এ ২৭৮টি SVG, মোট ২,১৩৩,৯০৫ byte (~২.১ MB, যাচাই
  করা)। কয়েকটি জটিল পতাকা বড় (যেমন rs.svg ~১৮২ KB, sh-ta.svg ~১৯৩ KB)।
  শুধু setup-এ দেখানো দেশগুলোর 4:3 সংস্করণ নিলে ও বড়গুলো সরলীকরণ/
  rasterize করলে আনুমানিক ০.৫–১ MB (অযাচাই)
- `country.json` (৫৪,৩৩৯ byte) — পতাকার তালিকা ও নামের mapping
- Offline bundle: হ্যাঁ। WinUI-তে SVG সরাসরি বা build-এর সময় PNG-তে
  রূপান্তর করে বসানো যাবে; emoji পতাকা ব্যবহার নয় (পরিকল্পনা)
- সতর্কতা: কিছু পতাকার নকশা বিতর্কিত/পুরোনো হতে পারে; Afghanistan-এর
  মতো বদলে যাওয়া পতাকা release-এর আগে চোখে যাচাই করতে হবে।

## ৩. বিশ্বের শহর

### GeoNames cities15000 — সুপারিশ
- URL: https://download.geonames.org/export/dump/cities15000.zip
- License: **CC BY 4.0** — বাণিজ্যিক ব্যবহার ও পুনর্বিতরণ চলবে, কৃতিত্ব
  বাধ্যতামূলক (About-এ GeoNames-এর নাম ও license-এর link, পরিবর্তনের
  উল্লেখ)
- বিষয়: জনসংখ্যা ১৫,০০০+ শহর ও রাজধানী, আনুমানিক ৩৪,০০০ জায়গা;
  field-এ নাম, ASCII নাম, বিকল্প নাম, lat/lng, দেশ code, admin1 code,
  জনসংখ্যা, elevation, **IANA timezone** আছে
- আকার: zip আনুমানিক ~৩ MB (একাধিক সূত্রে উল্লেখ, হুবহু অযাচাই);
  দরকারি field ছেঁটে compact আকারে রাখলে আনুমানিক ১–২ MB (অযাচাই)
- Offline bundle: হ্যাঁ — এটাই মূল শহর-database হবে
- সীমা: ছোট শহর/গ্রাম নেই; সেজন্য coordinates হাতে বসানো ও auto-detect
  থাকছেই। বিকল্প নামের পুরো তালিকা নিলে আকার অনেক বাড়ে — শুধু মূল নাম
  + ASCII নাম রাখার সুপারিশ।
- বড় সংস্করণ `cities5000`/`cities1000`/`cities500` আরও বেশি জায়গা দেয়,
  আকারও বড়; v1-এ cities15000 যথেষ্ট কিনা সিদ্ধান্ত দরকার। বাংলাদেশের
  জন্য ৬৪ জেলা আলাদা তালিকা থাকায় ছোট জায়গার ঘাটতি সেখানে মিটবে।

### সহায়ক GeoNames file
- `admin1CodesASCII.txt` — রাজ্য/প্রদেশের নাম (একই নামের শহর আলাদা করতে)
- `countryInfo.txt` — উপরে দেখুন
- দুটোই CC BY 4.0, ছোট আকার (অযাচাই)

## ৪. বাংলাদেশের ৬৪ জেলা

### bayeziddev/Bangladesh-geocode — সুপারিশ (যাচাই সাপেক্ষে)
- URL: https://github.com/bayeziddev/bangladesh-geocode
- License: repo-র দাবি **MIT**; data-র মূল উৎস repo-তে স্পষ্ট কিনা
  bundle-এর আগে যাচাই করতে হবে (অযাচাই)
- `districts/districts.json` ৯,৮৮৬ byte (যাচাই করা): ৬৪ জেলা, বিভাগের
  সঙ্গে সম্পর্ক, English ও বাংলা নাম, lat/lon
- Offline bundle: হ্যাঁ, নগণ্য আকার

### বিকল্প
- open-admin-data/bangladesh-administrative-divisions — CC-BY-4.0 দাবি,
  ৮ বিভাগ/৬৪ জেলা/৪৯৫ উপজেলা, বাংলা+English, coordinatesসহ
  (https://github.com/open-admin-data/bangladesh-administrative-divisions —
  URL-এর হুবহু রূপ অযাচাই, search ফলাফলে `@`সহ এসেছে)
- GeoNames admin2 (BD) — CC BY 4.0, কিন্তু বাংলা নাম নেই
- নিজস্ব যাচাই: জেলার coordinates কোন বিন্দু (জেলা শহর/সদর) তা নথিভুক্ত
  করতে হবে; ইসলামিক ফাউন্ডেশনের timetable-এর সঙ্গে মিলিয়ে দেখার সময়
  এই বিন্দুই ভিত্তি হবে (পরিকল্পনা §৪)।

## ৫. দেশ → ভাষা

### mledoze `languages` + Unicode CLDR — সুপারিশ
- mledoze: প্রতি দেশে সরকারি ভাষা (ISO 639-3 code → English নাম), ODbL-1.0
- Unicode CLDR supplemental data (`territoryInfo`/`languageData`):
  দেশে কোন ভাষা কতটা ব্যবহৃত, সরকারি মর্যাদা, likely subtags;
  License: **Unicode License v3** (মুক্ত, notice রাখতে হয়);
  URL: https://cldr.unicode.org
- ব্যবহার: setup-এ দেশ বাছলে English + ওই দেশের ভাষা(গুলো) সামনে;
  কোন ভাষার অনুবাদ তৈরি আছে তা আমাদের language pack তালিকা ঠিক করবে,
  CLDR শুধু কোন ভাষা প্রাসঙ্গিক তা বলবে
- আকার: ছাঁটা mapping আনুমানিক কয়েক দশ KB (অযাচাই); পুরো CLDR bundle
  করা যাবে না/দরকার নেই
- সতর্কতা: ISO 639-3 (ben) থেকে BCP-47 (bn) রূপান্তরের mapping নিজেদের
  রাখতে হবে; ভাষার নিজের নাম (বাংলা, العربية) CLDR locale data থেকে
  নেওয়া যায়।

## ৬. Timezone

### IANA Time Zone Database — সুপারিশ
- URL: https://www.iana.org/time-zones
- License: data **public domain** (tzcode-এর কিছু C file BSD — সেগুলো
  নেওয়া হবে না)
- `zone1970.tab`/`zone.tab`: zone-এর নাম, দেশ code, প্রতিনিধি coordinates
- Windows-এ হিসাবের জন্য Windows-এর নিজের timezone API ব্যবহার হবে;
  IANA নাম ↔ Windows zone mapping-এর জন্য CLDR-এর `windowsZones` data
  (Unicode License v3) অথবা .NET-এর অন্তর্নির্মিত রূপান্তর ব্যবহার করা যায়
  (কারিগরি সিদ্ধান্ত implementation-এর সময়)
- শহরের timezone GeoNames থেকেই আসে, তাই আলাদা বড় bundle লাগে না

## ৭. দেশ → calculation method ও madhab mapping

তৈরি মুক্ত dataset পাওয়া যায়নি — **নিজস্ব mapping table বানাতে হবে**।
ভিত্তি:
- Mac version-এর যাচাই করা mapping: TR→Diyanet, US/CA→ISNA,
  SA→Umm al-Qura, EG→Egyptian, PK/IN/BD/AF→Karachi, MY→JAKIM,
  ID→Kemenag, GB/IE/NO/SE/FI/DK/IS→MWL, বাকি→MWL
- প্রচলিত প্রথা (একাধিক স্বতন্ত্র সূত্রে মিলেছে): Egyptian — Egypt, Sudan,
  Libya প্রভৃতি; Umm al-Qura — Saudi Arabia, Yemen; Karachi — Pakistan,
  India, Bangladesh, Afghanistan, Nepal, Sri Lanka; ISNA — USA, Canada
  (কখনো Mexico); Moonsighting — UK/Ireland (Mac-এ MWL দেওয়া, পার্থক্য
  নথিভুক্ত করে সিদ্ধান্ত দরকার); Diyanet — Turkey (কখনো Albania, Kosovo,
  North Macedonia); JAKIM — Malaysia (Brunei-তে কাছাকাছি প্রথা);
  Kemenag — Indonesia; বাকি সব — MWL
- Madhab default: Hanafi — Bangladesh, Pakistan, India (Kerala বাদে),
  Afghanistan, Central Asia, Turkey (Diyanet প্রথা) প্রভৃতি; Standard —
  Malaysia, Indonesia, Saudi Arabia, Egypt প্রভৃতি। দেশভিত্তিক পূর্ণ
  তালিকা নিজেদের যাচাই করে বানাতে হবে (অযাচাই — v1-এর আগে প্রতিটি
  বড় মুসলিম দেশের জন্য সূত্রসহ যাচাই দরকার)
- বাংলাদেশ: Karachi, ফজর/এশা ১৮°, Hanafi আসর (পরিকল্পনার সিদ্ধান্ত);
  ইসলামিক ফাউন্ডেশনের timetable-এ precaution মিনিট থাকতে পারে — যাচাই
  করে manual offset হিসেবে নথিভুক্ত করতে হবে, method-এ লুকানো যাবে না
- JAKIM-এর হুবহু parameter নিয়ে সূত্রে মতভেদ আছে (Fajr ২০° প্রচলিত
  দাবি, কিন্তু Mac version সরকারি e-Solat মিলিয়ে ১৭.৫° + ihtiyat মিনিট
  ব্যবহার করে) — Windows-এ সরকারি timetable মিলিয়ে যাচাই করাই নিয়ম

## License-এর সারসংক্ষেপ ও বাধ্যবাধকতা

| উৎস | License | About-এ যা লাগবে |
|---|---|---|
| GeoNames | CC BY 4.0 | "GeoNames" কৃতিত্ব, license link, পরিবর্তনের উল্লেখ |
| flag-icons | MIT | Copyright ও license notice |
| mledoze/countries | ODbL-1.0 | কৃতিত্ব + derivative data ODbL-এর অধীনে পাওয়া যায় এমনভাবে রাখা |
| Unicode CLDR | Unicode License v3 | Copyright/license notice |
| IANA tzdb | Public domain | বাধ্যতামূলক নয়, কৃতিত্ব দেওয়া ভালো |
| Bangladesh-geocode | MIT (দাবি, যাচাই বাকি) | Copyright ও license notice |

সব কৃতিত্ব About panel ও repo-র NOTICE file-এ একসঙ্গে থাকবে।
Sound catalog দিয়ে পরে শহরের তালিকা update পাঠানো গেলে (পরিকল্পনা)
প্রতিটি update-এ একই license নোটিশ বহাল রাখতে হবে।
