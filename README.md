# Prayer Times

Prayer times and Adhan for Windows 10 and 11, built with WinUI 3.

- Worldwide offline city search, optional location detection, manual coordinates
- 16 calculation methods, Asr school, high latitude rules, per-prayer minute corrections
- Your own audio files for the Adhan, with a separate one for Fajr
- Notifications, reminders, tray icon, desktop widget, Windows Widgets board
- English, Persian and Arabic, with Hijri and Jalali dates

## Install

Needs the .NET 10 SDK.

```powershell
.\tools\install.ps1
```

For the Win+W widget, turn on Developer Mode (Settings > System > For developers), then:

```powershell
.\tools\install.ps1 -Widgets
```

After installing, open Settings in the app: choose your city, then an Adhan audio file.

## Develop

```powershell
dotnet test tests/Adhan.Core.Tests
```

```powershell
dotnet build src/Adhan.App -p:Platform=x64 -p:WindowsPackageType=None
```

- `src/Adhan.Core`: calculation, cities, settings, texts
- `src/Adhan.App`: windows, tray, playback, widget provider, package manifest

Settings and `error.log` are in `%LOCALAPPDATA%\PrayerTimes`.

## Limits

- The Adhan plays only while the app is running and the PC is awake.
- City names and calculation method names are shown in English.
- City search covers places with more than 15,000 people; use coordinates for smaller ones.
- Compare a day of times with your local authority before relying on them.

## Credits

City data: [GeoNames](https://www.geonames.org/), CC BY 4.0.

Persian font: [Vazirmatn](https://github.com/rastikerdar/vazirmatn), SIL Open Font License 1.1.
