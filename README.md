# Muslim Prayer Times

![Muslim Prayer Times](src/App/Assets/AppIcon-128.png)

A free, native Windows tray app for Islamic prayer times — a live countdown
to the next Salah, full Adhan playback, per-prayer notifications, and
calculation methods for every country in the world. Completely offline:
no account, no tracking, no ads.

Made with ❤️ in Bangladesh by **X-TREME CORPORATION**.

## Features

- **Tray at a glance** — next prayer and live countdown in the system tray,
  with 7 label styles; click for today's six times with the next highlighted.
- **First-run setup** — choose your country (all countries, with flags),
  then your language (English plus your country's language), then your city.
  Calculation method, madhab and timezone are set automatically per country.
- **Worldwide** — 250 countries and 34,000+ cities offline, manual
  coordinates, Windows location auto-detect, high-latitude rules.
- **10 calculation methods** — Diyanet, Muslim World League, ISNA,
  Umm al-Qura, Egyptian, Karachi, Moonsighting, JAKIM, Kemenag and Manual,
  with Standard/Hanafi Asr, per-prayer minute adjustments and precaution
  minutes. Bangladesh defaults to Karachi (Fajr/Isha 18°) with Hanafi Asr.
- **Adhan & notifications** — per prayer: prayer-time alert, early reminder
  and iqamah alert, each with its own sound; full Adhan (Makkah / Madinah)
  with a Stop control, a separate Fajr adhan, preview, volume and fade-in.
- **Sound catalog** — new adhan voices and notification sounds arrive
  through a GitHub catalog without an app update; sounds can be added or
  removed by name, per category. See `docs/catalog.md`.
- **Languages** — language-pack system; Bangla, English, Arabic (RTL) and
  Turkish built in, more languages added as packs.
- **Native & light** — WinUI 3, no Electron/WebView. Classic Inno Setup
  installer with Velopack auto-updates from GitHub Releases.
- **Private** — times are calculated on your PC from your coordinates.
  Nothing leaves the device.

## Build

Requirements: Windows 10/11, .NET 8 SDK, Windows App SDK.

```powershell
dotnet test tests/PrayerCore.Tests   # calculation core tests
dotnet build src/App -c Release      # the app (Windows only)
```

Packaging (Velopack + Inno Setup) is scripted in `installer/` and runs in
GitHub Actions (`.github/workflows/build.yml`) on a Windows runner.

## Project layout

```
src/PrayerCore/    Pure calculation core (no UI/IO), unit-tested
src/App/           WinUI 3 tray app (panel, settings, setup, About)
tests/             PrayerCore tests
data/              Offline countries, cities, flags (see data/DATA-LICENSE.md)
catalog/           Sound & language catalog (see docs/catalog.md)
installer/         Inno Setup script + Velopack packaging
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
