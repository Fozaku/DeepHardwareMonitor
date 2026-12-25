# Deep Hardware Monitor

**Professional Hardware Intelligence Platform for Windows**

> **Branding:** Deep Hardware Monitor. Internal project, namespace, and file names may still use `HardwareMonitor`; third-party components remain credited in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).

Deep Hardware Monitor is a planned Windows desktop application for
identifying, monitoring and understanding PC hardware. It aims to
combine detailed hardware information, real-time sensor readings, memory
configuration analysis, storage health, diagnostics and historical
analytics in one modern, local-first application.

> **Project status:** Early development --- multi-page shell, live
> monitoring, hardware inventory, storage health, session/persistent history,
> diagnostics, reports (JSON/CSV/PDF), settings, opt-in elevation and packaging
> are implemented\
> **Product name:** Deep Hardware Monitor\
> **Initial platform:** Windows 11 x64, with Windows 10 compatibility
> where supported\
> **Technology direction:** C# · .NET 10 LTS · Avalonia UI · SQLite

------------------------------------------------------------------------

## Vision

Most hardware tools focus on one part of the problem: hardware
identification, CPU temperatures, extensive sensor lists or broad PC
management. Deep Hardware Monitor aims to bring the important
hardware-focused capabilities together.

It should answer:

-   What components are installed in my PC?
-   What are their actual specifications?
-   What are their current temperatures, clocks, utilization, power and
    fan speeds?
-   What RAM modules and memory profiles are installed?
-   How does the current memory configuration compare with the available
    profiles?
-   Are there thermal, storage or other hardware warnings?
-   How has the hardware behaved over time?
-   What evidence supports a diagnostic result?

**Accuracy comes before appearance.** Every value should be traceable to
a source, have a clear unit and timestamp, and be marked unavailable
when it cannot be read.

## What it will monitor

  -----------------------------------------------------------------------
  Component                           Planned information
  ----------------------------------- -----------------------------------
  CPU                                 Model, architecture, cores,
                                      threads, cache, clocks,
                                      utilization, temperatures, power
                                      and available voltage/throttling
                                      sensors

  GPU                                 Model, VRAM, utilization, clocks,
                                      temperature/hotspot, power, voltage
                                      and fan RPM where exposed

  RAM                                 Capacity, modules, SPD,
                                      JEDEC/XMP/EXPO profiles, current
                                      data rate, timings, channels and
                                      usage where available

  Motherboard                         Manufacturer, model, chipset,
                                      BIOS/UEFI and exposed board sensors

  Storage                             HDD/SSD/NVMe identification,
                                      temperature, SMART/NVMe health and
                                      activity where supported

  Battery                             Charge, capacity, wear and voltage
                                      where exposed

  Cooling                             CPU/GPU/system fan RPM and
                                      available pump sensors

  System                              Windows and platform information
                                      relevant to hardware identification
  -----------------------------------------------------------------------

Hardware and sensor support varies by device, firmware, driver and
access permissions. Unsupported values will be shown as unavailable
rather than fabricated.

## Main modules

1.  **Hardware Overview** --- a summary of installed components and
    important live readings.
2.  **CPU Intelligence** --- detailed processor identification, per-core
    monitoring, clocks, power and thermal status.
3.  **GPU Intelligence** --- graphics identification, utilization, VRAM,
    clocks, temperature and power.
4.  **RAM Intelligence** --- module/SPD details, memory profiles,
    operating configuration and a read-only configuration advisor.
5.  **Motherboard & BIOS** --- board, chipset and firmware information.
6.  **Storage Intelligence** --- drive details, SMART/NVMe health and
    activity.
7.  **Power Intelligence** --- exposed CPU/GPU power, voltage and
    battery readings.
8.  **Cooling & Fan Monitoring** --- available fan and pump RPM
    readings.
9.  **Sensors Explorer** --- searchable, filterable sensor list with
    source and freshness.
10. **Hardware Diagnostics** --- evidence-based thermal, memory, storage
    and sensor warnings.
11. **Historical Analytics** --- local history, charts, comparisons and
    summaries.
12. **Hardware Reports** --- HTML, PDF, CSV and JSON exports.

See [`PLAN.md`](PLAN.md) for the complete feature scope, technical
requirements, development phases, testing strategy and coding-agent
instructions.

## RAM speed: an example of the intended intelligence

Suppose a memory module advertises an XMP profile of DDR4-3200, but the
computer currently operates at DDR4-2400.

Deep Hardware Monitor should: - Read module SPD/profile information when
accessible. - Read the current operating memory data rate from a
reliable source when available. - Distinguish physical memory clock
(MHz) from DDR effective transfer rate (MT/s). - Compare the profile
with CPU and motherboard capabilities where reliable data exists. -
Explain possible reasons for the difference. - Clearly state what
information is unavailable.

It will **not** enable XMP/EXPO, change RAM frequency, timings or
voltage. Those settings are firmware/hardware-control concerns and are
outside this project's scope.

## Project boundary

Deep Hardware Monitor is a **read-first monitoring and diagnostics
application**.

### In scope

-   Hardware identification.
-   Live monitoring.
-   Sensor exploration.
-   Memory/SPD analysis.
-   Storage health.
-   Hardware diagnostics.
-   Historical analytics.
-   Reports and exports.

### Out of scope

-   Fan control and custom fan curves.
-   CPU/GPU overclocking or undervolting.
-   Changing power limits.
-   Changing RAM frequency, timings or voltage.
-   Enabling XMP/EXPO from Windows.
-   BIOS modification or flashing.
-   Windows debloating or general PC optimization.
-   Gaming optimization and game overlays.
-   Phone control or unrelated PC utilities.

A separate future Hardware Control Center may explore supported hardware
controls. It is not part of this repository's current product scope.

## Reference projects

These projects inform the product direction. Deep Hardware Monitor is not
intended to be a direct clone.

-   [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
    --- hardware sensor library and monitoring foundation. Initially
    considered as an isolated sensor provider.
-   [CPU-Z](https://www.cpuid.com/softwares/cpu-z.html) --- reference
    for CPU, motherboard and memory identification.
-   [Core Temp](https://www.alcpu.com/CoreTemp/) --- reference for
    focused CPU temperature monitoring.
-   [HWiNFO](https://www.hwinfo.com/) --- reference for broad hardware
    inventory and sensor coverage.
-   [NEXUS Monitor](https://github.com/ardersatos/nexus-monitor) ---
    reference for a broader PC management suite; our scope intentionally
    remains hardware-focused.

Our intended differentiators are a unified experience, source-aware
data, dedicated RAM configuration analysis, searchable sensor
exploration, local history and evidence-linked diagnostics.

## Technology direction

  Area                      Planned technology
  ------------------------- -----------------------------------------------------------
  Language                  C#
  Runtime                   .NET 10 LTS
  Desktop UI                Avalonia UI
  Initial sensor provider   LibreHardwareMonitor adapter
  Additional sources        Windows APIs and specialized hardware providers
  Local database            SQLite
  Charts                    LiveCharts2 or a verified Avalonia-compatible alternative
  Testing                   xUnit
  Source control            Git and GitHub

Exact package versions and compatibility must be verified during
implementation. The architecture will isolate hardware providers so the
UI and core engine do not depend on a single sensor library.

## Architecture at a glance

``` mermaid
flowchart TD
    HW["PC Hardware"] --> P["Hardware Providers"]
    P --> LHM["LHM Adapter"]
    P --> WIN["Windows APIs"]
    P --> SPEC["CPU / GPU / Memory / Storage Providers"]

    LHM --> HAL["Hardware Abstraction Layer"]
    WIN --> HAL
    SPEC --> HAL

    HAL --> N["Normalization and Validation"]
    N --> E["Monitoring Engine"]

    E --> UI["Avalonia Desktop UI"]
    E --> D["Diagnostics Engine"]
    E --> H["History Queue"]
    H --> DB["SQLite"]
    D --> UI
```

The first release will use a modular-monolith architecture: one desktop
app with clear internal module boundaries, not a collection of
unnecessary microservices.

## Development roadmap

The initial planning target is approximately 16 weeks. Actual timing
depends on hardware access, provider limitations and compatibility
testing.

  -----------------------------------------------------------------------
  Phase                   Focus                   Main outcome
  ----------------------- ----------------------- -----------------------
  0                       Research and setup      Solution, architecture,
                                                  dependency and hardware
                                                  test plan

  1                       Core and first provider Real hardware discovery
                                                  and initial sensor
                                                  readings

  2                       Hardware identification CPU, GPU, RAM,
                                                  motherboard, storage
                                                  and battery inventory

  3                       Live monitoring         Sensor engine,
                                                  component pages and
                                                  Sensors Explorer

  4                       RAM and storage         SPD/profile analysis
                          intelligence            and drive health

  5                       Diagnostics             Evidence-based hardware
                                                  warnings

  6                       History                 SQLite, retention and
                                                  historical charts

  7                       UI and reports          Polished pages,
                                                  settings and exports

  8                       Compatibility and       Hardware testing,
                          release                 security review and
                                                  installer
  -----------------------------------------------------------------------

### First milestone

Do not build every screen first. The first working vertical slice
should:

1.  Build the .NET/Avalonia application.
2.  Discover hardware through a provider interface.
3.  Integrate LibreHardwareMonitor behind an adapter.
4.  Read a small set of real sensor values.
5.  Display hardware names, sensor values, units and provider status.
6.  Handle unavailable sensors without crashing.
7.  Include tests for normalization and missing values.
8.  Run on a real Windows machine and record the results.

## Repository documentation

-   [`PLAN.md`](PLAN.md) --- complete project specification, 12
    modules, boundaries, comparisons, architecture, security, testing,
    phases and agent instructions.
-   [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) --- implemented
    architecture, data flow, normalization rules and known limitations.
-   [`docs/HARDWARE_SUPPORT.md`](docs/HARDWARE_SUPPORT.md) --- hardware
    actually tested, detected devices, available/unavailable sensors and
    open questions.
-   [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) --- dependency
    and license register.

## Build and run

Requirements: Windows 10/11 x64 and the .NET 10 SDK (the repository pins
10.0.405 in `global.json`, with roll-forward to the latest feature band).

```powershell
dotnet restore HardwareMonitor.sln
dotnet build HardwareMonitor.sln
dotnet test HardwareMonitor.sln
dotnet run --project src/HardwareMonitor.App
```

The real-hardware smoke test is opt-in so CI stays deterministic:

```powershell
$env:HARDWARE_MONITOR_RUN_HARDWARE_TESTS = "1"
dotnet test tests/HardwareMonitor.Hardware.Tests/HardwareMonitor.Hardware.Tests.csproj
```

CI (`.github/workflows/ci.yml`) performs a Release restore, build and test
on `windows-latest`. The real-hardware test skips itself unless the
environment variable above is set.

## Packaging and signing

Create a self-contained single-file win-x64 build and zip:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

Outputs go to `artifacts\publish\DeepHardwareMonitor.exe` and
`artifacts\DeepHardwareMonitor-win-x64.zip`. The app version is `0.1.0`.

To sign, supply a certificate thumbprint from the Windows certificate store
(`signtool.exe` from the Windows SDK is required):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -SignCertificateThumbprint <thumbprint>
```

An Inno Setup script is provided at `installer\DeepHardwareMonitor.iss`. The
publish script downloads the official signed CPU sensor driver setup into
`artifacts\third-party\` and verifies its SHA-256; the installer bundles it and
installs it automatically during setup (no extra download, toggle or winget
step for the user). Compile the installer with Inno Setup 6+ after publishing:

```powershell
iscc installer\DeepHardwareMonitor.iss
```

The installer also requests elevation so detailed CPU sensors are ready after a
single setup. If Windows requests a restart after driver installation, setup shows a notice (silent installs continue without forcing a reboot). The standalone
zip/exe distribution does not include the driver; use the installer for the
complete out-of-the-box sensor experience. The installer is compiled from the
script above into `artifacts/installer/DeepHardwareMonitor-Setup-0.1.0.exe`.
The exe, zip and installer remain unsigned until a code-signing certificate is
supplied. Silent install/uninstall of the compiled installer was verified on the
build machine (files, license and notices laid down; clean uninstall with no
registry leftovers), while installation on a clean Windows VM is still pending.

## Build status

The application has a working professional multi-page shell (CPU-Z-inspired but
distinct), a persisted **Dark / Light appearance switch** (`Ctrl+T` or
Settings → Appearance), a translucent glass navigation rail with icon glyphs
and selected/hover states, an ambient backdrop and original vector hardware
artwork, and real data end to end:

-   **Overview** - "At a glance" afterburner-style quick readouts (CPU/GPU
    temperature, load, clock, power, memory and VRAM with bars and hover
    provenance), component hero cards, provider status and diagnostic summary.
    A **Mini HUD** mode collapses the window to a compact, always-on-top panel
    with just the essential readings. A **system tray** icon restores the
    window, toggles the Mini HUD, pauses polling or exits, with optional
    close-to-tray and start-in-tray behaviour and a live CPU-temperature/load
    tooltip.
-   **CPU** - specification grid, cache hierarchy, instruction sets,
    per-core live monitor (P-core / E-core badges, threads, temperature,
    TjMax margin, session min/max, effective clock and utilization),
    administrator-access explanation banner and restart-as-administrator action.
-   **Mainboard / Memory & SPD / Graphics / Storage & Battery** - read-only
    hardware identification and component telemetry, including memory slots and
    DDR rate, GPU temperatures/hotspot/VRAM/loads, NVMe health and battery wear.
-   **Storage health provider** - Windows Storage reliability counters where the
    device and permissions expose them: drive temperature, wear, power-on hours,
    total/uncorrected read/write errors and start/stop or load/unload cycles.
    Unavailable counters stay explicitly explained rather than zero-filled.
-   **Sensors** - searchable, filterable live table with hardware filter, device
    category, session min/max, availability badge (`Live`, `Check`, `Admin`,
    `Unavailable`), update time, row tooltips and a selected-sensor provenance
    inspector.
-   **Diagnostics** - rule-based findings with evidence, severity and
    confidence: provider health, stale/suspect readings, memory pressure, CPU
    thermal availability, configurable CPU/GPU/storage temperature thresholds,
    CPU throttling risk, core-load imbalance, fan anomalies, storage
    health/wear/error counters, storage inventory warnings and memory
    rated-vs-configured rate mismatch. Thresholds are configurable in Settings
    and remain evidence-based, not a hardware-failure diagnosis.
-   **History** - local SQLite samples with configurable 10/30/60 s sampling,
    7/14/30 day retention, a trend chart, optional secondary-sensor comparison
    overlay (shared or normalized scale), session/database summary, recent-sample
    list, CSV export for the selected sensor/range, and local database
    backup/restore.
-   **Reports** - local JSON, CSV, HTML and PDF export of providers, devices,
    inventory, every reading with provenance, and diagnostics.
-   **Settings** - persistent appearance theme (Dark/Light), refresh interval,
    history sampling/retention, temperature unit, diagnostic thresholds,
    pause/resume, administrator access card with restart-as-administrator, update
    check, tray options and shortcut hints; no telemetry.

Failed providers are retried automatically (15 s default) and restore their
devices and readings on recovery; providers can have their own polling cadence
(storage health is polled every 5 s); UI updates are batched. An **update
checker** reads a configurable release manifest when `UpdateManifestUrl` in
`src/HardwareMonitor.App/App.axaml.cs` is set (or the
`DEEP_HARDWARE_MONITOR_UPDATE_URL` environment variable is set) and links to the
official download page; it does not install updates automatically.

Keyboard shortcuts: `Ctrl+1`–`Ctrl+0` switch pages, `Ctrl+M` toggles the Mini
HUD, `Ctrl+P` pauses/resumes polling, `Ctrl+U` switches °C/°F, `Ctrl+T` toggles
the light/dark theme, `F5` refreshes all providers and `Esc` restores the full
window from the Mini HUD.

The app requests administrator rights on launch (Windows UAC asks for
approval) and shows a consent prompt when started without them. Five live
providers are wired: the read-only sensor core (CPU, GPU, motherboard and
battery sensors where exposed), a system memory provider (physical and commit
memory), `windows-cpu` (live per-core effective clocks), `windows-thermal`
(system thermal-zone temperature, explicitly a firmware-level system reading
rather than a per-core die reading) and `windows-storage` (NVMe/SMART-style
reliability counters). A zero CPU power value is kept but flagged `Check`
rather than presented as reliable. Unavailable CPU temperatures/clocks/power are
explained in the CPU banner, with a **Restart as administrator** action.

Not implemented yet: SPD/XMP/EXPO profile decoding (no SMBus driver is bundled
or loaded at runtime; the UI reports it as unavailable and shows only SMBIOS
facts) and full SMART/NVMe attribute logs beyond the reliability counters Windows
Storage exposes (those counters may be unavailable without elevation or device
support). Elevated CPU MSR telemetry was verified on 2026-12-24 on the development
laptop with PawnIO installed: CPU package and P-core/E-core temperatures, MSR
clocks and CPU package power were live. CPU power counters that read zero remain
flagged `Check`. The exe, zip and installer remain unsigned (a code-signing
certificate is required), and the installer still needs an install/uninstall test
on a clean Windows VM; the update checker requires a hosted manifest and cannot
install updates by itself. See
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md#12-next-architectural-steps).

## Privacy

The intended design is local-first: - No account or cloud service
required. - No telemetry by default. - No automatic hardware-report
uploads. - Hardware history stored locally. - User-controlled export and
history deletion. - Potentially identifying fields such as serial
numbers should be handled carefully.

## Licensing

Deep Hardware Monitor's own source code, documentation and artwork are released
under the **MIT License** (see [`LICENSE`](LICENSE)). Third-party components have
their own licenses and notices, recorded in
[`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md); the bundled PawnIO setup
program is distributed under its own terms.

LibreHardwareMonitor is licensed under MPL-2.0. If its source files are
modified or redistributed, comply with the applicable file-level
source-disclosure and notice requirements. Review all dependency and
driver licenses before shipping.

## Contribution and development rules

-   Keep provider-specific types out of the UI and core domain.
-   Do not invent or mock hardware readings in production paths.
-   Clearly label demo data if used in UI development.
-   Preserve source, unit, timestamp and quality metadata.
-   Add tests with each meaningful feature.
-   Keep the app buildable at every milestone.
-   Do not add hardware-control features to this project without an
    explicit scope change.
-   Document unsupported hardware and known limitations honestly.

See `PLAN.md` for the detailed coding-agent operating
instructions and Definition of Done.

------------------------------------------------------------------------

**Deep Hardware Monitor --- understand your hardware, with evidence.**
