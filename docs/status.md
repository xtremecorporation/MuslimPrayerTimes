# Muslim Prayer Times — অবস্থা (২০২৬-১২-২৯)

নাম: **Muslim Prayer Times** (Rayhan দিয়েছেন)। Logo: Rayhan-এর দেওয়া
সবুজ glossy গম্বুজ+চাঁদ icon, হুবহু — `src/App/Assets/logo-source.png`
মূল file, সেখান থেকে সব size-এর `AppIcon.ico/.png` তৈরি।
Repo: github.com/xtremecorporation/MuslimPrayerTimes — public, push হয়েছে;
CI Windows runner-এ test + build + installer + installed-app smoke test চালায়।

## তৈরি

- `docs/parity.md` — Mac version-এর পূর্ণ parity তালিকা (panel, Hijri,
  Ishraq, Focus Mode, ৫ settings tab, ৭ label style, notification matrix)
- `src/PrayerCore/` — clean-room হিসাব: ১০ method + বাংলাদেশ default,
  Hanafi/Standard, high-latitude, manual adjustment, precaution, Ishraq,
  Hijri রূপান্তর, countdown দুই mode
- `tests/PrayerCore.Tests/` — ৪১টি xUnit test method + Python mirror
  (`verify.py`)
- `src/App/` — WinUI 3 native tray অ্যাপ: tray icon + ৭ label style,
  panel, settings-এর সব পর্দা, Focus Mode overlay, প্রথমবারের setup
  (দেশ পতাকাসহ → ভাষা → শহর), About panel, toast, আজান playback,
  scheduler, Velopack update, sound catalog service
- ভাষা: বাংলা, English, Arabic (RTL), Turkish — প্রতিটি ২৮৮ key,
  যাচাই করা; বাকি ভাষা language pack হিসেবে যোগ হবে
- `data/` — ২৫০ দেশ, ৩৪,৩৪০ শহর, বাংলাদেশের ৬৪ জেলা, সব পতাকা
  (GeoNames CC BY 4.0, flag-icons MIT)
- `catalog/` — sound catalog ব্যবস্থা; Makkah/Madinah আজান CC BY 3.0
  recording (Wikimedia Commons, কৃতিত্বসহ) bundle; placeholder tone-ও আছে
- `installer/` — Inno Setup classic installer/uninstaller + Velopack
  packaging script; `.github/workflows/build.yml` — Windows runner-এ
  test + build + package
- README, LICENSE (PolyForm Noncommercial 1.0.0), NOTICE/কৃতিত্ব

## যাচাই হয়েছে

- PrayerCore build হয়েছে; সরাসরি harness চালিয়ে ঢাকার সময়
  (২১ ডিসেম্বর: ফজর ৫:১৫, মাগরিব ৫:১৬), ১০ method, London
  high-latitude ও Hijri (১৮ ফেব্রুয়ারি ২০২৬ = ১ রমজান ১৪৪৭) মিলেছে;
  Python mirror-এর সঙ্গেও হুবহু মিল
- Data/catalog: দেশ-শহর-পতাকা গণনা, ৬৪ জেলা, catalog hash যাচাই
- ভাষার ফাইল: key ও placeholder চার ভাষাতেই মিলেছে

## যাচাই হয়নি / বাকি

- **WinUI অ্যাপের build এই Linux মেশিনে যাচাই হয়নি** — Windows
  runner-এ CI (`.github/workflows/build.yml`) প্রথম push-এই যাচাই করবে;
  ভুল বের হলে ঠিক করতে হবে। Rayhan-এর PC-তে আসল install পরীক্ষাই
  শেষ প্রমাণ।
- xUnit-এর ৪১টি test in-process harness-এ আসল assertionসহ চালিয়ে
  ৪১ passed, ০ failed; এই মেশিনে `dotnet test`-এর testhost proxy-র
  কারণে আটকায়, CI/Rayhan-এর PC-তে স্বাভাবিক run বাকি।
- App-এর logic অংশ (models, adapter, schedule, data loader, catalog)
  Linux-এ compile+run যাচাই হয়েছে; ঢাকা ২৯ ডিসেম্বর ফজর ৫:১৯,
  মাগরিব ৫:২১ মিলেছে।
- Hijri এখন Umm al-Qura table (1356–1500 AH, UmAlQuraCalendar-এর সঙ্গে
  ৫১,৩৮৪ দিন মিলিয়ে ০ mismatch); table-এর বাইরে tabular fallback।
- Manual horizon angle/Asr shadow factor + elevation (horizon dip)
  এখন হিসাবে প্রয়োগ হয়; ৫২টি test passed।
- Makkah/Madinah recording শুনে মান যাচাই হয়নি (license যাচাই হয়েছে)।
- ফজরের আজান: Malmö Mosque-এর CC BY 3.0 recording bundle হয়েছে
  (adhan-fajr-malmo); Rayhan-এর শুনে অনুমোদন বাকি।
- Panel/settings-এর হুবহু মাপ-রং Mac-এর সঙ্গে চোখে মেলানো বাকি
  (parity নথিতে অযাচাই বলে চিহ্নিত)।
- Startup crash fix: সব ধাপ guarded, crash.log/startup.log
  (%LocalAppData%\MuslimPrayerTimes\), error dialog, CI smoke test।
- Focus Mode-এ আসল DesktopAcrylic backdrop blur (৪ ধাপ)।
