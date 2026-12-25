# Deep Hardware Monitor Product Plan

## Purpose

Deep Hardware Monitor is a read-first Windows desktop application for hardware
identification, live monitoring, diagnostics and local history. It brings the
core hardware-inspection workflows together in one consistent interface without
modifying clocks, voltages, fan curves, power limits or firmware.

## Product goals

1. Identify installed components clearly and accurately.
2. Show live temperatures, clocks, loads, power and memory usage with source and
   freshness metadata.
3. Explain unavailable values instead of showing invented numbers.
4. Provide practical diagnostics backed by evidence.
5. Keep history and exports local and user-controlled.
6. Remain usable without cloud services, accounts or telemetry.

## Feature scope

### Overview

- Quick-readout tiles for CPU/GPU temperature, load, clock and power, plus
  memory and VRAM.
- Component summary cards, provider health and diagnostic summary.
- Optional compact always-on-top Mini HUD mode.

### CPU

- Processor specification, cache hierarchy, instruction-set flags and hybrid
  core topology.
- Per-core temperature, load, clock, utilization and session statistics.
- Administrator access guidance when detailed sensors are unavailable.

### Memory

- Physical and commit memory usage.
- Module inventory from firmware-reported facts.
- SPD profile status and clear explanation when privileged access is required.
- Read-only assessment of the configured memory rate.

### Graphics, storage and battery

- GPU identification, temperatures, VRAM, clocks, power and engine loads.
- Drive identification and storage health state.
- Battery charge, capacity and wear where exposed by Windows.

### Sensors

- Searchable, filterable table of every reading.
- Session minimum, maximum and valid sample count.
- Quality badges such as `Live`, `Check`, `Admin` and `Unavailable`.
- Provenance inspector with provider, native identifier, origin and timestamp.

### Diagnostics

- Independent rules producing severity, confidence, evidence and optional
  recommendations.
- Covers provider health, stale data, suspect-zero readings, memory pressure
  and unavailable CPU temperature telemetry.
- Thresholds are configurable and evidence-based, not assumed without data.

### History

- Local SQLite storage with configurable sampling interval and retention.
- Sensor selector, time range, summary statistics and trend chart.
- Only available, finite readings are stored; gaps are preserved.

### Reports

- Local JSON, CSV, HTML and PDF exports.
- Includes providers, devices, inventory sections, readings with provenance,
  and diagnostics.

### Settings

- Refresh interval, history sampling and retention.
- Celsius/Fahrenheit display.
- Pause/resume and administrator access controls.

## Architecture constraints

- Keep provider-specific types isolated from Core, Engine and UI.
- Every reading includes provider, native sensor identifier, unit, timestamp,
  availability, quality and value origin.
- Missing, non-finite or stale values never become zero.
- Provider failures are isolated; one failing provider must not stop others.
- UI updates happen on the UI thread; hardware work runs off the UI thread.
- The application runtime never installs or loads kernel drivers itself; the
  setup program installs the bundled signed CPU sensor driver during setup.
- Report exports and history remain local unless the user exports them.

## Solution structure

| Project | Responsibility |
| --- | --- |
| `HardwareMonitor.Core` | Domain models and contracts |
| `HardwareMonitor.Engine` | Monitoring, normalization, diagnostics, reporting, settings |
| `HardwareMonitor.Providers/LibreHardwareMonitor` | Isolated sensor-core adapter |
| `HardwareMonitor.Providers/Windows` | Windows memory, CPU, thermal and inventory providers |
| `HardwareMonitor.Persistence` | SQLite history |
| `HardwareMonitor.UI` | Avalonia interface and view models |
| `HardwareMonitor.App` | Composition root and desktop host |

## Roadmap

1. **Foundation** — solution setup, domain contracts, provider lifecycle.
2. **Inventory** — CPU, GPU, memory, motherboard, storage and battery discovery.
3. **Live monitoring** — sensor engine, component pages, sensors explorer.
4. **Storage and memory intelligence** — health states and memory facts.
5. **Diagnostics** — evidence-based findings and recommendations.
6. **History** — SQLite storage, retention and charts.
7. **Reports and packaging** — exports, installer and signing.
8. **Quality** — broader hardware testing, accessibility and automation.

## Quality rules

- Add tests for normalization, mapping, diagnostics, persistence and reports.
- Keep real-hardware tests opt-in so CI is deterministic.
- Preserve unsupported hardware and unavailable readings honestly.
- Do not claim capabilities that require unavailable drivers or permissions.
- Keep Release builds warning-free.
- Update documentation when behavior, layout or hardware support changes.

## Release checklist

- [x] Release build succeeds with zero warnings.
- [x] Full test suite passes.
- [x] Opt-in real-hardware smoke test passes (including elevated CPU MSR run).
- [x] Publish script creates executable and zip.
- [x] UI and report exports are verified on real hardware.
- [x] Dependency and license notices are reviewed (project licensed MIT).
- [ ] Installer clean-VM verification and code signing (require a VM/certificate).
