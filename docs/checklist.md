# Essential features: what exists and what was missing

The list is for a desktop network monitor with a background service (GlassWire-like, without blocking).
"Added" means done in the pass of 11.12.2026 or later.

## Installer

| Feature | State |
|---|---|
| Shortcuts in the Start menu and on the desktop | existed (checkboxes on by default) |
| Autostart, service restarted after a failure | existed; autostart checked after a reboot |
| Entry in "Installed apps", uninstall | existed |
| Update in place, closing a running copy, rollback on failure | existed |
| Starting the program after installation | existed |
| Name, publisher and version in the exe properties | added |
| Warning when installing an older version | added |
| Protection against two installers at once | added |
| Removing personal settings together with the history | added |
| Digital signature | the build can sign, but needs a paid certificate; without it Windows SmartScreen warns |

## Program

| Feature | State |
|---|---|
| Tray icon, closing to the tray, single instance | existed |
| Notifications about new applications, updates, devices | existed |
| Dark and light themes, English and Russian | existed |
| Settings screen | added |
| Turning notifications off (all, by kind, pause from the tray) | added |
| Autostart on/off from the program | added |
| What the close button does: tray or exit; a hint on the first minimise | added |
| How long history is kept, clearing it | added |
| Remembering window size and position | added |
| Speed in the tray icon tooltip | added |
| Sorting the list of applications | added |
| Application menu: open file location, copy path and hosts | added |
| A clear message when the service is not running, and a button to start it | added |
| Application error log | added |
| "About": version, data sources and licences | added |

## Added in the second pass

| Feature | State |
|---|---|
| Data limit (day or month), warnings at 80% and 100% | added; the warnings are covered by tests, not seen on screen |
| Export of the shown range to CSV | added |
| Event marks on the timeline | added; the tooltip on hover is not checked |
| Signing step in the installer build (`-CertificateThumbprint`) | added, not checked without a certificate |

## Comparison with the GlassWire website

Based on the pages glasswire.com/features and /userguide, without the firewall.

| Feature | State |
|---|---|
| Resources per program: CPU, memory, read and write, graphics card | added |
| Click on the graph: who was busy at that moment (to the minute) | added |
| Load per core, disk queue, separate graphics card engines | no |
| Notifications: Remote Desktop, DNS and proxy changes, internet loss, hosts file, network adapters, device leaving and returning | added; not checked against real system changes |
| Notifications: ARP spoofing, evil twin Wi-Fi, suspicious hosts, "while you were away" summary, changes of program settings | no |
| Program changes (only version changes for now) | partly |
| Graph breakdown by program and type, view by publisher | no |
| Pause and snapshot of the graph, idle marks, choosing a date | no |
| Connection lines on the map, host information lookup | no |
| Scanner: device manufacturer from the IEEE registry | added |
| Scanner: Wi-Fi network name | no |
| Mini window, remote computers, VirusTotal, incognito, bits or bytes, graph colours, Windows event log, password on settings, moving and copying the database | no |

## Not there yet

- Update check: needs an agreed place where new versions are published
- Digital signature of the files: needs a paid certificate
- Blocking (firewall): not planned
