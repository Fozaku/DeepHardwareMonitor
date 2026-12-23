# Architecture

Status: Phase 0 / first Phase 1 vertical slice implemented.
Scope: read-only hardware identification and live sensor display.

## 1. Goals and constraints

The architecture follows `PLAN.md`:

- Accuracy before appearance; never invent or estimate sensor values.
- Provider-specific types never leave the provider project.
- A failing provider or sensor must not crash the application.
- Every reading keeps provider, native sensor id, unit and timestamp.
- Missing values are explicitly unavailable, never `0`.
- Read-first: no clock, voltage, fan or firmware modification.

## 2. Solution layout

| Project | Responsibility | Key dependencies |
| --- | --- | --- |
| `src/HardwareMonitor.Core` | Domain models and provider interfaces. No third-party packages. | none |
| `src/HardwareMonitor.Engine` | Provider orchestration, normalization, session state, diagnostics, report export and settings. | Core |
| `src/HardwareMonitor.Providers/LibreHardwareMonitor` | Isolated LibreHardwareMonitor adapter. | Core, LibreHardwareMonitorLib 0.9.6 |
| `src/HardwareMonitor.Providers/Windows` | Windows-native memory provider and WMI identification inventory. | Core, System.Management 10.0.2 |
| `src/HardwareMonitor.Persistence` | SQLite sensor history (schema, batch insert, retention). | Core, Microsoft.Data.Sqlite 10.0.16 |
| `src/HardwareMonitor.UI` | Avalonia views, view models, theme. | Core, Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2 |
| `src/HardwareMonitor.App` | Composition root: DI, window creation, app lifetime. | all of the above |
| `tests/HardwareMonitor.Engine.Tests` | Deterministic unit tests (no hardware). | Core, Engine, xUnit |
| `tests/HardwareMonitor.Providers.Windows.Tests` | Deterministic tests for memory mapping/provenance. | Core, Providers.Windows, xUnit |
| `tests/HardwareMonitor.Persistence.Tests` | SQLite round-trip, filtering and retention tests. | Core, Persistence, xUnit |
| `tests/HardwareMonitor.Hardware.Tests` | Opt-in real-hardware smoke test and report writer. | Core, Engine, both providers, xUnit |

Dependency direction:

```text
App ──> UI ──> Core
 │       └────> (no provider types)
 ├────> Engine ──> Core
 ├────> Persistence ──> Core
 ├────> Providers.LibreHardwareMonitor ──> Core
 └────> Providers.Windows ──> Core

Engine and UI do not reference any provider project.
```

## 3. Domain model

`SensorReading` (Core) is the contract between providers, engine and UI:

- `SensorId` - stable application id, provider-scoped.
- `HardwareId` - owning device id.
- `Name`, `SensorType` - provider display name and canonical type.
- `Value` (`double?`) and `Unit` - `null` means unavailable.
- `Provider`, `ProviderVersion`, `NativeSensorId` - provenance.
- `Timestamp` - UTC time of the sample.
- `IsAvailable`, `IsStale`, `Quality`, `AvailabilityNote`.
- `ValueOrigin` - `Measured`, `FirmwareReported`, `OsReported`, `Decoded`, `Derived`, `Unknown`.

`IHardwareProvider` defines the lifecycle:

```csharp
Task<ProviderStatus> InitializeAsync(CancellationToken);
Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken);
Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken);
```

`IMonitoringService` exposes the latest provider statuses, devices, readings, last
update time and a `StateUpdated` event. Additional Core contracts cover system
inventory (`SystemInventory`), diagnostics (`DiagnosticContext`,
`DiagnosticFinding`, `IDiagnosticRule`), reports (`MonitoringSnapshot`,
`IReportExporter`) and settings (`MonitoringSettings`, `ISettingsStore`).

## 4. Monitoring flow

1. `App` composes the providers (LHM, Windows memory, Windows CPU clocks,
   Windows ACPI thermal zones) and `MonitoringService` in a DI container
   (`Microsoft.Extensions.DependencyInjection`).
2. `MainWindowViewModel.StartAsync` calls `InitializeAsync` once: each provider is
   initialized, then hardware is discovered. Device lists are replaced as a whole.
   The WMI inventory provider is read once in the background (and on demand).
3. A configurable refresh loop (default 2 s, 1-10 s in Settings) calls `RefreshAsync`.
4. `RefreshAsync` reads each operational provider, normalizes all readings,
   replaces the latest snapshot, updates the `SensorStateStore` (session
   min/max/last) and raises `StateUpdated`.
5. The view model marshals UI updates to the Avalonia UI thread and rebuilds the
   observable collections. On the history cadence (default 30 s) it writes
   available readings to SQLite, prunes beyond retention and refreshes the
   selected chart.

Provider exceptions are caught per provider. A failed refresh marks that provider
`Failed` but keeps previously discovered devices and other providers' data intact.

## 5. Normalization rules (`SensorNormalizer`)

- Blank `SensorId`, `HardwareId`, `Name` or `Provider` throws (provider bug, caught
  by the engine and reported as a provider failure).
- Non-finite values (`NaN`, `+/-Infinity`) become `null` and unavailable.
- `IsAvailable = false` clears any value.
- `IsAvailable = true` with a `null` value is downgraded to unavailable.
- Readings older than `staleAfter` (default 5 s), or with `default` timestamps,
  are marked stale and annotated.
- Units and sensor types are mapped to canonical constants (`Units`,
  `SensorTypes`); unknown values are preserved rather than guessed.
- `ReadingQuality` distinguishes `measured`, `os-reported`, `derived`, `error`
  and `suspect-zero`. A zero CPU power reading from LHM is kept but flagged
  `suspect-zero` (it usually means the power counters are inaccessible without
  elevation); the UI shows it as `Check` instead of `Live`.

## 6. Identity strategy

- Device id: `deep-hardware-monitor:{LHM identifier}` e.g. `deep-hardware-monitor:/intelcpu/0`;
  `windows-memory:physical` for the OS memory device.
- Sensor id: `deep-hardware-monitor:{LHM identifier}#{enumeration index}` or
  `windows-memory:{metric}` (e.g. `windows-memory:memory/used`).

LHM can report two different sensors with the same identifier on one node (observed:
`/gpu-nvidia/0/load/3` for both "GPU Bus" and "GPU Memory"). The enumeration index
keeps application ids unique, while `NativeSensorId` preserves the raw provider id
for troubleshooting. A real-hardware test asserts that all `SensorId` values are
distinct.

## 7. Providers

### 7.1 Windows memory provider

`WindowsMemoryProvider` reads `GlobalMemoryStatusEx` (no elevation) and emits one
`Memory` device plus seven readings: total, available and used physical memory
(GB), memory load (%), commit limit, commit available and commit used (GB).
Direct OS values are `OsReported`; used = total - available is `Derived`. The
mapping is pure and unit-tested with synthetic snapshots; the real-hardware smoke
test verifies a live read.

### 7.1b Windows CPU & CPUID provider

`CpuIdReader` reads processor identification directly via `X86Base.CpuId` and
Windows `GetLogicalProcessorInformationEx` (no driver or elevation): vendor,
brand string, Family/Model/Stepping, hybrid P-core / E-core topology, CPUID
leaf `0x16` base/max/bus clocks, L1/L2/L3 cache hierarchy, and instruction-set
flags. `WindowsCpuProvider` polls Windows PDH
`\Processor Information(*)\% Processor Performance` and `Processor Frequency` to
emit live per-core effective clocks (`MHz`), average CPU clock, and performance
percentage without requiring a kernel driver.

### 7.1c LibreHardwareMonitor provider & PawnIO detection

`LibreHardwareMonitorProvider` calls `hardware.Update()` recursively on every
hardware and sub-hardware node on each poll so RAM, VRAM, Intel iGPU, and
battery telemetry stay live. It also inspects `LibreHardwareMonitor.PawnIo.PawnIo`
via `GetPawnIoStatus()` and surfaces `IDriverAccessService` (`WindowsDriverAccessService`)
so the UI explains clearly when CPU MSR temperatures/clocks/power require the
optional signed `PawnIO` driver (`namazso.PawnIO`) without ever silently
installing drivers. Battery `Designed Capacity` and `Fully-Charged Capacity`
are tagged `ValueOrigin.FirmwareReported`.

### 7.1d Windows ACPI thermal-zone provider

`WindowsThermalProvider` subscribes to the Windows PDH counter
`\Thermal Zone Information(*)\Temperature` (no elevation, no driver). Values are
Kelvin from ACPI firmware and are converted to Celsius; implausible or missing
samples stay unavailable instead of being estimated. Readings are tagged
`ValueOrigin.FirmwareReported`, `ReadingQuality.OsReported`, and their notes state
explicitly that they are system-level zones, not per-core CPU MSR temperatures.
The CPU page shows a live ACPI zone card alongside the unavailable package/core
MSR cards, and the overview lists it as a separate reading. `ThermalZoneMapper` is
pure and unit-tested.

### 7.2 Windows inventory provider

`WindowsInventoryProvider` reads `root\CIMV2` and
`root\Microsoft\Windows\Storage` through `System.Management` (no elevation)
and returns nine sections: System & OS, Motherboard & BIOS, Processor, Memory
modules (SMBIOS generation), Memory SPD profiles, Graphics, Storage, Storage
health (`MSFT_PhysicalDisk`) and Battery. It does not read live sensors, serial
numbers or the computer name. A failure in one WMI class produces an
"Unavailable" row for that section only. Inventory is display data, not a
measurement; WMI caveats are shown as section notes (for example, `AdapterRAM`
is often capped and storage interface strings are generic).

The **Memory SPD profiles** section never claims profile data. SPD/XMP/EXPO
decoding needs elevated SMBus access through a trusted signed driver; `PLAN.md`
forbids installing or loading drivers silently, so the section reports the
restriction and lists the SMBIOS-exposed module facts instead. The **Storage
health** section reports the Windows Storage WMI health state, media, bus
type and firmware; detailed SMART/NVMe attribute logs are not exposed by that
API and are not fabricated.

## 8. Threading and lifetime

- Providers do blocking hardware work inside `Task.Run` and guard their state with
  a lock; one provider instance is shared.
- `MonitoringService` serializes refresh/initialize with a `SemaphoreSlim`.
- UI collection updates happen only on the Avalonia dispatcher thread.
- `CancellationTokenSource` in the view model is cancelled on window close;
  providers and services are disposed by the DI container.

## 9. Diagnostics, reports and settings

### 9.1 Diagnostics

`DiagnosticEngine` runs independent `IDiagnosticRule` implementations and isolates
rule exceptions. Default rules cover: failed/unavailable providers, stale
readings, suspect-zero values, high OS memory load, unavailable CPU temperature
(reported as informational, not a fault) and total absence of live data. Every
finding carries severity, confidence, evidence and an optional recommendation.
No hardware-specific temperature, voltage or fan threshold is assumed.

### 9.2 Reports

`ReportExporter` writes a local JSON, CSV, HTML or PDF snapshot under
`%LOCALAPPDATA%\DeepHardwareMonitor\reports`. The export includes providers, devices,
WMI + CPUID inventory, every reading with provenance, and diagnostics. Unavailable
values stay `null` in JSON, empty in CSV, and `Unavailable` in HTML/PDF. Nothing
is uploaded, and serial numbers/computer names are never collected.

### 9.3 Settings and session statistics

`SettingsStore` persists the refresh interval (1-10 s), history sample interval
(10-300 s) and retention (1-90 days) in
`%LOCALAPPDATA%\DeepHardwareMonitor\settings.json`; unreadable or invalid JSON falls
back to defaults. The view model keeps per-sensor session minimum, maximum and
valid sample count for display; the persistent history is separate.

### 9.4 SQLite history

`SqliteHistoryStore` writes available, finite readings to
`%LOCALAPPDATA%\DeepHardwareMonitor\history.db` with a `sensors` table and a
`samples` table keyed by `(sensor_id, timestamp_ms)`. Unavailable values are not
stored as zero. The first sample is written at startup, then on the configured
cadence; retention is pruned on startup, daily, and when the setting changes.
The History page queries one sensor over a selected range (5 minutes to 24 hours),
computes min/average/max from real samples, and draws a normalized polyline. The
chart shows "no samples" rather than inventing a flat line when data is absent.

### 9.5 Privileged access

`IElevationService` / `WindowsElevationService` only detects whether the process
is elevated and, when the user explicitly clicks **Restart as administrator**,
starts the same executable with the `runas` verb (UAC prompt). The app never
elevates itself automatically and keeps running as a standard user if elevation
is cancelled. `IDriverAccessService` / `WindowsDriverAccessService` offers a
strictly user-initiated **Install PawnIO (winget)** button that opens a visible
PowerShell window running `winget install --id namazso.PawnIO --exact`; nothing
is installed silently by the application. Elevated LHM access and PawnIO-based
CPU MSR temperatures/clocks/power still require that user interaction and have
not been verified automatically.

### 9.6 Packaging and signing

`scripts/publish.ps1` publishes a self-contained single-file `win-x64` build
(version `0.1.0`), removes PDBs, copies notices, and creates
`artifacts/DeepHardwareMonitor-win-x64.zip`. It accepts
`-SignCertificateThumbprint` to sign with `signtool.exe` when a certificate is
available; without it the build is explicitly reported as unsigned.
`installer/DeepHardwareMonitor.iss` is an Inno Setup 6 script for the published
files; ISCC was not installed on the build machine, so the installer compile
path remains to be verified on a machine with Inno Setup.
## 10. Verified versions

| Package | Version | License |
| --- | --- | --- |
| Avalonia, Avalonia.Desktop, Themes.Fluent2, Fonts.Inter | 12.2.2 | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT |
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 |
| System.Management | 10.0.2 | MIT |
| Microsoft.Data.Sqlite | 10.0.16 | MIT |
| SQLitePCLRaw.bundle_e_sqlite3 / core / lib | 2.1.14 | Apache-2.0 |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.4 | Apache-2.0 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT |
| coverlet.collector | 6.0.4 | MIT |

All packages have native `net10.0` targets. See `THIRD-PARTY-NOTICES.md` for the
transitive dependency list and open license items.

## 11. Known limitations (deliberate at this milestone)

- Standard mode remains the default. Per-core/package CPU MSR temperatures,
  LHM MSR clocks and RAPL package power are unavailable until the optional signed
  PawnIO driver (or a verified elevated run) is provided by the user; CPU power
  counters may report 0 W and are flagged `suspect-zero`. Live per-core effective
  clocks (Windows PDH) and a system-level ACPI thermal zone work without a driver,
  but the ACPI zone is not a per-core temperature.
- SPD/XMP/EXPO profile decode is not implemented because it requires a trusted
  SMBus driver that this app does not install or load. Only SMBIOS facts
  (DDR4-3200, part number, configured rate) are shown; presence of XMP/EXPO is
  not claimed.
- Storage health uses Windows Storage WMI state only; raw SMART/NVMe attribute
  logs, temperatures and wear counters are unavailable through that API and are
  not fabricated.
- History stores raw samples only; there is no aggregation, downsampling or
  cross-session analytics yet. The chart is a line view, not a statistical
  analysis.
- WMI inventory is identification data; `AdapterRAM` can be capped (2 GB and 4 GB
  were reported for 6 GB-class GPUs) and is labelled accordingly.
- Diagnostics are rule-based and intentionally conservative; they are not a
  hardware-failure diagnosis.
- Installer compile (Inno Setup) and code signing are not verified on this
  machine; publish/zip and unsigned single-file execution are verified.
- The scheduler is responsive to the settings interval but still uses one loop
  for all providers and rebuilds UI collections per refresh.
- `ValueOrigin` is set per source: LHM sensors default to `Measured`, battery
  capacity/energy and the ACPI thermal zone are `FirmwareReported`, Windows PDH
  clocks are `Derived`, and Windows memory load/available are `OsReported` /
  `Derived`. Any remaining provider-specific fields should be reviewed as new
  providers are added.
- `SensorType.Level` is mapped to `%` and `Data`/`SmallData` to `GB`/`MB` based on
  LHM conventions; these mappings should get a second review whenever storage or
  battery providers change.

## 12. Next architectural steps

1. History aggregation/downsampling and multi-sensor comparison views.
2. Evaluate a trusted, separately installed SPD driver (for example PawnIO)
   with explicit user consent; never bundle or silently load a driver.
3. NVMe health-log / SMART provider with permission-aware availability.
4. Verify CPU temperature/clock sensors after the opt-in elevated restart.
5. Per-provider sampling schedule, bounded queues and batched UI updates.
6. Compile the Inno Setup installer and test a signed release on a clean VM.
