# Third-Party Notices and Dependency Register

This register records the dependencies currently referenced by the solution, the
version verified at build time (2026-12-29), and their licenses. It must be
updated whenever a package is added or upgraded, and reviewed before any public
distribution.

The application is branded **Deep Hardware Monitor**. Its internal sensor adapter uses LibreHardwareMonitorLib as an unmodified NuGet dependency, credited below under MPL-2.0. The project's own source code, documentation and artwork are licensed under the MIT License; see `LICENSE` in the repository root. Third-party components remain under their own licenses and notices below. Re-verify this register before any public binary distribution.

## Direct dependencies

| Package | Version | Used by | License | Notes |
| --- | --- | --- | --- | --- |
| Avalonia | 12.2.2 | App, UI | MIT | UI framework |
| Avalonia.Desktop | 12.2.2 | App | MIT | Desktop platform backend |
| Avalonia.Themes.Fluent2 | 12.2.2 | App | MIT | Theme |
| Avalonia.Fonts.Inter | 12.2.2 | App | MIT | Embedded Inter font |
| CommunityToolkit.Mvvm | 8.4.2 | UI | MIT | Observable objects and commands |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | App | MIT | Composition root |
| LibreHardwareMonitorLib | 0.9.6 | Providers.LibreHardwareMonitor | MPL-2.0 | Sensor/hardware access |
| System.Management | 10.0.2 | Providers.Windows | MIT | WMI identification inventory |
| Microsoft.Data.Sqlite | 10.0.16 | Persistence | MIT | Local SQLite history |
| xunit | 2.9.3 | Tests | Apache-2.0 | Test framework |
| xunit.runner.visualstudio | 3.1.4 | Tests | Apache-2.0 | Test adapter |
| Microsoft.NET.Test.Sdk | 17.14.1 | Tests | MIT | Test host |
| coverlet.collector | 6.0.4 | Tests | MIT | Coverage collector (not yet enabled) |

## LibreHardwareMonitor and MPL-2.0

LibreHardwareMonitorLib is used as an unmodified NuGet dependency and is isolated
in `src/HardwareMonitor.Providers/LibreHardwareMonitor`. No LibreHardwareMonitor
source files have been copied, forked or modified in this repository.

RAMSPDToolkit-NDD is pulled transitively by LibreHardwareMonitorLib. This
application does not call it or bundle a driver library; the Windows installer
separately installs the signed CPU sensor driver described below.

## PawnIO Setup (bundled CPU sensor driver installer)

| Field | Value |
| --- | --- |
| Component | PawnIO Setup (`PawnIO_setup.exe`) |
| Version | 2.2.0 |
| Author / publisher | namazso |
| License (winget manifest) | Proprietary (Freeware); Offline Distribution Supported: true |
| Copyright | © 2025 namazso |
| Source | https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0 |
| SHA-256 | `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032` |
| Purpose | Installs the signed kernel driver used for CPU MSR telemetry (package/per-core temperatures, MSR clocks and CPU power) |

`scripts/publish.ps1` downloads this unmodified official installer, verifies
the SHA-256 above, and places it in `artifacts/third-party/`. The Inno Setup
installer bundles it as a temporary file and runs `PawnIO_setup.exe -install
-silent` automatically during setup when the driver is not already installed.
No separate user action or toggle is required. The driver installer may require
a reboot (exit code 3010); the setup prompts for restart when requested.

Before publishing a binary release, re-verify the PawnIO distribution terms and
include any license/copyright text required by its publisher.

MPL-2.0 is a file-level copyleft license: if LHM source files are later modified or
redistributed in source form, those files and their notices must remain available
under MPL-2.0. Any future patch should be contributed upstream where practical.
Review this before shipping an installer that bundles the library.

## Transitive dependencies observed in the restore graph

Versions come from the resolved `project.assets.json`. Licenses were spot-checked
from NuGet metadata or package contents; entries marked *unverified* still need a
final confirmation from the package contents before distribution.

| Package | Version | License | Status |
| --- | --- | --- | --- |
| SkiaSharp, SkiaSharp.NativeAssets.Win32 (and other native asset packages) | 3.119.4 | MIT | verified |
| HarfBuzzSharp | 8.3.1.3 | MIT | verified |
| MicroCom.Runtime | 0.11.7 | MIT | verified |
| Tmds.DBus.Protocol | 0.94.1 | MIT | verified |
| Microsoft.IO.RecyclableMemoryStream | 3.0.1 | MIT | verified |
| SQLitePCLRaw.bundle_e_sqlite3 / core / lib.e_sqlite3 | 2.1.14 | Apache-2.0 | verified via package metadata (bundled SQLite is public domain) |
| DiskInfoToolkit | 1.1.2 | MPL-2.0 | verified |
| RAMSPDToolkit-NDD | 1.4.2 | MPL-2.0 | verified |
| BlackSharp.Core | 1.0.7 | MPL-2.0 | verified |
| HidSharp | 2.6.4 | Apache-2.0 | verified from LICENSE.txt in package |
| Mono.Posix.NETStandard | 1.0.0 | Microsoft .NET Foundation license terms (fwlink) | needs legal confirmation |
| System.Management, System.CodeDom, System.IO.Ports and runtime.* packages | 10.0.x | MIT | verified via Microsoft packages |
| System.IO.FileSystem.AccessControl | 5.0.0 | MIT | verified via Microsoft packages |
| Newtonsoft.Json | 13.0.3 | MIT | test-only transitive |
| xunit.* support packages | 2.9.3 | Apache-2.0 | verified |

`AvaloniaUI.DiagnosticsSupport` was considered but is not referenced by the
solution and is therefore not distributed.

## Maintenance rules

1. Record every new direct package with version, license and purpose.
2. Re-check transitive licenses when upgrading a provider library.
3. Keep provider packages isolated to their provider project.
4. Never copy third-party source without reviewing its license first.
5. Include this file and required license texts in installer artifacts.
6. Re-run the license check before tagging a release.
