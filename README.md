# DataGate NetLens

A network monitor in the spirit of GlassWire, without blocking. Windows for now, Linux later.

## Screens

| Screen | What it shows |
| --- | --- |
| Traffic | graph, summary (apps, hosts, types, countries), map; period from 5 minutes to a month |
| Apps | active applications, versions, hosts, speed, mini graph |
| Log | first network activity, version changes, new devices |
| Network scanner | devices of the local subnet and their manufacturers, manual and automatic scanning |
| Resources | CPU, memory, disk and graphics card over 5 minutes: the whole computer or one program |

The interface is available in English and Russian, with light and dark themes, a tray icon and popup notifications. Closing the window minimises it to the tray (can be turned off in the settings).

Besides new programs and devices, the log and the notifications cover Remote Desktop connections, changes of DNS servers, proxy, the hosts file and network adapters, and loss of internet access.

Clicking the traffic graph shows the programs and hosts of that moment. Rows on the traffic screen work as filters, "N more" expands a list, and the handles on the lower timeline select a time range. The settings (gear in the top right corner) hold the language, theme, autostart, notifications, data limit, and how long history is kept or whether to clear it. The CSV button on the traffic screen saves what is shown to a file.

To sign a build: `scripts/Build-Installer.ps1 -CertificateThumbprint <thumbprint>` (a code signing certificate in the personal store). The list of essential features and of what is still missing: [docs/checklist.md](docs/checklist.md).

## Layout

| Project | Role |
| --- | --- |
| `src/DataGateNetLens.Core` | traffic accounting, history in SQLite, countries by IP, protocol, platform interfaces |
| `src/DataGateNetLens.Platform.Windows` | ETW monitor and DNS names, scanner, resource usage, pipe access |
| `src/DataGateNetLens.Platform.Linux` | stubs |
| `src/DataGateNetLens.Service` | background service with administrator rights, keeps the history |
| `src/DataGateNetLens.App` | Avalonia interface, without elevated rights |
| `src/DataGateNetLens.Installer` | installer and uninstaller |
| `data` | world map, IP to country database, flags, manufacturers by MAC (IEEE) |

History is stored in `%ProgramData%\DataGateNetLens\netlens.db` and kept for 1 month by default (configurable). User settings and the application error log (`app.log`) are in `%LocalAppData%\DataGateNetLens`.

## Installation

Ready installers are in [Releases](https://github.com/IMKolganov/DataGateNetLens/releases). They are not signed, so Windows warns about an unknown publisher. A release is built automatically when a `v<version>` tag is pushed.

To build the installer yourself (only the .NET SDK is needed, no administrator rights):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Build-Installer.ps1
```

The result is `dist\DataGateNetLensSetup-<version>.exe`, a wizard modelled on the DataGate VPN installer. The program is
embedded in the file and the target computer does not need .NET. It installs the `DataGateNetLens` service and the
interface into `Program Files`, adds autostart to the tray, shortcuts and an entry in "Installed apps". Running it again
updates the program. Uninstall from "Installed apps" or with the "Uninstall" button of the installer. Silent removal:
`--uninstall --quiet`.

The version is set in `Directory.Build.props`.

## Running from source

The .NET SDK 10 is required.

The service with real data (terminal **run as administrator**):

```powershell
dotnet run --project src/DataGateNetLens.Service
```

Or with made-up data, without administrator rights:

```powershell
dotnet run --project src/DataGateNetLens.Service -- --demo
```

The interface (in a second terminal):

```powershell
dotnet run --project src/DataGateNetLens.App
```

For the demo service the interface is also started with `--demo`: the demo has its own pipe and settings, so it runs
next to an installed copy.

```powershell
dotnet run --project src/DataGateNetLens.App -- --demo
```

Tests:

```powershell
dotnet test
```

## What is next

1. Signing the installer with a certificate: without it Windows warns about an unknown publisher.
2. The remaining notifications and features from [docs/checklist.md](docs/checklist.md).
3. Linux: eBPF, resource usage, scanner, a systemd unit, permissions of the Unix socket.

Drivers and licences: [docs/feasibility.md](docs/feasibility.md).

## Data and its sources

| File | Source | Terms |
| --- | --- | --- |
| `data/dbip-country-lite.csv.gz` | [IP Geolocation by DB-IP](https://db-ip.com) | CC BY 4.0 |
| `data/ne_110m_admin_0_countries.geojson` | [Natural Earth](https://www.naturalearthdata.com) | public domain |
| `data/flags` | [flagcdn.com](https://flagcdn.com) (Flagpedia) | free to use under the site's terms |
| `data/oui.tsv.gz` | [IEEE registry](https://standards-oui.ieee.org/oui/oui.csv), packed by `scripts/pack-oui.py` | public registry; no separate redistribution licence was found |

## Licence

The code is under the [MIT licence](LICENSE). The files in `data` belong to their sources and follow the terms in the table above.

## Texts

All strings of the program are in `src/DataGateNetLens.App/Localization/Strings.cs`, those of the installer in
`src/DataGateNetLens.Installer/InstallerText.cs`. The service sends language-neutral values and the interface translates
them. The language is taken from the user's choice, then from the choice made in the installer, then from Windows.
