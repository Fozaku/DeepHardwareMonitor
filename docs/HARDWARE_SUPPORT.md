# Hardware Support

This document records hardware actually tested with the application. It is a
record of observations, not a compatibility promise. Sensor availability depends
on model, firmware, driver, Windows build and access permissions.

## Update 2026-12-24 - elevated run (CPU MSR telemetry verified)

| Field | Value |
| --- | --- |
| Test date | 2026-12-24 |
| Elevated | Yes (approved UAC; PawnIO 2.2.0 installed) |
| Providers | `deep-hardware-monitor` 0.9.6; `windows-memory`; `windows-cpu`; `windows-thermal` |
| Provider states | All `Ready`; sensor core reported "full CPU sensor access" |
| Readings | 177 available, 0 unavailable |

Live elevated CPU telemetry on the same i5-13420H laptop:

- **Temperatures**: CPU Package 58 °C, P-Core #1..#4 51–53 °C, E-Core #1..#4
  55 °C, plus Distance to TjMax.
- **LHM MSR clocks**: P-Core 1305–2009 MHz, E-Core 1205–1707 MHz.
- **Power**: CPU Package 9.127 W, CPU Cores 3.064 W, CPU Platform 32.917 W;
  CPU Memory still reports 0 W and remains flagged `suspect-zero`.
- **Storage**: the elevated hardware smoke test's inventory section still reports
  NVMe health; raw `MSFT_StorageReliabilityCounter` queries remain unavailable to
  standard users (`Access to a CIM resource was not available`).

The opt-in real-hardware smoke test (`HARDWARE_MONITOR_RUN_HARDWARE_TESTS=1`)
passed elevated and wrote `docs/local/hardware-run.txt`; full output is in
`docs/local/elevated-hardware-test.log`.

## Update 2026-12-19 - same laptop, telemetry and UI pass

| Field | Value |
| --- | --- |
| Test date | 2026-12-19 |
| Elevated | No |
| Providers | Deep Hardware Monitor sensor core (LibreHardwareMonitorLib 0.9.6); windows-memory 1.0.0; windows-cpu 1.0.0; windows-thermal 1.0.0 |
| Provider states | All four `Ready` |
| Devices / readings | 9 sensor-core+inventory devices plus `windows-thermal:zones`; 128 readings, 101 available, 27 unavailable, 4 `suspect-zero` |

Newly live without elevation since the 2026-12-17 run:

- **Per-core effective clocks** (`P-Core #1..#4`, `E-Core #1..#4`, `CPU Average
  Clock`) via Windows PDH `Processor Information` (`windows-cpu`).
- **ACPI thermal zone** (`ACPI Thermal Zone`, one zone `\_tz.tz0`, about 58 C in
  the snapshot) via Windows PDH `Thermal Zone Information` (`windows-thermal`).
  This is a firmware/OS-reported system zone tagged `FirmwareReported`; it is
  shown separately and is **not** a per-core CPU die temperature.
- **Intel UHD Graphics** clock/voltage/shared-memory/3D load and **Battery**
  telemetry (charge, remaining/designed/full-charged capacity, wear, voltage,
  current, rate).
- **Windows memory** total/available/used, load and commit via `GlobalMemoryStatusEx`.

Remaining unavailable (27 readings) are all LibreHardwareMonitor CPU MSR sensors.
The user installed PawnIO 2.2.0.0 on 2026-12-19; its device is present and
healthy (`ROOT\PAWNIO\0000`, service `PawnIO`), but a standard-user process still
receives `ERROR_ACCESS_DENIED` (5) when opening `\\.\PawnIO` for read access.
PawnIO's CPU MSR interface therefore requires an elevated process.

| Area | Count | Reason | Resolution path |
| --- | --- | --- | --- |
| CPU temperatures: `CPU Package`, `Core Max`, `Core Average`, `P/E-Core #1..#4`, `Distance to TjMax` | 19 | PawnIO 2.2.0.0 is installed, but its CPU MSR device is ACL-restricted to administrators; standard-user access returns error 5 | User-initiated **Restart as administrator** (UAC) from the CPU banner or Settings, then **Re-check**; not automated here. The app now shows `PawnIO · ADMIN NEEDED` and explains the access block instead of claiming the driver is active |
| LHM CPU clocks (`P-Core #1..#4`, `E-Core #1..#4`) | 8 | Same MSR device-access limitation | Live Windows PDH clocks cover these under the `Windows Telemetry` CPU device; LHM clocks would appear after elevated re-check |

Branding note: the application chrome, provider cards, provenance labels,
diagnostics and exported reports now present **Deep Hardware Monitor**. The
sensor-core provider ID is `deep-hardware-monitor`; legacy
`librehardwaremonitor` rows are mapped to the same display label. The
LibreHardwareMonitorLib dependency stays credited in `THIRD-PARTY-NOTICES.md`.

- 4 available CPU power sensors report `0 W`; they are kept as `suspect-zero`
  (`Check` badge, diagnostic finding) and are not treated as reliable values.
- Storage: `windows-inventory` reports NVMe health `Healthy`/`OK`, bus `NVMe`,
  firmware `K.3.6.01` via Windows Storage WMI. `Get-StorageReliabilityCounter` /
  `MSFT_StorageReliabilityCounter` returned "Access to a CIM resource was not
  available" without elevation, so SMART/NVMe temperature, wear and power-on
  hours remain unavailable and are not fabricated.
- Battery WMI `BatteryStaticData` failed (`Generic failure`); LHM's
  firmware-reported Designed Capacity and Fully-Charged Capacity provide the
  wear/charge values instead.
- SPD/XMP/EXPO decoding remains unimplemented (requires a trusted SMBus driver;
  policy forbids silent installation).

## Test environment 1 - developer laptop

| Field | Value |
| --- | --- |
| Test date | 2026-12-17 |
| OS | Windows 11 Home Single Language 10.0.26200 (build 26200) |
| System | Acer ALG AL15G-53 (laptop) |
| CPU | 13th Gen Intel Core i5-13420H, 8 cores / 12 threads (4 P-cores + 4 E-cores) |
| Discrete GPU | NVIDIA GeForce RTX 3050 6GB Laptop GPU, driver 32.0.16.1074 (2026-07-02) |
| Integrated GPU | Intel UHD Graphics, driver 32.0.101.7092 (2026-09-03) |
| Memory | 16 GB module at 3200 MT/s configured, slot `Controller0-ChannelA-DIMM0` (single populated slot) |
| Storage | BIWIN AP823 CE980TB8900-512G, NVMe SSD, 477 GB |
| Battery | `BAT_1`, designed 52 514 mWh, fully charged 50 373 mWh |
| Elevated | No |
| Providers | LibreHardwareMonitorLib 0.9.6; windows-memory 1.0.0; windows-inventory 1.0.0 |
| App | v0.1 prototype, .NET SDK 10.0.405, runtime 10.0.9 |

WMI/SMBIOS identifies the module as **DDR4-3200** (`SMBIOSMemoryType` 26),
16 GB, part number `B44ASAG53222B-HC05`, manufacturer code `0x0CAB`. XMP/EXPO
profiles and JEDEC timings are still not decoded, so capability beyond the
configured 3200 MT/s is unconfirmed.

## Result summary

- Provider states: `Ready` for `deep-hardware-monitor`, `windows-memory`, and
  `windows-cpu` (`windows-inventory` 1.0.0 ready on demand).
- 9 devices discovered, 127 readings, 100 available, 27 unavailable (up from
  56/96 after fixing `hardware.Update()` in LHM and adding `WindowsCpuProvider`).
- Newly live without elevation: per-core CPU clocks (`P-Core #1..#4`, `E-Core #1..#4`,
  `CPU Average Clock` via Windows PDH), LHM `/ram` and `/vram` metrics, Intel
  UHD Graphics core clock/voltage/D3D shared memory/3D load, and full Battery
  telemetry (remaining capacity, charge %, voltage, current, charge/discharge rate).
- 4 of the available readings are CPU power sensors reporting `0 W`; they are
  flagged as `suspect-zero` (`Check` in the UI), not presented as reliable.
- Remaining 27 unavailable sensors are CPU MSR temperatures (`P-Core #1..#4`,
  `E-Core #1..#4`, `CPU Package`, `Distance to TjMax`) and LHM MSR CPU clocks,
  because LHM 0.9.6 requires the optional signed `PawnIO` driver (`namazso.PawnIO`)
  for CPU MSR reads.
- All readings unique by application `SensorId`.
- No crash on any unavailable sensor; unavailable values display with the reason
  and are never replaced by `0`.

### Devices discovered

| Category | Device | Provider id |
| --- | --- | --- |
| Motherboard | Acer ALG AL15G-53 | `deep-hardware-monitor:/motherboard` |
| CPU | 13th Gen Intel Core i5-13420H | `deep-hardware-monitor:/intelcpu/0` |
| Memory | Virtual Memory | `deep-hardware-monitor:/vram` |
| Memory | Total Memory | `deep-hardware-monitor:/ram` |
| GPU | NVIDIA GeForce RTX 3050 6GB Laptop GPU | `deep-hardware-monitor:/gpu-nvidia/0` |
| GPU | Intel UHD Graphics | `deep-hardware-monitor:/gpu-intel-integrated/...` |
| Battery | BAT | `deep-hardware-monitor:/battery/BAT_1` |
| Memory | Physical Memory (Windows) | `windows-memory:physical` |

The `AnyViewerIddDriver` virtual display adapter reported by WMI is not enumerated
by LHM and does not appear in the app.

### Available sensors

Snapshot taken 2026-12-17T17:46:42Z after a 1.5 s settling interval; live values
naturally change between samples.

| Sensor type | Count | Notes |
| --- | --- | --- |
| Load | 33 | CPU total/per-thread/per-core, GPU core/memory/engine/bus, D3D engines, OS memory load |
| Data | 6 | OS physical memory total/available/used, commit limit/available/used (GB) |
| Power | 5 | NVIDIA GPU package (real) + 4 CPU power sensors reporting 0 W (suspect) |
| SmallData | 5 | GPU D3D dedicated/shared memory, GPU memory total/free/used |
| Temperature | 3 | NVIDIA GPU core 47 C, hotspot 54.8 C, memory junction 66 C |
| Clock | 2 | NVIDIA GPU core 210 MHz, memory 405 MHz (idle snapshot) |
| Energy | 2 | Battery designed and fully-charged capacity |
| Throughput | 2 | NVIDIA GPU PCIe Rx/Tx (0 B/s at idle) |
| Voltage | 1 | NVIDIA GPU core 0.644 V |
| Level | 1 | Battery degradation level 4.08 % |

CPU load is real and live (12 thread/core load sensors plus total and max). The
hybrid layout appears as 4 P-cores with two threads each and 4 E-cores with one
thread each.

Windows memory snapshot from the same run:

| Reading | Value | Origin |
| --- | --- | --- |
| Physical memory total | 15.695 GB | OS reported |
| Physical memory available | 2.757 GB | OS reported |
| Physical memory used | 12.938 GB | Derived (total - available) |
| Physical memory load | 82 % | OS reported |
| Commit limit | 24.195 GB | OS reported |
| Commit available | 7.294 GB | OS reported |
| Commit used | 16.901 GB | Derived |

### Identification inventory (WMI)

Read with `windows-inventory` 1.0.0, no elevation. Nine sections:

| Section | Result |
| --- | --- |
| System & OS | Windows 11 Home Single Language 10.0.26200, 64-bit, Acer ALG AL15G-53, 15.7 GB |
| Motherboard & BIOS | Acer board; INSYDE BIOS 1.07.01TACI1, 2024-03-30; SMBIOS 3.4 |
| Processor | Core i5-13420H, 8 cores / 12 threads, 2100 MHz rated, 7 MB L2, 12 MB L3 |
| Memory modules | DDR4-3200 16 GB, slot `Controller0-ChannelA-DIMM0`, part `B44ASAG53222B-HC05` |
| Graphics | Intel UHD (2 GB reported), NVIDIA RTX 3050 (4 GB reported), AnyViewer virtual display |
| Memory SPD profiles | Explicitly unavailable: no trusted SPD driver installed or loaded; XMP/EXPO not claimed |
| Storage | BIWIN AP823 CE980TB8900-512G, 476.94 GB, WMI media "Fixed hard disk media", interface "SCSI" |
| Storage health | Healthy, operational status OK, SSD, NVMe bus, firmware `K.3.6.01` |
| Battery | `BAT`, 76 % charge, on AC power |

WMI `AdapterRAM` is capped: the 6 GB RTX 3050 is reported as 4 GB. The inventory
page labels this caveat and never presents it as exact VRAM. The storage
interface string is generic and does not confirm the NVMe transport.
### Unavailable sensors (36)

| Area | Unavailable | Likely reason |
| --- | --- | --- |
| CPU temperature (package, P/E cores, distance to TjMax) | 19 | LHM CPU temperature requires the kernel driver / administrator access; the app ran non-elevated |
| CPU clock (P/E cores) | 8 | Same access limitation |
| Memory usage (`/ram`) | 3 | LHM memory sensors not reported on this platform; the Windows memory provider supplies this data instead |
| Virtual memory (`/vram`) | 3 | Same |
| Intel UHD Graphics clock/voltage/power | 3 | Not exposed by the driver in this configuration |

### Observations and open questions

- CPU thermal and clock data is the highest-value missing data. The next attempt
  should design an explicit, user-approved elevated mode (or a signed driver path)
  and record whether the sensors appear, rather than assuming they do not exist.
- CPU power sensors report `0 W` while the CPU is loaded. This is not a plausible
  measurement; LHM's power counters likely need elevated MSR access. The adapter
  keeps the provider value but flags it `suspect-zero`, and the UI shows `Check`.
- The Windows memory provider supplies total, available, used, load and commit
  values without elevation. This closes the memory-usage gap left by LHM on this
  machine; it does not provide SPD or memory-module data.
- The WMI inventory provider works without elevation and confirms DDR4-3200 from
  SMBIOS. It complements the live sensors: inventory is static identification,
  while sensors are timestamped measurements.
- The hardware and diagnostics pages use rule-based findings. On this machine the
  active findings are high memory load (93 % with ~1 GB available), unavailable
  CPU temperature (informational), and four suspect CPU power zeros.
- Persistent history works: SQLite wrote two samples 30 s apart, the History page
  charted them, and min/average/max matched the stored values. Only available,
  finite readings are stored.
- Windows Storage WMI reports the NVMe disk as Healthy/SSD/NVMe with firmware
  `K.3.6.01` without elevation. Raw SMART/NVMe attribute logs are not exposed
  through that API on this machine and are not fabricated.
- SPD/XMP/EXPO decoding is not available: no trusted SPD driver is installed, and
  the app does not install or load kernel drivers. The inventory reports this
  explicitly and shows SMBIOS facts instead.
- Battery capacity values demonstrate that "designed" and "fully charged" are
  firmware-reported, not measured. `ValueOrigin` should be refined accordingly.
- The NVIDIA GPU exposes hotspot and memory-junction temperatures that CPU-Z-style
  tools often omit; these will be useful for later diagnostics.
- Storage (`IsStorageEnabled = true`) produced no storage device. NVMe health will
  need a dedicated provider and probably elevation.
- No motherboard SuperIO sensors (fan RPM, board temperatures) were exposed on this
  laptop.
- The 3200 MT/s configured rate comes from SMBIOS, not from an SPD decode. It must
  not be presented as SPD capability data.

## Reproducing

Unit tests (no hardware, CI-safe):

```powershell
dotnet test HardwareMonitor.sln
```

Run the app for at least one history interval, then open **History** to inspect
the SQLite samples at `%LOCALAPPDATA%\DeepHardwareMonitor\history.db`.

Real-hardware smoke test (writes `docs/local/hardware-run.txt`, which is
git-ignored):

```powershell
$env:HARDWARE_MONITOR_RUN_HARDWARE_TESTS = "1"
dotnet test tests/HardwareMonitor.Hardware.Tests/HardwareMonitor.Hardware.Tests.csproj
```

Run the application:

```powershell
dotnet run --project src/HardwareMonitor.App
```

## Adding a new test system

Record: manufacturer/model, CPU, GPU and driver, motherboard/chipset, RAM modules
and slots, storage, Windows build, provider versions, detected/unavailable
sensors, elevation state, test date and notes. Append it as a new environment
section above; do not overwrite older records.
