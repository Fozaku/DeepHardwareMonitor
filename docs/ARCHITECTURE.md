# Architecture

Status: Phase 1–7 implemented (monitoring, inventory, diagnostics, history,
reports, packaging and UI/theme polish); elevated CPU MSR telemetry and host
installer install/uninstall are verified. Clean-VM installer test and code
signing remain.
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
| `src/HardwareMonitor.Engine` | Provider orchestration, recovery/cadence, normalization, session state, diagnostics, update check, report export and settings. | Core |
| `src/HardwareMonitor.Providers/LibreHardwareMonitor` | Isolated LibreHardwareMonitor adapter. | Core, LibreHardwareMonitorLib 0.9.6 |
| `src/HardwareMonitor.Providers/Windows` | Windows-native memory, CPU clock, thermal-zone, storage-health providers and WMI identification inventory. | Core, System.Management 10.0.2 |
| `src/HardwareMonitor.Persistence` | SQLite sensor history (schema, batch insert, retention). | Core, Microsoft.Data.Sqlite 10.0.16 |
| `src/HardwareMonitor.UI` | Avalonia views, view models and theme. | Core, Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2 |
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
`IReportExporter`), settings (`MonitoringSettings`, `ISettingsStore`), local
history (`IHistoryStore`) and update checking (`IUpdateService`).

## 4. Monitoring flow

1. `App` composes the providers (LHM, Windows memory, Windows CPU clocks,
   Windows ACPI thermal zones, Windows storage health) and `MonitoringService`
   in a DI container (`Microsoft.Extensions.DependencyInjection`).
2. `MainWindowViewModel.StartAsync` calls `InitializeAsync` once: each provider is
   initialized, then hardware is discovered. Device lists are replaced as a whole.
   The WMI inventory provider is read once in the background (and on demand).
3. A configurable refresh loop (default 2 s, 1-10 s in Settings) calls `RefreshAsync`.
   Providers may have an individual polling cadence (storage health: 5 s); a
   failed provider is retried automatically after 15 s and restores its devices
   and readings when recovery succeeds.
4. `RefreshAsync` reads each due operational provider, normalizes all readings,
   replaces the latest snapshot, updates the `SensorStateStore` (session
   min/max/last) and raises `StateUpdated`.
5. The view model marshals UI updates to the Avalonia UI thread and coalesces
   bursts of provider events into batched UI updates. On the history cadence
   (default 30 s) it writes available readings to SQLite, prunes beyond
   retention and refreshes the selected chart.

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
signed `PawnIO` driver (`namazso.PawnIO`). The application runtime never installs
or loads a driver itself, and the standalone zip/exe does not include one. The
Inno Setup installer bundles the official signed `PawnIO_setup.exe` and installs
it automatically during setup when the driver is not already present (there is
no user-facing toggle). Battery `Designed Capacity` and `Fully-Charged Capacity`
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

### 7.1e Windows storage health provider

`WindowsStorageHealthProvider` queries `root\Microsoft\Windows\Storage`
(`MSFT_PhysicalDisk` plus `MSFT_StorageReliabilityCounter`) through
`System.Management` and maps the results with the pure, unit-tested
`StorageHealthMapper`. For each supported disk it emits available counters:
drive temperature, wear, power-on hours, total read/write errors, uncorrected
read/write errors and start/stop or load/unload cycles. Counters the device or
permissions do not expose remain unavailable with an explicit note (for example
"Run Deep Hardware Monitor as administrator or check device support") and are
never zero-filled. The provider is polled every 5 s.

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
decoding needs elevated SMBus access through a trusted signed driver that is not
bundled, and the runtime never loads an SMBus driver, so the section reports the
restriction and lists the SMBIOS-exposed module facts instead. The **Storage
health** section reports the Windows Storage WMI health state, media, bus
type and firmware, enriched with the same reliability counters exposed by the
`windows-storage` provider (see 7.1e) where available; raw SMART/NVMe attribute
logs beyond those counters are not exposed by that API and are not fabricated.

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
rule exceptions. Rules cover: failed/unavailable providers, stale readings,
suspect-zero values, OS memory load pressure, unavailable CPU temperature
(informational, not a fault), configurable CPU/GPU/storage temperature
thresholds, CPU throttling risk, per-core load imbalance, fan RPM anomalies,
storage health/wear/uncorrected errors, storage inventory warning states,
memory rated-vs-configured rate mismatch and total absence of live data. Every
finding carries severity, confidence, evidence and an optional recommendation.
Thresholds (CPU/GPU/storage temperatures, memory load, storage wear, core
imbalance) are persisted settings, not hidden hard-coded constants.

### 9.2 Reports

`ReportExporter` writes a local JSON, CSV, HTML or PDF snapshot under
`%LOCALAPPDATA%\DeepHardwareMonitor\reports`. The export includes providers, devices,
WMI + CPUID inventory, every reading with provenance, and diagnostics. Unavailable
values stay `null` in JSON, empty in CSV, and `Unavailable` in HTML/PDF. Nothing
is uploaded, and serial numbers/computer names are never collected.

### 9.3 Settings and session statistics

`SettingsStore` persists the appearance theme (Dark/Light), refresh interval
(1-10 s), history sample interval (10-300 s), retention (1-90 days), temperature
unit, tray behaviour (`CloseToTray`, `StartMinimizedToTray`) and diagnostic
thresholds in `%LOCALAPPDATA%\DeepHardwareMonitor\settings.json`; unreadable or
invalid JSON falls back to defaults. The view model keeps per-sensor session minimum, maximum
and valid sample count for display; the persistent history is separate.

### 9.4 SQLite history

`SqliteHistoryStore` writes available, finite readings to
`%LOCALAPPDATA%\DeepHardwareMonitor\history.db` with a `sensors` table and a
`samples` table keyed by `(sensor_id, timestamp_ms)`. Unavailable values are not
stored as zero. The first sample is written at startup, then on the configured
cadence; retention is pruned on startup, daily, and when the setting changes.
The History page queries a primary sensor over a selected range (5 minutes to
24 hours), computes min/average/max from real samples, and draws a normalized
polyline. An optional secondary sensor is overlaid on a shared scale or a
normalized scale when units differ. The page also shows a session/database
summary, a recent-sample list, CSV export for the selected sensor/range, and
local database backup/restore (with an backups-folder shortcut). The chart shows
"no samples" rather than inventing a flat line when data is absent.

### 9.5 Privileged access

`IElevationService` / `WindowsElevationService` detects whether the process is
elevated and, when the user explicitly clicks **Restart as administrator**,
starts the same executable with the `runas` verb (UAC prompt). The application
manifest requests administrator rights on launch; when it is started without
elevation (for example with `RunAsInvoker`), an in-app consent prompt lets the
user continue in standard-user mode or restart elevated. `IDriverAccessService` /
`WindowsDriverAccessService` only probes whether PawnIO is installed and whether
`\\.\PawnIO` is accessible read-only; it never installs or loads a driver.
PawnIO installation is handled by the setup program (see 9.6). Elevated LHM
access was verified on 2026-12-24 on the development laptop with PawnIO
installed: CPU package/P-core/E-core temperatures, MSR clocks and CPU package
power were live (177 available readings, 0 unavailable in the smoke run).

### 9.6 Packaging and signing

`scripts/publish.ps1` publishes a self-contained single-file `win-x64` build
(version `0.1.0`), removes PDBs, copies notices, verifies and stages the official
signed `PawnIO_setup.exe` in `artifacts/third-party/`, and creates
`artifacts/DeepHardwareMonitor-win-x64.zip`. It accepts
`-SignCertificateThumbprint` to sign with `signtool.exe` when a certificate is
available; without it the build is explicitly reported as unsigned.
`installer/DeepHardwareMonitor.iss` is an Inno Setup 6 script for the published
files plus the bundled driver setup. It compiles to
`artifacts/installer/DeepHardwareMonitor-Setup-0.1.0.exe` with ISCC; the setup
requests elevation, installs the driver automatically when it is not already
present, handles restart-required exit code 3010, and launches the app with
`runascurrentuser` to avoid the non-elevated launcher error. The compiled
installer is unsigned. Silent install/uninstall was verified on the build
machine (installer exit 0; exe, `LICENSE`, `README.md` and
`THIRD-PARTY-NOTICES.md` present; uninstall exit 0; install directory and
uninstall registry entry removed); install/uninstall on a clean Windows VM
remains unverified. The project's own license is MIT (`LICENSE`); third-party
components are recorded in `THIRD-PARTY-NOTICES.md`.

### 9.7 Update checking and UI shell

`UpdateService` (`IUpdateService`) fetches a release manifest URL (configured by
`UpdateManifestUrl` in `App.axaml.cs`, overridable with
`DEEP_HARDWARE_MONITOR_UPDATE_URL`), compares versions, validates the download
URL and returns an available/up-to-date/failed result. The Settings page shows
the result and opens the download page; updates are installed manually.

The UI shell is a translucent glass navigation rail with per-page vector icons
and accent selection indicator over an ambient themed backdrop, plus original
vector hardware artwork (`HeroArtwork`, `AmbientBackdrop`). `ThemeManager` /
`ThemePalette` apply the persisted Dark/Light theme at startup and live (`Ctrl+T`
or Settings → Appearance); all views use theme resources rather than hard-coded
colors. A tray icon (restore, Mini HUD, pause/resume, exit) supports
close-to-tray and start-in-tray; keyboard shortcuts cover page switching, HUD,
pause, units, theme, refresh and HUD restore.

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

- Per-core/package CPU MSR temperatures, LHM MSR clocks and RAPL package power
  require the signed PawnIO driver and an elevated process. The setup program
  bundles and installs PawnIO automatically, and the application manifest
  requests administrator rights on launch. If the app is started without
  elevation, these MSR readings stay unavailable and the UI explains the access
  block; Windows PDH per-core effective clocks and a system-level ACPI thermal
  zone still work without a driver, but the ACPI zone is not a per-core
  temperature. CPU power counters may report 0 W and are flagged `suspect-zero`.
  Elevated MSR telemetry was verified on 2026-12-24 with the installed PawnIO
  driver (package/P-core/E-core temperatures, MSR clocks and CPU package power
  all live).
- SPD/XMP/EXPO profile decode is not implemented because it requires a trusted
  SMBus driver that this app does not install or load. Only SMBIOS facts
  (DDR4-3200, part number, configured rate) are shown; presence of XMP/EXPO is
  not claimed.
- Storage health uses Windows Storage WMI state plus `MSFT_StorageReliabilityCounter`
  values (temperature, wear, power-on hours, error and cycle counters) where the
  device, driver and permissions expose them. Raw SMART/NVMe attribute logs beyond
  those counters are unavailable through that API and are not fabricated;
  counters that are missing stay explicitly unavailable.
- History stores raw samples only; there is no aggregation, downsampling or
  cross-session analytics yet. The chart is a line view with an optional
  secondary-sensor overlay, CSV export and backup/restore, not a statistical
  analysis tool.
- WMI inventory is identification data; `AdapterRAM` can be capped (2 GB and 4 GB
  were reported for 6 GB-class GPUs) and is labelled accordingly.
- Diagnostics are rule-based and intentionally conservative; they are not a
  hardware-failure diagnosis. Thresholds are configurable settings with
  conservative defaults.
- The Inno Setup installer compiles and its silent install/uninstall passed on
  the build machine; clean-VM testing and code signing are not verified yet.
  Publish/zip and unsigned single-file execution are verified.
- Provider polling supports per-provider intervals (storage every 5 s), automatic
  recovery retries (15 s) and batched UI updates, but the monitoring loop is still
  a single shared schedule that rebuilds UI collections per refresh.
- Update checking reads a manifest URL only; no manifest is hosted yet and
  updates are not installed automatically.
- `ValueOrigin` is set per source: LHM sensors default to `Measured`, battery
  capacity/energy and the ACPI thermal zone are `FirmwareReported`, Windows PDH
  clocks are `Derived`, and Windows memory load/available are `OsReported` /
  `Derived`. Any remaining provider-specific fields should be reviewed as new
  providers are added.
- `SensorType.Level` is mapped to `%` and `Data`/`SmallData` to `GB`/`MB` based on
  LHM conventions; these mappings should get a second review whenever storage or
  battery providers change.

## 12. Next architectural steps

1. History aggregation/downsampling and persisted diagnostic notifications.
2. Evaluate a trusted SPD/SMBus driver path with explicit user consent; the
   runtime never loads an SMBus driver.
3. Extend NVMe health-log / SMART coverage where higher-privilege APIs allow it.
4. Host the release manifest URL and ship a clean-VM-tested, code-signed
   installer; add automation tests for the UI shell.
5. Optional UX additions: favorites/pinning, column customization, GB/GiB and
   MHz/GT/s unit toggles, and richer PDF report layout.
