<p align="center">
  <img src="assets/dhm-logo.png" alt="Deep Hardware Monitor logo" width="96" height="96" />
</p>

<h1 align="center">Deep Hardware Monitor</h1>

<p align="center">
  <strong>Understand your hardware, with evidence.</strong><br/>
  A local-first, read-only Windows hardware monitor built with C# / .NET 10 and Avalonia UI.
</p>

<p align="center">
  <a href="https://github.com/Fozaku/DeepHardwareMonitor/actions/workflows/ci.yml">
    <img src="https://github.com/Fozaku/DeepHardwareMonitor/actions/workflows/ci.yml/badge.svg" alt="CI status" />
  </a>
  <a href="https://github.com/Fozaku/DeepHardwareMonitor/stargazers">
    <img src="https://img.shields.io/github/stars/Fozaku/DeepHardwareMonitor?style=social" alt="GitHub stars" />
  </a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-Avalonia-1F6FEB" alt="Avalonia UI" />
  <img src="https://img.shields.io/badge/storage-SQLite-003B57?logo=sqlite&logoColor=white" alt="SQLite" />
  <img src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6?logo=windows&logoColor=white" alt="Windows 10/11 x64" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green.svg" alt="MIT License" /></a>
</p>

<p align="center">
  <a href="https://deep-hardware-monitor.vercel.app/">Website</a> ·
  <a href="https://deep-hardware-monitor.vercel.app/download">Download</a> ·
  <a href="https://deep-hardware-monitor.vercel.app/security">Security &amp; verification</a> ·
  <a href="docs/ARCHITECTURE.md">Architecture</a> ·
  <a href="docs/HARDWARE_SUPPORT.md">Hardware support</a>
</p>

![Deep Hardware Monitor website landing page](assets/website-preview.png)

<p align="center"><em>The Deep Hardware Monitor landing page — live in-app readings, provenance and a privacy-first story.</em></p>

---

## Why Deep Hardware Monitor?

Most hardware tools only solve one piece of the puzzle: identification, temperatures, sensor lists or broad system tuning. Deep Hardware Monitor brings the hardware-focused essentials together in one modern desktop app — and never invents a number to fill an empty space.

- **Evidence over appearance** — every reading carries its source, unit, timestamp and quality/availability state.
- **Read-only by design** — no fan control, overclocking, undervolting, BIOS flashing or hardware modification.
- **Local-first and private** — no account, cloud sync, ads, first-party telemetry or background updater.
- **Built for real Windows hardware** — elevated CPU MSR telemetry via the signed PawnIO driver, Windows thermal and storage reliability APIs, and an isolated hardware provider layer.
- **Useful over time** — SQLite history, trend charts, evidence-linked diagnostics and JSON/CSV/HTML/PDF reports.
- **Unavailable means unavailable** — unsupported sensors are explained or marked *Unavailable*, never zero-filled or guessed.

If Deep Hardware Monitor is useful to you, a ⭐ on GitHub helps others find it.

## Highlights

| Area | What is implemented |
| --- | --- |
| **Overview** | At-a-glance CPU, GPU and memory readouts with bars and provenance tooltips, component hero cards, provider status and diagnostic summary. |
| **Mini HUD & tray** | Compact always-on-top HUD, system tray icon with live CPU temperature/load tooltip, restore/toggle/pause/exit actions, optional close-to-tray and start-minimized behaviour. |
| **CPU Intelligence** | Specification grid, cache hierarchy, instruction sets, hybrid P-core/E-core layout, per-core temperatures, clocks, utilization, TjMax margin and session min/max. |
| **CPU access flow** | Clear administrator-access explanation, consent prompt when launched unelevated, and a **Restart as administrator** action. |
| **Mainboard & BIOS** | Manufacturer, model, chipset, BIOS/UEFI version and board-level identities exposed by the platform. |
| **Memory & SPD** | Installed memory, slots, module facts, configured data rate and DDR rate context (SPD/XMP/EXPO decoding is not implemented yet). |
| **Graphics** | GPU model, VRAM, utilization, clocks, temperature/hotspot, power, voltage and fan RPM where exposed. |
| **Storage & Battery** | NVMe/SATA/USB drive identification, temperature, battery charge/wear/voltage and Windows Storage reliability counters (wear, power-on hours, read/write errors, cycle counts) where available. |
| **Sensors Explorer** | Searchable, filterable live table with hardware/category filters, session min/max, availability badges (`Live`, `Check`, `Admin`, `Unavailable`), update time and a selected-sensor provenance inspector. |
| **Diagnostics** | Rule-based findings with evidence, severity and confidence: provider health, stale/suspect readings, memory pressure, CPU thermal availability, configurable CPU/GPU/storage thresholds, throttling risk, core-load imbalance, fan anomalies, storage health/wear/errors and memory rated-vs-configured rate mismatch. |
| **History** | Local SQLite samples with 10/30/60 s sampling, 7/14/30 day retention, trend chart, optional secondary-sensor comparison, session/database summary, recent-sample list, CSV export and database backup/restore. |
| **Reports** | Local JSON, CSV, HTML and PDF exports covering providers, devices, inventory, readings with provenance and diagnostics. |
| **Settings** | Persistent Dark/Light theme, refresh interval, history sampling/retention, temperature unit, diagnostic thresholds, pause/resume, administrator card, manual update check, tray options and shortcut reference. |

### Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+1` … `Ctrl+0` | Switch pages |
| `Ctrl+M` | Toggle Mini HUD |
| `Ctrl+P` | Pause / resume polling |
| `Ctrl+U` | Switch °C / °F |
| `Ctrl+T` | Toggle Dark / Light theme |
| `F5` | Refresh all providers |
| `Esc` | Restore the full window from Mini HUD |

## Supported hardware

| Component | Reported information |
| --- | --- |
| **CPU** | Model, architecture, cores, threads, cache, instruction sets, clocks, utilization, temperatures, power and available voltage/throttling sensors. |
| **GPU** | Model, VRAM, utilization, clocks, temperature/hotspot, power, voltage and fan RPM where exposed. |
| **RAM** | Capacity, modules, slots, SMBIOS facts, JEDEC/XMP/EXPO profiles when supported, current data rate, timings, channels and usage where available. |
| **Motherboard** | Manufacturer, model, chipset, BIOS/UEFI and exposed board sensors. |
| **Storage** | HDD/SSD/NVMe identification, temperature, SMART/NVMe health counters and activity where supported. |
| **Battery** | Charge, capacity, wear and voltage where exposed. |
| **Cooling** | CPU/GPU/system fan RPM and available pump sensors. |
| **System** | Windows and platform information relevant to hardware identification. |

Support varies by device, firmware, driver and access permissions. Five providers are wired in the current build: the read-only sensor core (CPU, GPU, motherboard and battery sensors where exposed), system memory, `windows-cpu` (live per-core effective clocks), `windows-thermal` (system thermal-zone temperature, explicitly a firmware-level system reading) and `windows-storage` (NVMe/SMART-style reliability counters). Failed providers are retried automatically and restore their devices and readings on recovery.

## Download & installation

**Windows 10/11 x64 · v0.1.0 — self-contained .NET 10 build (no separate runtime install required).**

- **Recommended:** the installer at [deep-hardware-monitor.vercel.app/download](https://deep-hardware-monitor.vercel.app/download) sets up the app, README and notices, requests elevation once and automatically installs the bundled, signed **PawnIO 2.2.0** CPU sensor driver if it is missing — no extra download or winget step.
- **Portable:** build the standalone executable/zip with `scripts\publish.ps1`. The portable build does not bundle the driver; detailed CPU MSR sensors require PawnIO and administrator access.
- If Windows requests a restart after driver installation, setup shows a notice (silent installs continue without forcing a reboot).

> **Verification:** the installer is currently **unsigned** until a code-signing certificate is supplied. Verify the published SHA-256 before running any build:
>
> | Artifact | Size | SHA-256 |
> | --- | ---: | --- |
> | `DeepHardwareMonitor-Setup-0.1.0.exe` | 40,081,714 B | `A211C4EC8004D2EC6E7F1BD4897ECC3E12FEF7EF76992BF30AEF3537171D9FF2` |
> | `DeepHardwareMonitor.exe` | 112,965,680 B | `2ADBDF5BA0362B56F3695874DD20C1C9D917C0802B571FB29428CAC001D0A1DA` |
> | `DeepHardwareMonitor-win-x64.zip` | 47,752,838 B | `84A783B0A112546F170B7E585344A328EEF25D3B02167BFA89DF319DCA3DFD09` |

### Build and run from source

Requirements: Windows 10/11 x64 and the [.NET 10 SDK](https://dotnet.microsoft.com/download). The repository pins 10.0.405 in `global.json`, with roll-forward to the latest feature band.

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

CI (`.github/workflows/ci.yml`) runs a Release restore, build and test on `windows-latest`; the real-hardware test skips itself unless the environment variable above is set.

### Package the release

Create a self-contained single-file `win-x64` build and zip:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

Outputs go to `artifacts\publish\DeepHardwareMonitor.exe` and `artifacts\DeepHardwareMonitor-win-x64.zip` (app version `0.1.0`). The script downloads the official signed PawnIO setup into `artifacts\third-party\` and verifies its SHA-256.

To sign, supply a certificate thumbprint from the Windows certificate store (`signtool.exe` from the Windows SDK is required):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -SignCertificateThumbprint <thumbprint>
```

The Inno Setup script is at `installer\DeepHardwareMonitor.iss`. Compile it with Inno Setup 6+ after publishing:

```powershell
iscc installer\DeepHardwareMonitor.iss
```

## Privacy & security

Deep Hardware Monitor is local-first and read-only:

- **No ads, bundleware, miners or first-party telemetry/analytics SDK.** No account system, cloud sync or background updater.
- **No automatic hardware-report uploads, file collection or keyboard/credential access.**
- **Local data only.** Settings, SQLite history and exported reports stay on your PC under `%LOCALAPPDATA%\DeepHardwareMonitor` (reports are written only to the location you choose). Exported reports contain hardware identifiers, so share them deliberately; serial numbers and computer names are excluded by design.
- **Manual updates only.** The optional **Check for updates** action contacts the configured release-manifest URL only when you click it; the app never downloads or installs updates automatically and makes no other network requests.
- **Elevation is explained.** Administrator access is requested only because CPU MSR telemetry requires it. Unavailable CPU temperatures, clocks or power are explained in the CPU banner.
- **Signed sensor driver.** The installer bundles the official signed `PawnIO_setup.exe` and verifies its SHA-256 during publishing. The build script and notices are in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).
- **Read-only scope.** The app does not change clocks, voltages, fan curves, power limits, RAM timings or firmware.

Security details and verification guidance are on the [Security page](https://deep-hardware-monitor.vercel.app/security).

## Architecture at a glance

```mermaid
flowchart TD
    HW["PC Hardware"] --> P["Hardware Providers"]
    P --> LHM["LibreHardwareMonitor Adapter"]
    P --> WIN["Windows APIs (CPU / Thermal / Storage)"]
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

Deep Hardware Monitor uses a modular-monolith architecture: one desktop app with clear internal module boundaries. Provider-specific types stay out of the UI and core domain, and readings preserve source, unit, timestamp and quality metadata end to end.

## Project status

**Implemented in v0.1.0:** working multi-page desktop shell with Dark/Light themes, live providers, Mini HUD, system tray, sensors explorer, diagnostics, SQLite history, reports, installer and signed-driver bundling. The solution builds cleanly and the test suite covers the engine, Windows providers, persistence and hardware integration hooks.

**Not implemented yet / known limitations:**

- SPD/XMP/EXPO profile decoding (no SMBus driver is bundled or loaded at runtime; the UI reports it as unavailable and shows available SMBIOS facts).
- Full SMART/NVMe attribute logs beyond the reliability counters exposed by Windows Storage.
- The update checker requires a hosted release manifest; it cannot install updates by itself.
- The exe, zip and installer remain unsigned until a code-signing certificate is supplied.
- The installer has been verified with silent install/uninstall on the build machine; installation on a clean Windows VM is still pending.

See [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) for the detailed design and next architectural steps, and [`docs/HARDWARE_SUPPORT.md`](docs/HARDWARE_SUPPORT.md) for tested hardware and sensor availability.

## Documentation

- [`PLAN.md`](PLAN.md) — complete project specification, module scope, boundaries, comparisons, architecture, security, testing, phases and agent instructions.
- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — implemented architecture, data flow, normalization rules and known limitations.
- [`docs/HARDWARE_SUPPORT.md`](docs/HARDWARE_SUPPORT.md) — hardware actually tested, detected devices, available/unavailable sensors and open questions.
- [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) — dependency and license register.


## Contributing

Contributions, bug reports and hardware test results are welcome. Before opening a PR:

- Keep provider-specific types out of the UI and core domain.
- Never invent or mock hardware readings in production paths; label demo data clearly if used in UI development.
- Preserve source, unit, timestamp and quality metadata.
- Add tests with each meaningful feature and keep the app buildable at every milestone.
- Do not add hardware-control features without an explicit scope change.
- Document unsupported hardware and known limitations honestly.

## License

Deep Hardware Monitor's own source code, documentation and artwork are released under the **MIT License** (see [`LICENSE`](LICENSE)). Third-party components have their own licenses and notices, recorded in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md); the bundled PawnIO setup program is distributed under its own terms. LibreHardwareMonitor is licensed under MPL-2.0; comply with its file-level source-disclosure and notice requirements when modifying or redistributing its source files.

---

<p align="center"><strong>Deep Hardware Monitor — understand your hardware, with evidence.</strong></p>
