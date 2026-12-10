# Hardware baseline

These are facts about the target machine. Each one is marked by where it came from:

- **[W]** Measured on Windows by this app (`--selftest` / `log.txt`).
- **[L]** Measured by the Linux sibling. It does not depend on the OS, unless noted. Source:
  [fw-helper `docs/hardware-baseline.md`](https://github.com/Wooloomooloo2/fw-helper/blob/main/docs/hardware-baseline.md)
  and `CLAUDE.md` "Reference numbers", at commit `1e56f95` (2026-09-26).
- **[?]** Assumed or inferred. It has not been measured.

When you measure something on Windows that confirms or contradicts an [L] fact, record it here.

## Machine

| | |
|---|---|
| Model | Framework Laptop 13 Pro, board `FRANMJCP07`. BIOS 03.02 [L]; **03.04** (2026-10-16) since 2026-11-04 [W] |
| CPU | Intel Core Ultra X7 358H: 16 CPUs, no SMT. P-cores 0–3, E-cores 4–11, LP-E cores 12–15 [L] |
| GPU | Intel Arc B390 (integrated). rp0 2500 / rpe 900 / rpn 100 MHz [L] |
| EC | `sakura-3.0.2-cf48815` (Nuvoton npcx9m3f) [W][L]; **`sakura-3.0.4-34ebc93`** (built 2026-10-15) since 2026-11-04 [W] |
| Windows driver | Framework `CrosEcBus` → `\\.\GLOBALROOT\Device\CrosEC`, opens without admin rights [W] |
| Sleep | **Modern Standby only** (S0 Low Power Idle, plus hibernate). There are no S3 suspend/resume events: the log has never had a `Suspend` entry [W] 2026-10-10 |
| Modern Standby phases | Kernel-Power 507 (System log, no admin) records each session: the **screen-off phase** (awake, **1.0–1.7 W**) and the **sleep phase** (**~0.33 W**, ~99 % DRIPS). On battery the screen-off phase lasts until "Sleep after" (DC `STANDBYIDLE`, 3600 s) runs out, timed from the screen turning off; closing the lid sleeps at once. "Austerity" (reason 55) is an exit reason. `STANDBYIDLE` is writable without admin [W] 2026-10-11 |
| Power notifications | `GUID_BATTERY_PERCENTAGE_REMAINING`, `GUID_ACDC_POWER_SOURCE` and `GUID_CONSOLE_DISPLAY_STATE` all register with `DEVICE_NOTIFY_CALLBACK` without admin, and each delivers its current value on registration. `SetThreadInformation(ThreadPowerThrottling)` (EcoQoS) works [W] 2026-10-10 |

## CrosEC driver interface [W]

| | |
|---|---|
| `IOCTL_CROSEC_XCMD` | `0x80ECE004`. The buffer must be **exactly 248 bytes**: a 20-byte header `{u32 version, command, outsize, insize, result}` then 228 bytes of payload |
| `IOCTL_CROSEC_RDMEM` | `0x80EC6008`. Buffer `{u32 offset, u32 bytes, u8[256]}` |

## EC commands used

| Cmd | Name | Notes |
|---|---|---|
| `0x0001` | HELLO | `0xA0B0C0D0` → `+0x01020304`. Startup gate [W] |
| `0x0002` | GET_VERSION | 100-byte response. RO/RW string chosen by the image field at offset 96 [W] |
| `0x0020` | PWM_GET_FAN_TARGET_RPM | Reads 0 under manual control [L] |
| `0x0022/0x0023` | Keyboard backlight get/set | Percent [W]. **EC Auto mode:** Fn+Space cycles Off → Low 20 → Med 75 → High 100 → Auto → Off. In Auto the EC sets the level from the ambient light sensor: above 5 lux off, at or below 5 lux 5 %. It overrides host writes within about 300 ms (measured: a set reads back for about 100 ms, then 0). Only Fn+Space enters or leaves Auto, the state is kept in BBRAM (`KBSTATE` = 101), and no host command reads it. There is no idle timeout. Source: Framework EC `fwk-sakura-20260429`, `zephyr/program/framework/src/led.c` `auto_als_led_brightness`, `keyboard_customization_13.c`, `include/led.h` [W] |
| `0x0024` | PWM_SET_FAN_DUTY | Percent, all fans. **Turns off EC auto.** In auto mode the EC stores whole percent [W][L] |
| `0x0027` | PWM_GET_FAN_DUTY | v0 `{u8 fan}` → `{u32 percent}`. **Works in EC auto mode** and reads the EC's own choice (25–27 % at board 45–46 °C) [W] |
| `0x0051` | THERMAL_GET_THRESHOLD | v1 `{u32 sensor}` → `{u32 host[warn,high,halt], release[3], fan_off, fan_max}` in K. See the sensor table [W] |
| `0x0052` v2 GET | THERMAL_AUTO_FAN_CTRL | `{fan, cmd=1, 0}` → `{u8 is_auto}`. Reports who owns the fan, from the hardware [W] |
| `0x0052` | THERMAL_AUTO_FAN_CTRL | Gives the fan back to the EC. The EC takes control again within about 4 s [W][L] |
| `0x0070` | TEMP_SENSOR_GET_INFO | Sensor names [W] |
| `0x3E03` | CHARGE_LIMIT_CONTROL | `[mode, max, min]`. Modes: Disable 0x01, Set 0x02, Get 0x08, Override 0x80. **max comes before min.** Get returns `[max, min]`. (Not `0x3E07`) [W][L] |
| `0x3E0E` | FP_LED_LEVEL_CONTROL | v0 set level (High 0 … UltraLow 3); v1 get `{percent, level}` [W] |
| `0x3E22` | PROCHOT status | Read `0000` under load [L]. Not used yet |
| memmap `0x80` | EC_MEMMAP_ALS | Ambient light, u16 lux (`ec_commands.h`). Read live: 324–336 lux in a bright room. This is the reading keyboard Auto uses [W] |

Memory map offsets used: temperatures at `0x00`/`0x18` (K − 200 offset; `0xFF` = absent, `0xFC+` = error),
fans at `0x10` (`0xFFFF` = absent, `0xFFFE` = stalled), thermal version at `0x23`, battery block at `0x40–0x7F`.

## Temperature sensors

| Index | Name | crit [L] | Notes |
|---|---|---|---|
| 0 | `local_f75397@4c` | 87.85 °C | |
| 1 | `cpu_f75303@4d` | 87.85 °C | |
| 2 | `battery_temp@b` | **49.85 °C** | Lowest crit on the board, and nothing protects it. Reaches about 42 °C while charging with the CPU idle [L] |
| 3 | `ddr_f75303@4d` | 86.85 °C | |
| 4 | `peci-temp` | 119.85 °C | Higher than Tjmax, so useless as a limit. **Fan control input** |

EC thermal config, read with `0x0051` on 2026-10-05 [W]:

| Sensor | EC fan ramp (fan_off → fan_max) | host high / halt | high release |
|---|---|---|---|
| `local_f75397` | 40 → 75 °C | 88 / 98 °C | 78 |
| `cpu_f75303` | 40 → 78 °C | 88 / 98 °C | 78 |
| `battery_temp` | **40 → 50 °C** | 50 / 60 °C | 40 |
| `ddr_f75303` | 40 → 50 °C | 87 / 97 °C | 77 |
| `peci-temp` | 103 → 105 °C (effectively unused) | 120 / 127 °C | — |

- **The EC drives the fan from the board sensors, not PECI** [W]. Over 60 s, PECI moved between 57 and 80 °C with no effect, while the duty followed
  local/cpu_f75303 (45 ↔ 46 °C → 25 ↔ 27 %). This explains the slow, hysteretic EC behaviour Linux saw when tracking PECI: the board sensors lag.
- The plain ChromeOS formula (highest per-sensor ramp position) gives 14–18 % where the EC actually runs 25–27 %. So the EC applies its own
  mapping on top, about +10 points at the low end [W].
- Linux's "crit" values are the EC's host `high` thresholds (e.g. battery 49.85 ≈ 50 °C).
- Tjmax is 100 °C. Readings are whole Kelvin, so values move in steps of about 1 °C and jitter by ±1 °C. PECI can rise about 4 °C/s [L]
- Peak PECI in normal use: 92.8 °C [L]

## Fan

- Single fan [W].
- Windows self-test [W]: duty 100 % → **7281 rpm** after 4 s; 20 % → 2635 rpm; auto at idle → 0 rpm.
- Linux duty→rpm (duty out of 255) [L]: 0/20 → 0 · 30 → 1107 · 50 → 1879 · 77 → 2693 · 100 → 3355 · 150 → 4551 · 180 → 5201.
  The fan sticks (won't start) somewhere between duty 20 and 30/255, which is about **8–12 %**.
- **Open question:** the two sets of numbers disagree. Windows reports 20 % ≈ 2635 rpm, but Linux predicts about 1900 rpm for duty 51/255.
  Windows reports 100 % ≈ 7281 rpm, against Linux's 5201 at 180/255 (where the table stops). Either the duty scales differ, or 7.3k
  is a real full-speed number that Linux never measured. Cross-check one duty on both systems.
- The EC's own curve is **strongly hysteretic** [L]. When heating, the fan starts somewhere between 66.8 and 72.8 °C. When cooling, it holds duty 50–90/255
  until the temperature drops below about 45 °C. It tops out near 3100–3300 rpm, so giving control back to the EC gives *less* airflow than manual full speed.

## Who sets the power limits [EC source, 2026-10-05]

From Framework's EC firmware source (branch `fwk-sakura-20260429`; `zephyr/program/framework/sakura/src/cpu_power.c` and `src/cpu_power/intel_cpu_power_interface.c`):

- **Writes:** the EC writes the limits itself, as PECI `WrPkgConfig` over eSPI-OOB (index 0x1A PL1, 0x1B PL2, 0x3B PsysPL2, 0x3C PL4).
  The value is `(tau<<16)|(en<<15)|(W<<3)` with tau 28 s. It starts 10 s after ACPI is ready.
- **Values:**
  - On battery: PL1 35, PL2 60 (75 Wh pack), PL4 80 W.
  - On AC with a battery: PL1 35, PL2 60, PL4 80, PsysPL2 = 0.95 × adapter W + 52/42/38 depending on the pack.
- **When:** it re-sends whenever the computed value, an EPR event or an earlier failure changes, checked every second and on resume.
- **No host command** changes the limits. The only override is `cpupower` on the EC's UART console.
- **Thermal:** the common ChromeOS thermal task drives both throttling and the fan (`CONFIG_PLATFORM_EC_CUSTOM_FAN_CONTROL=n`).
  - Sensor HIGH: hard throttle via PROCHOT# (`gpio_h_prochot_l`).
  - WARN: soft throttle host event only.
  - HALT: forced shutdown.
  - `thermal_params[]` are kept in RAM and reset on an EC reset.
- `0x3E22 GET_AP_THROTTLE_STATUS` → `{u8 soft, u8 hard}`.

## Driverless Windows interfaces [W, 2026-10-05]

- **Energy Meter (EMI):** `\Energy Meter(RAPL_Package0_PKG|PP0|PP1|DRAM)\Power` in mW, no admin.
  Idle-ish reading: package 13.4, cores 9.6, GPU 0.2, DRAM 0.9 W.
- **Frequency caps:** power-plan `PROCFREQMAX` (`75b0ae3f-…e100`) and `PROCFREQMAX1` (`…e101`), in MHz with 0 = no cap. Both are 0 by default,
  and a write as a non-admin user succeeds.
- **[W, 2026-11-06] Whether the cap binds depends on the power overlay.** Measured with all 16 cores loaded; values are per-core effective MHz from PDH:
  - **Balanced overlay:** a 1200 MHz cap binds on every core type (P 679 / E 904 / LP-E 960 MHz, cores 4.2 W).
  - **Best Performance overlay: the cap is ignored** (P 4503 / E 3389 / LP-E 3300 MHz, cores 41 W, 97 °C). The overlay scheme
    `ded574b5-…` sets its own `PROCFREQMAX` = 0, which overrides the base plan. Writing to the overlay needs admin
    ("You do not have the permissions required").
  - **"Maximum processor state"** (`PROCTHROTTLEMAX`/`PROCTHROTTLEMAX1`) binds under both overlays, but any value below 100 % turns turbo
    off. Under Best Performance: 100 % → P 4490 MHz, 40 W; **99 % → P 1797 / E 1438 / LP-E 1500 MHz, 6.6 W**; 90 % → 1536; 80 % → 1212;
    50 % → 464 MHz. Below 99 % it scales roughly in proportion. **Without admin, nothing between about 1.8 and 4.5 GHz can be reached
    in Performance mode.**
  - Consequence: every Performance-mode game run so far was uncapped. One example: a governor cap of 800 MHz, with the CPU at 2.5–2.9 GHz and 20–28 W
    while loading (session `20261106-084901`). This answers open question 2.
- **Accounts:** the user is in *Performance Log Users*, so real-time ETW sessions (FPS capture) don't need admin.

## Power [L unless marked]

- **The governing PL1 is the MMIO/MCHBAR copy.** The MSR package limit `0x610` reads 200 W and governs nothing on Linux.
  The Windows app writes `0x610` through PawnIO, so expect this to matter. **[?] untested on Windows**
- The board accepts a PL1 of 35 W, even though it declares 25 W. A 40 W setpoint draws 35.07 W, so **about 35 W is the real ceiling**.
- Stock PL2 is 60 W. PL4 is 75 W on a 79 W supply and 80 W on a 96 W adapter. The PL1 time window is about 32 s.
- Firmware **re-derives PL1 a few seconds after a platform-profile change**. Under Windows, that is a power-overlay change [?].
- PL1 survives s2idle. After a reboot it comes back at about 35 W.
- Throughput compared with 25 W: 30 W gives +8.9 %, 35 W gives +15.9 %. Each 10 W of PL1 adds about 12 °C. Idle draw is about 1.8 W.
- **Games:** PL1 only binds up to about 21 W. 25 W gives the same fps as 35 W, and is quieter.
- **[W] On Windows, Intel DTT sets the PL1 that games see,** below the EC's 35 W. It depends on the Windows power mode (GDDV `apat`
  table): 33 W max in Performance, held at 30–33 W by the ITMT3 temperature controller, 25 W in Balanced, 15 W in power saver. Measured on
  BIOS 03.04: 29.9 W sustained in Performance with the EC fan, 31.5 W with a high custom fan, about 25 W in Balanced. The 35 W ceiling
  above applies to all-core loads on Linux, which has no DTT. See "Firmware 03.02 → 03.04".
- Undervolting is impossible: MSR `0x150` is locked.
- Throttle reasons: `0x64F` (core), `0x6B0` (graphics), `0x6B1` (ring). Under load only bit 8 (EDP) shows up.
- RAPL energy counters can be read for package/core/uncore, so CPU and GPU watts can be separated. The core and uncore domains *limit* nothing.

## GPU [L]

- 2500 MHz is the **requested** clock. The sustained **achieved** clock is about 1950 MHz on AC, and 1300–1500 MHz on battery under heavy load.
- The GPU and CPU trade clock speed under the electrical limit. None of the CPU-clock levers help in games.
- **[W, 2026-11-04, BIOS 03.02 / EC sakura-3.0.2, AC, 1080p medium]** Intel IGCL (`ctlFrequencyGetState`, no admin) reports a GPU
  range of 100–2500 MHz. In games the driver asks for 4250 MHz, but the GPU **sits at about 1850 MHz, and the throttle reason is
  `CTL_FREQ_THROTTLE_REASON_FLAG_CURRENT_LIMIT` ("PL4", current excursion)** in 90–99 % of samples. That is the same electrical limit the
  Linux EDP bit shows. Package power is only 22–28 W, at 71–80 °C, with no EC throttle. Balanced and Performance give the same FPS
  (in-game counter: Tomb Raider 51/52, HZD Remastered 33/33, Cyberpunk 42/43). *Correction (2026-11-04):* not every run is PL4-bound.
  Cyberpunk in Balanced is held by PL1 (80 %, 1650 MHz); the other five runs are PL4-bound. In HZD the CPU is also held to about
  1.7 GHz / 7 W while the GPU is only about 70 % busy. GPU watts at the same 1850 MHz cap differ by game (HZD 9 W, Tomb Raider 11 W,
  Cyberpunk 14 W), so the cap is a clock/current ceiling, not a wattage one. Sessions: `Documents\FW Benchmark\session-20261104-17*`/`18*`.
- **[W, 2026-11-04/06, BIOS 03.04 / EC sakura-3.0.4, AC, 1080p medium] PL4 no longer binds.** Every run is held by PL1, a
  package budget shared by the CPU and GPU that Intel DTT sets per Windows power mode: **about 25 W in Balanced and 30–31.5 W in
  Performance** (see "Firmware 03.02 → 03.04" below). Inside it the CPU now clocks higher, and in CPU-heavy games it takes watts
  from the GPU. FPS is the median from FW-Helper's capture; A = 03.02, B = 03.04:

  | Game | Mode | FPS A → B (p5) | GPU MHz A → B | CPU W A → B | GPU W A → B | Package W A → B |
  |---|---|---|---|---|---|---|
  | Cyberpunk 2077 | Balanced | 42 → 46 (34 → 26*) | 1650 → 1650 | 7.1 → 6.0 | 12.6 → 13.0 | 24.2 → 24.9 |
  | Cyberpunk 2077 | Performance | 43 → **51** (37 → 39) | 1850 → **2000** | 8.6 → 7.4 | 14.3 → 16.9 | 28.1 → 29.8 |
  | HZD Remastered | Balanced | 33 → 37 (29 → 32) | 1850 → 1350 | 7.3 → 10.6 | 9.4 → 7.7 | 22.1 → 24.3 |
  | HZD Remastered | Performance | 33 → **40** (28 → 35) | 1850 → 1550 | 7.5 → 14.8 | 9.3 → 9.2 | 22.3 → 29.9 |
  | Shadow of the Tomb Raider | Balanced | 53 → **61** (33 → 43) | 1850 → 1650 | 7.3 → 8.2 | 10.8 → 11.1 | 23.6 → 24.9 |
  | Shadow of the Tomb Raider | Performance + custom fan† | 52 → **68** (32 → 45) | 1850 → 2000 | 7.0 → 14.1 | 11.1 → 15.0 | 23.4 → 31.5 |

  \* The B run is 80 s long against about 190 s for A, and its first seconds are loading. † Profile "Max Game" (Performance
  overlay, a custom curve at about 91 % duty / 6640 rpm). Every other row uses the EC fan. **How much of the +31 % comes from the fan is
  not separated yet**: no Tomb Raider Performance run with the EC fan was kept. Hint: with the fan the package held 31.5 W and the PL1
  share fell to 85 %, against 29.9 W and 94–99 % in every Performance run with the EC fan. That fits ITMT3, which scales PL1 between 30
  and 33 W with how cool SEN2 is (below). B sessions: Cyberpunk `20261104-182938`/`183152`, HZD `183804`/`184208`, Tomb Raider `20261106-082648`/`083738`.

## Firmware 03.02 → 03.04 [W, 2026-11-04]

Diffed with `tools/FwSnapshot` (snapshots `20261104-181738` → `182627`) and decompiled with ACPICA `iasl` 20260408. The Intel DTT/IPF
drivers were the same in both snapshots, so the A/B comparison only reflects the firmware.

- **Changed:** only `DptfTabl` (8736 → 8260 bytes) and `PDatTabl` (5191 → 5352) among the ACPI tables; the UEFI/PHAT/BGRT/FACS changes
  happen on every flash. DSDT, CpuSsdt, IgfxSsdt and FanTable are byte-identical. The EC's command list, thermal config and memmap are unchanged.
- **DptfTabl (DTT sensors SEN2 "VCCGT", SEN3 "top skin", SEN4 "battery", SEN5 "bottom skin and DDR", all read from the EC):**
  - `_TSP` (sampling period) went from **0 to 10** (1 s). It was 0 on 03.02, so DTT never polled them.
  - Temperature notifications now target the sensor (`Notify(\_SB.IETM.SENx, 0x91)`); they went to the parent (`Notify(^…)`) before.
  - `PATC = 2` (two programmable aux trips) was added.
- **PDatTabl / GDDV (DTT policy, LZMA inside the `REPO` record):**
  - The ITMT3 performance entry (SEN2 → TCPU PL1, range 30000–33000 mW) has its **trip moved from 55.0 to 59.0 °C**
    (`0x0CD2` → `0x0CFA` in 0.1 K). The policy name changed from `ITM_33PL1` to `ITM55to59`.
  - A 59 °C ITM3 model was added, plus Geekbench app entries.
  - Unchanged: PL1MAX 33 W Performance / 25 W Balanced and lid closed / 15 W power saver; PL2 60/60/60/30 W; PSVT and PPCC.
- **Hypothesis, not verified:** with no sensor data, 03.02's DTT ran in a conservative state that held the package to the current
  limit. We haven't located SEN2 (VCCGT) among the EC's own sensors: none of them sits near 59 °C in the Performance runs.

## Battery

- [W] ATC `FRANEDA` Li-ion. Design 4640 mAh at 15.64 V, full 4685 mAh, 1 cycle, health 101 % (2026-10-03).
- [W] **The battery's cycle count doesn't advance.** EC memmap `0x5C`, WMI `BatteryCycleCount` and `powercfg /batteryreport` all
  read **1** (2026-10-10). Yet the report's daily history shows 330 Wh drained between 2 and 9 Oct, which is about 4.5 × the
  72.6 Wh design capacity. The user has run the laptop mainly on battery for about 6 weeks. The reason is unknown. Don't treat
  the gauge's cycle count as wear: FW-Helper shows its own measured count (energy drawn ÷ design energy, ADR 0018).
- [W] The charge limit reads back correctly. 85 % has held across app restarts.
- [L] Charging **stops** at the limit (80 % → current 0). The limit **resets to 100 % on reboot** and survives suspend.
  The UEFI limit setting uses the same mechanism.
- [L] The USB-C adapter negotiates 20 V × 5 A.

## Display [W]

- `\\.\DISPLAY1` internal panel, 60 / 120 Hz.

## Audio [W]

- USB audio goes through **Intel Smart Sound Technology USB Audio Offload** (`IntcUSB` 20.43.12634.0, 2026-02-18; device
  "Intel® Smart Sound Technology for USB Audio" under the SST DSP). The USB device itself binds Microsoft `usbaudio`, but its
  endpoints are hosted by the DSP.
- 2026-12-09: a Yeti Nano USB mic flashed orange on this machine only. **Disabling "Intel® Smart Sound Technology for USB Audio"
  in Device Manager fixed it**; the user has left it disabled. USB audio now runs on the CPU (usbaudio) instead of the DSP, so
  power runs with USB audio active after this date are not strictly comparable with earlier ones. The Bluetooth SST entries stay on.
  A Windows Update driver bundle may re-enable it.
- The Yeti Nano also shows up as "Speakers (Yeti Nano)": that's its 3.5 mm monitoring jack, not a speaker.
