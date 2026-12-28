# Installer & packaging — Muslim Prayer Times

দুই স্তরের ব্যবস্থা (পরিকল্পনা অনুযায়ী, X-TREME PLAY'S-এর অভিজ্ঞতা থেকে):

1. **সামনে Inno Setup classic installer** (`PrayerTimes.iss`) — welcome,
   agreement, install-এর জায়গা, shortcut tick (desktop / Start Menu),
   auto-start tick, progress, finish (launch tickসহ)। Uninstaller-ও Inno-র:
   Settings/Control Panel থেকে চলে, settings মুছার tick optionসহ।
2. **ভেতরে Velopack** — Inno wizard পছন্দগুলো নিয়ে embedded Velopack
   `Setup.exe --silent --installto <dir>` চালায়। Installed layout
   (`<dir>\current\PrayerTimes.App.exe` + `Update.exe`) Velopack-এর, তাই
   অ্যাপের ভেতরের auto-update (GitHub Releases feed, delta download,
   tray থেকে restart/later) ঠিকমতো কাজ করে।

Per-user install (`%LocalAppData%`), admin/UAC লাগে না — update-ও নীরবে হয়।
Code-signing নেই (শূন্য খরচ), তাই প্রথম install-এ SmartScreen সতর্কতা
আসতে পারে; download page-এ সহজ বাংলায় বুঝিয়ে দিতে হবে।

## Build (Windows-এ)

```powershell
.\pack-velopack.ps1 -Version 1.0.0
```

এটি করে: `dotnet publish` (self-contained win-x64) → `vpk pack` →
payload কপি → Inno compile। দরকার: .NET 8 SDK, Inno Setup 6
(`vpk` tool script নিজে বসিয়ে নেয়)।

## Release-এ যা upload হবে

- `installer\output\MuslimPrayerTimes-<version>-Setup.exe` — ব্যবহারকারীর download
- `artifacts\Releases\releases.win.json` + `*.nupkg` (full + delta) —
  Velopack feed; অ্যাপ `releases/latest/download` থেকে সরাসরি পড়ে,
  GitHub API ব্যবহার করে না (rate limit নেই)।

Delta package পেতে আগের release-এর folder দেখিয়ে দিন:
`.\pack-velopack.ps1 -Version 1.0.1 -PreviousReleasesDir .\artifacts\Releases-previous`

## স্থির জিনিস (বদলানো যাবে না প্রথম release-এর পর)

- Inno `AppId` GUID, Velopack `PackId` = `PrayerTimes`,
  exe নাম `PrayerTimes.App.exe`, auto-start registry value `PrayerTimes`,
  user data folder `%LocalAppData%\PrayerTimes`।
- Display নাম "Muslim Prayer Times" শুধু `src/App/AppInfo.cs`-এ থাকে।
