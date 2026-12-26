# How it works

Everything here was measured on one laptop: Razer Blade 16 2023, `RZ09-0483`, USB `1532:029F`, i9-13950HX, RTX 4090.

## Modes

| Mode | Razer step (perf cpu/gpu) | CPU holds | Clock cap P / E cores | Windows power mode |
|---|---|---|---|---|
| Quiet | silent (5) | ~30 W | 3.2 GHz / none | efficiency |
| Auto | balanced (0) | ~50 W | 4.0 / none | balanced |
| Auto under load | custom 2/X | ~60 W | 4.0 / none | performance |
| Build | custom 3/X | ~85-90 W | 4.4 / 3.7 | performance |
| Maximum | custom 3/X | ~110 W | 4.6 / none | performance |

X is the GPU level (0, 1, 2), remembered for each mode. Under full GPU load the card holds 123 / 132 / 143 W (balanced 144,
silent 120), so the levels are soft and don't change idle power. The driver's own limit floats because of Dynamic Boost, so
the window shows measured numbers (`Profile.GpuWatts`).

- Auto boosts after 10 s at 60% CPU or GPU load and lets go after about 45 s below 40%. There is no boost on battery.
- Calm Auto always uses balanced: custom spins the fans faster even without load (3300 against 3000 rpm).
- The CPU overclock step (4) is blocked.

## Clock caps

They are the Windows power plan settings `PROCFREQMAX1` (P-cores) and `PROCFREQMAX` (E-cores), mains only, no admin rights.
Exit removes them. Full load, `tools/caps.sh`:

| Caps P / E, MHz | CPU power | Work per second |
|---|---|---|
| none | 110 W | 23 467 |
| 4400 / 3700 | 86 W | 21 673 |
| 4200 / 3600 | 75 W | 20 572 |
| 4000 / 3600 | 65 W | 20 254 |

## Overheat protection

`FanGuard` reads the sensors once a second in every mode.

| Condition | Reaction |
|---|---|
| CPU 84 °C or GPU 78 °C for 5 s | 4200 rpm |
| CPU 90 °C or GPU 83 °C, or still warm after 40 s | full speed |
| below those warm limits for 20 s | back to 4200 rpm |
| CPU below 78 °C and GPU below 74 °C for 20 s | back to the laptop's own control |
| CPU 95 °C for 5 s | clock caps 4000 / 3400 until 30 s below 82 °C |

The process runs at high priority. Without that it reacted 5-14 s late under full load.

## Razer controller

- Temperatures: command `0x0D85` (reply: 2, CPU, GPU). Fan speed: `0x0D88`, in steps of 100 rpm. No admin rights needed.
- Full fan speed: `0x070F`. The controller obeys it only in custom mode. In balanced and silent it confirms the command and does
  nothing, so with fast fans Auto runs as custom 1/X and Quiet as custom 0/0 (about 40 W).
- The controller sometimes confirms a write and silently rolls it back. The mode is checked right after the write and every 10 s.

## Background processes

Windows keeps heavy processes without a window on slow cores, here 4-6 times slower. In every mode except Quiet the app lifts
that throttling from busy processes of the same user and restores it when they calm down. Child processes don't inherit
the setting, so it looks again every 2 s.

## NVIDIA idle power

If the global "Power management mode" of the driver is "Prefer maximum performance", the card took about 45 W at idle. After
`tools/gpu-power-mode.ps1 default` and a reboot it took about 30 W. The app itself never changes this setting.

## Code

- `src/BladeControl.cs`: laptop, power, logic, command line. The version number is `App.Version` in this file.
- `src/Window.cs`: window and tray. Texts are pairs `L.T("en", "ru")`.
- `build.sh` uses the .NET Framework compiler from Windows, so the code is C# 5. `tools/release.sh` packs the zip.
- `bin/blade-cli.exe`: `status`, `set quiet|auto|build|max`, `limits`, `burn`, `selftest`, `version`.
- Checks: `blade-cli selftest`, `tools/stress.sh`, `tools/levels.sh`, `tools/limits.sh`, `tools/caps.sh`, `tools/cooling-test.sh`.
  Close the tray app before the scripts in `tools/`.
