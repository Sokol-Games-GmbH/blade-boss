# How it works

Everything here was measured on one laptop: Razer Blade 16 2023, `RZ09-0483`, USB `1532:029F`, i9-13950HX, RTX 4090.

## Modes

| Mode | Razer step (perf cpu/gpu) | CPU holds | Clock cap P / E cores | Windows power mode |
|---|---|---|---|---|
| Quiet | silent (5) | ~30 W | 3.2 GHz / none | efficiency |
| Auto | balanced (0) | ~50 W | 4.0 / none | balanced |
| Auto under load | custom 2/X | ~60 W | 4.0 / none | performance |
| Work | custom 3/X | ~85-90 W | 4.4 / 3.7 | performance |
| Game | custom 3/X | ~110 W | 4.6 / none | performance |

X is the GPU level (0, 1, 2), remembered for each mode. Under full GPU load the card holds 123 / 132 / 143 W (balanced 144,
silent 120), so the levels are soft and don't change idle power. The driver's own limit floats because of Dynamic Boost, so
the window shows measured numbers (`Profile.GpuWatts`).

- Auto boosts after 10 s at 60% CPU or GPU load and lets go after about 45 s below 40%. There is no boost on battery.
- Calm Auto always uses balanced: custom spins the fans faster even without load (3300 against 3000 rpm).
- Work returns to Auto after 10 calm minutes (`WorkTimer`): load from 40% takes the countdown back twice as fast, a running build
  restarts it. Work does not survive a restart of the program.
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

## Laptop models

`Machine.Known` lists model numbers with the USB id of the controller. Only the first one is measured. On the others the program
asks once (`untested.txt`), then `Laptop.Plausible` reads temperatures, fan speed, mode and power steps on every start. A wrong
answer turns everything off: no writes to the controller, the power plan or processes.

Sources: razer-ctl (`RZ09-0483`), its fork by blauzim (`RZ09-0510`, `RZ09-0421`), razer-ctl issue 19 (`RZ09-0423`). The same fork
also lists the AMD models Blade 14 2023 and Blade 16 2025. They are left out: the clock caps were never tried on AMD.

To test this path on a tested laptop, build a scratch copy with another first row in `Machine.Known`.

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

## Window and updates

- The window is drawn by hand in units of 420 x 686 and scaled to the screen it is on (`Panel.Rescale`), so it stays sharp when it moves
  between screens. On a low screen it shrinks to fit. No text is smaller than 14 units.
- The line above "Start with Windows" stays empty until something needs attention: heat, battery, an error.
- The CPU watt limit in the window is the short-term one, so it stays the same number while a load starts.
- `Updates` reads `releases/latest` of this repository 20 s after the start and once a day. Drafts and pre-releases are not
  offered. A tag must look like `v1.2.3`.
- Settings and the log are in `%LOCALAPPDATA%\BladeControl`. If `mode.txt` lies next to the exe, that folder is used instead.
- `assets/blade-control.ico` comes from `blade-cli icon assets/blade-control.ico`, the tray icon from the same `Logo.Draw`.

## Code

- `src/BladeControl.cs`: laptop, power, logic, command line. The version number is `App.Version` in this file.
- `src/Window.cs`: window and tray. Texts are pairs `L.T("en", "ru")`.
- `build.sh` uses the .NET Framework compiler from Windows, so the code is C# 5. `tools/release.sh` prepares the exe
  for a release.
- `bin/blade-cli.exe`: `status`, `set quiet|auto|work|game`, `limits`, `burn`, `selftest`, `version`.
- Checks: `blade-cli selftest`, `tools/stress.sh`, `tools/levels.sh`, `tools/limits.sh`, `tools/caps.sh`, `tools/cooling-test.sh`.
  Close the tray app before the scripts in `tools/`.
