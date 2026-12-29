# Muslim Prayer Times

<p align="center">
  <img src="src/App/Assets/AppIcon-128.png" alt="Muslim Prayer Times" width="112" />
</p>

<p align="center">
  <strong>Prayer times, Adhan and Quran — native on Windows.</strong>
</p>

<p align="center">
  <a href="https://github.com/xtremecorporation/MuslimPrayerTimes/releases/latest"><img alt="Download for Windows" src="https://img.shields.io/badge/Download-Windows-1a7f4b?style=for-the-badge" /></a>
  <a href="https://xtcorp.pro.bd"><img alt="X-TREME CORPORATION" src="https://img.shields.io/badge/X--TREME-CORPORATION-111827?style=for-the-badge" /></a>
</p>

A free, native Windows app for Islamic prayer times — a live countdown to
the next Salah in your tray, full Adhan playback, a complete main window,
and calculation methods for every country in the world.

Made with ❤️ in Bangladesh by **X-TREME CORPORATION**.

## Download

Get the latest installer from
[**GitHub Releases**](https://github.com/xtremecorporation/MuslimPrayerTimes/releases/latest)
— `MuslimPrayerTimes-<version>-Setup.exe`. Windows 10/11 (64-bit).
The app then keeps itself up to date automatically.

> The installer is not code-signed yet, so Windows SmartScreen may ask
> once: **More info → Run anyway**.

## Highlights

- **Tray at a glance** — next prayer and live countdown in the system
  tray, 7 label styles; click for today's six times, next highlighted.
- **Full main window** — Home with prayer tracker and streak, Qibla
  compass, monthly and Ramadan calendar, Duas & the 99 Names, Tools
  (IP Info, Hijri converter, zakat, tasbih) and a desktop widget.
- **Muslim Player** — listen to the Quran by reciter and surah, stream
  or download for offline; new categories arrive automatically.
- **Adhan & notifications** — per prayer: prayer-time alert, early
  reminder and iqamah alert, each with its own sound. Full Adhan
  (Makkah / Madinah), a separate Fajr adhan, preview, volume, fade-in,
  and silent mode while a game or presentation is fullscreen.
- **Worldwide** — 249 countries and 34,000+ cities offline, flags,
  manual coordinates, Windows location auto-detect, high-latitude
  rules. First-run setup asks country → language → city and sets the
  method, madhab and timezone for you.
- **10 calculation methods** — Diyanet, Muslim World League, ISNA,
  Umm al-Qura, Egyptian, Karachi, Moonsighting, JAKIM, Kemenag and
  Manual; Standard/Hanafi Asr, per-prayer adjustments and precaution
  minutes. Bangladesh defaults to Karachi (Fajr/Isha 18°), Hanafi Asr,
  with a +3 minute Dhuhr precaution.
- **Sound catalog** — new adhan voices and notification sounds arrive
  through a GitHub catalog, no app update needed. See `docs/catalog.md`.
- **Languages** — Bangla, English, Arabic (RTL) and Turkish built in;
  more languages arrive as packs.
- **Native & light** — WinUI 3, no Electron/WebView. Classic Inno Setup
  installer with Velopack auto-updates from GitHub Releases.
- **Private** — times are calculated on your PC. Only anonymous usage
  counts are shared, and they can be turned off in Settings.

## Build

Requirements: Windows 10/11, .NET 8 SDK, Windows App SDK.

```powershell
dotnet test tests/PrayerCore.Tests   # calculation core tests
dotnet build src/App -c Release      # the app (Windows only)
```

Packaging (Velopack + Inno Setup) is scripted in `installer/` and runs in
GitHub Actions (`.github/workflows/build.yml`) on a Windows runner.
Pushing a `v*` tag publishes a GitHub Release with the installer and the
auto-update feed.

## Project layout

```
src/PrayerCore/    Pure calculation core (no UI/IO), unit-tested
src/App/           WinUI 3 app (main window, tray, settings, setup, About)
tests/             PrayerCore tests
data/              Offline countries, cities, flags (see data/DATA-LICENSE.md)
catalog/           Sound & language catalog (see docs/catalog.md)
installer/         Inno Setup script + Velopack packaging
panel/             Control panel (Cloudflare Worker + D1)
docs/              Parity list, catalog and data-source notes
```

## Credits

Inspired by [Prayer Times for macOS](https://github.com/tareq1988/prayer-times-macos)
by Tareq Hasan (MIT). This Windows app is an independent implementation;
the calculation core was written from the standard astronomical formulas.
Country/city data from [GeoNames](https://www.geonames.org/) (CC BY 4.0);
flags from [flag-icons](https://github.com/lipis/flag-icons) (MIT).
Full credits in `NOTICE.md`.

## License

PolyForm Noncommercial License 1.0.0 — see `LICENSE`.
Copyright X-TREME CORPORATION.
