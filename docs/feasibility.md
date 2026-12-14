# Drivers and licences

Checked on 11.12.2026.

## Drivers (Windows)

GlassWire 3.8 uses its own kernel driver `gwdrv.sys` (the `GWCtlSrv` service plus a Qt interface).
Most features do not need a driver of our own. Blocking is not part of this project.

| Feature | How | Own driver | Administrator rights |
| --- | --- | --- | --- |
| Graph and traffic accounting per application | ETW, kernel TCP/IP provider | no | yes |
| List of connections | IP Helper API (`GetExtendedTcpTable`) | no | no |
| Blocking an application | WFP from user mode, filters by app id | no | yes |
| Alerts about new applications | on top of monitoring | no | no |
| Scanning devices on the network | ARP, `SendARP`, ping | no | no |
| "Ask before connecting" (the connection waits for an answer) | WFP callout | **yes** | yes |

Without a driver the "ask" mode can be approximated: block by default, show a notification, and after permission the
application retries by itself. The first connection is lost.

If a driver is ever needed, it takes an EV code signing certificate and a Microsoft Partner Center account
(attestation signing or WHQL). The requirements change, so check Microsoft's documentation before that step.

## Licences

| Component | Licence | Paid |
| --- | --- | --- |
| .NET | MIT | no |
| Avalonia 12.2.1 | MIT (checked in the package) | no |
| TraceEvent 4.0.2 | MIT (checked in the package) | no |
| CommunityToolkit.Mvvm 8.4.2 | MIT (checked in the package) | no |
| ETW, WFP, IP Helper | part of Windows | no |
| Microsoft.Data.Sqlite, System.Drawing.Common, PerformanceCounter | MIT | no |
| DB-IP Lite (countries by IP) | CC BY 4.0, **a link to db-ip.com is required** (shown at the bottom of the window) | no |
| Natural Earth (map) | public domain | no |
| Flags from flagcdn.com (Flagpedia) | free to use under the site's terms | no |

The DB-IP database is worth updating monthly: `data/dbip-country-lite.csv.gz`.

To avoid:

- **Npcap**: the free edition does not allow redistribution with a product, an OEM licence starts at USD 39,980
  ([npcap.com/oem/redist](https://npcap.com/oem/redist)). This project does not need it.
- **WinDivert**: LGPLv3 or GPLv2 (from memory, not checked separately). Not needed.

Signing the application is not required to run it, but without it SmartScreen warns users.

## GlassWire as a model

Repeating the features and the general arrangement of screens is fine. The GlassWire name, logo, icons, artwork and
texts must not be copied. This is not legal advice.

## Linux

No drivers needed. Monitoring: eBPF (kernel with BTF); blocking: nftables by cgroup; the service under systemd.
The interface and the core are shared. An eBPF program using GPL-only helpers has to declare a GPL-compatible licence
(this concerns only the part loaded into the kernel).

## Sources

- https://learn.microsoft.com/en-us/windows/win32/fwp/permitting-and-blocking-applications-and-users
- https://learn.microsoft.com/en-us/windows/win32/api/fwpmu/nf-fwpmu-fwpmfilteradd0
- https://learn.microsoft.com/en-us/windows/win32/fwp/ale-layers
