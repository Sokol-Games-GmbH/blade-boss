# How it works

Everything here was measured on one laptop, except the section about other models: Razer Blade 16 2023, `RZ09-0483`, USB `1532:029F`, i9-13950HX, RTX 4090.

## Modes

| Mode | Razer step (perf cpu/gpu) | CPU holds | Clock cap P / E cores | Windows power mode |
|---|---|---|---|---|
| Quiet | silent (5) | ~32 W | 3.2 GHz / none | efficiency |
| Auto | balanced (0) | ~55 W | 3.8 / 3.2 | balanced |
| Auto under load | custom 2/X | ~60 W | 3.8 / 3.2 | performance |
| Work | custom 3/X | ~93 W | 4.0 / 3.2 | performance |
| Game | custom 3/X | ~109 W | 4.4 / 3.2 | performance |

X is the GPU level (0, 1, 2), remembered for each mode, like the fans. Game starts with level 2 and full fans, the others with level 0 and
automatic fans (`Profile.DefaultGpu`, `Profile.DefaultFan`). Under full GPU load the card holds 123 / 132 / 143 W (balanced 144,
silent 120), so the levels are soft and don't change idle power. The driver's own limit floats because of Dynamic Boost, so
the window shows measured numbers (`Profile.GpuWatts`).

- Auto boosts after 10 s at 60% CPU or GPU load and lets go after about 45 s below 40%. There is no boost on battery.
- Calm Auto always uses balanced: custom spins the fans faster even without load (3300 against 3000 rpm).
- Work returns to Auto after 10 calm minutes (`WorkTimer`): load from 40% takes the countdown back twice as fast, a running build
  restarts it. Work does not survive a restart of the program.
- The CPU overclock step (4) is blocked.

## Clock caps

On the measured laptop they are the Windows power plan settings `PROCFREQMAX1` (P-cores) and `PROCFREQMAX` (E-cores), mains only, no admin rights.
Exit removes them. A light full load, `tools/caps.sh`:

| Caps P / E, MHz | CPU power | Work per second |
|---|---|---|
| none | 110 W | 23 467 |
| 4400 / 3700 | 86 W | 21 673 |
| 4200 / 3600 | 75 W | 20 572 |
| 4000 / 3600 | 65 W | 20 254 |

The loop in `tools/caps.sh` only does square roots. Integer work with memory access, closer to a compiler, needs much more power, so the caps are
chosen with that. 8 busy threads, custom mode, full fans, three rounds:

| Step, caps P / E | CPU power | Hottest | Work per second |
|---|---|---|---|
| 2, 4000 / none (Auto in 1.0.0) | 62-92 W | 89 °C | 7253 |
| 2, 3800 / 3200 (Auto) | 65-67 W | 78 °C | 6953 |
| 3, 4400 / 3700 (Work in 1.0.0) | 86-104 W | 91 °C | 7462 |
| 3, 4600 / none (Game in 1.0.0) | 123-129 W | 100 °C | 8474 |

At their top clock the small cores (E) burn a lot of power for almost no extra work. The same with all 32 threads in the running program, one minute:

| Mode, caps P / E | CPU power | Hottest |
|---|---|---|
| Auto, 3800 / 3200 | 60 W, first seconds up to 87 W | 86 °C for a moment, then 79 °C |
| Work, 4000 / 3200 | 93 W | 88 °C |
| Game, 4400 / 3200 | 115-124 W for 50 s, then 109 W | 94 °C |
| 4200 / 3200, the first step of the overheat cut in Game | 109 W | 93 °C |

Started on a hot laptop with slow fans, 4400 reached 95-97 °C with all cores busy. Game still keeps 4400 there: its cut waits for 98 °C (`Profile.CutAt`), the first step is for that case. 4400 instead of 4200 gives 4%
more work per second, the same with one busy thread and with 8.

With the graphics card at 100% (130 W) and 8 busy threads in Game the laptop itself lowers the CPU to 60-70 W: CPU mostly 86-89 °C, 92 °C for a moment, GPU 78 °C.

## Checking the modes

`blade-cli modes [seconds]` switches the running app through its modes, loads all cores with three kinds of work, compares the result with the
numbers in the window and then returns to your mode. 25 s for each load, average of the second half:

| Mode, clock cap | Square roots | Integers and memory | Multiply and add | Hottest |
|---|---|---|---|---|
| Quiet, 3.2 GHz | 37 W | 37 W | 37 W | 72 °C |
| Auto, 3.8 GHz | 59 W | 71 W | 67 W | 88 °C |
| Work, 4.0 GHz | 63 W | 90 W | 105 W | 92 °C |
| Game, 4.4 GHz | 80 W | 114 W | 121 W | 98 °C, then the power cut |

The app limits the clocks, so the watts depend on the work. In Work a heavy build can take 110 W, about what the controller allows for this step.

## The test in the window

TEST above the graph starts the same exe as a second process, `BladeBoss.exe --load 300`. If the graphics driver fails, only that process
ends and the fan control keeps running. The process gets a priority above normal, so other programs do not spoil the frames.

The test works in frames, like a game with a frame rate goal of 240 (`GameLoad.Run`). Nothing is drawn. A frame is:

- one pass of an OpenCL kernel for the graphics card (`OpenCL.dll` comes with the graphics driver). The NVIDIA or AMD card is chosen, not the
  graphics inside the processor;
- the same job for each of the game's threads. A game does not use every thread, so the test takes half of them, 16 on our laptop.

A frame that is ready early waits for its time, 4.2 ms after the one before. The work per frame is fixed, like a game on fixed settings,
and the goal of 240 is more than our Blade 16 gives, so there the frames follow each other without waiting and the FPS shows what the
laptop can do. A faster laptop gets closer to 240. A late frame is one that takes half as long again as the average frame of the run.

The scenario is fixed too, three equal laps of four scenes (`GameLoad.Scene`): a quarter, a half and three quarters of the game's threads
work with a full pass for the card, then all of them with half a pass. On the graph the card stays high and dips at the end of each lap,
the processor climbs within each lap.

The window shows the hottest CPU and GPU temperature of the run, the average FPS and, under "FPS ↓", the 1% low: the frame rate of the slowest 1% of the
frames. A temperature turns red at 98 °C for the CPU and at 87 °C for the GPU. Changing the mode, the graphics level or the fans stops the
test, and so does unplugging. The full line with watts, fan speed and the number of late frames goes to `blade-boss.log`. If the graphics
card cannot be loaded, the test runs on the processor alone and says so.

Five minutes on our Blade 16:

| Setup | FPS | FPS ↓ (1% low) | Late frames | CPU | GPU |
|---|---|---|---|---|---|
| Auto, graphics Low, automatic fans, two runs | 137-140 | 104-109 | 9-14 | 89 °C | 76 °C, 117-119 W |
| Game, graphics High, full fans, four runs | 137-160 | 67-121 | 40-544 | 98-99 °C | 84-85 °C, 149-162 W |
| The laptop's own top mode without Blade Boss: Custom, CPU Boost, GPU High, automatic fans, no clock caps, two runs | 154-155 | 99-110 | 99-192 | 100 °C, 5-9 of 86 readings at 99-100 °C | 86 °C, 156-158 W |

The same setup differs by up to 15% from run to run in Game, more than Game differs from the laptop's own top mode. So this test shows no
difference in frame rate or in the worst moments between the two, only that Game is 1-2 °C cooler and stays off the processor's limit.
What happens after 20 minutes in a real game it does not show. Auto is steadier and 10 °C cooler, with fewer frames than the best Game run.

With a goal of 144 FPS, which the laptop can hold, Game gave 143 FPS with 121-124 in the worst moments and 13-23 late frames; the laptop's
own top mode gave 142, 108 and 55 in one run that started warmer.

Windows gives exact short sleeps only to some processes. The test asks for them and measures the shortest sleep at the start: if it is
long, the frames wait by spinning. Without that the test showed 64 FPS when it was started from the window.

With a busy graphics card the controller shares the power between the processor and the card: it can move up to 25 W, and the driver reports
a limit of 175 W for this card. Fully busy, the card took 132 W on Low, 147 W on Mid and 163 W on High in Game, and 110 W on Low in Auto.
These are the "avg" numbers in the window.

`blade-cli load 60` runs the same test alone and prints every scene. A build with `-define:QUICK` makes the test 20 s long.

## The laptop's own modes and Synapse

The power limits live in the laptop's controller. Synapse picks a controller mode, Blade Boss picks the same modes and adds clock caps,
an earlier fan reaction and the power cut. The controller modes alone, no clock caps, automatic fans, all 32 threads busy for 40 s:

| Controller mode (name in Synapse) | CPU power | Hottest | Fans |
|---|---|---|---|
| 0, Balanced | 49-55 W | 78-81 °C | 3100 rpm |
| 4 with CPU step 3, Custom Boost | 125-129 W at first, then 109 W | 97-100 °C | 4100-4200 rpm |

Custom Boost with GPU High against Game in the running program (4400 / 3200, full fans, the cut at 98 °C never triggered). Work is blocks per second
of an integer loop with memory access:

| Load | Custom Boost | Game |
|---|---|---|
| 32 threads, 60-90 s | 16 915-19 183, 108 W, 97-100 °C | 19 809-20 464, 109-118 W, 95-96 °C |
| 8 threads, 45 s | 6788-7199, 114 W, 100 °C in 16 of 17 readings | 8113, 81 W, 87 °C |
| 1 thread, 10 s | 1319, 5.4 GHz, 91 °C | 1074, 4.3 GHz, 74 °C |
| GPU at 100% (WebGL) and 8 threads, 70 s | 6355, CPU 57 W and 93 °C, GPU 138 W and 81 °C | 5607, CPU 61 W and 84-89 °C, GPU 135 W and 77 °C |

With the graphics card loaded the controller holds the CPU at about 60 W in both cases. The CPU steps between them, measured with clock caps
3800 / 3200: Custom Medium holds 49-55 W, Custom High 88 W at first and then 60 W.

What the files of the installed Synapse 4 show for this model (read only, Synapse was not started): it offers Balanced, Silent, Custom (CPU Low,
Medium, High, Boost and GPU Low, Medium, High) and HyperBoost, which asks for the Razer cooling pad. It sends the mode and the fan setting to the
controller and keeps separate settings for mains and battery. We found no change of the Windows power plan, no clock caps and no reaction to
temperature that lowers the power. A separate Intel overclocking page can set power limits and a voltage offset when the user applies a profile.

## Overheat protection

`FanGuard` reads the sensors once a second in every mode.

| Condition | Reaction |
|---|---|
| CPU 84 °C or GPU 78 °C for 5 s | 4200 rpm |
| CPU 90 °C or GPU 83 °C, or still warm after 40 s | full speed |
| below those warm limits for 20 s | back to 4200 rpm |
| CPU below 78 °C and GPU below 74 °C for 20 s | back to the laptop's own control, or to the speed chosen by hand |
| CPU 95 °C for 5 s (98 °C in Game, it is meant to hold its clock) | clock caps 3800 / 2800 until 30 s below 82 °C. Game first drops to 4200 / 3200, and goes further down after 5 more seconds at 98 °C |

A speed chosen by hand (`Profile.Speeds`: 3500, 4000, 4500 rpm) is the lowest one: the steps above only raise it. Slower speeds are not
offered. Automatic fans already rest at 2500-3000 rpm, and if the program dies, the fans must stay fast. Auto with 4000 rpm under the
built-in load: 4200 rpm at 85 °C, full speed at 90 °C, 40 s after the load back to 4000.

The process runs at high priority. Without that it reacted 5-14 s late under full load.

## Laptop models

`Machine.Known` lists them. The model comes from the number in the BIOS, and the USB id of the controller tells twins apart. Only
the first row is measured, the rest is public research and nobody has checked it with this program.

| Laptop | Number | USB id | Modes besides balanced | CPU levels | Full fans |
|---|---|---|---|---|---|
| Blade 16 2023 | `RZ09-0483` | `029F` | silent, custom | 0-3 | full speed command |
| Blade 16 2026 | `RZ09-0581` | `02E0` | silent, custom | 0-2, not both 2 | fixed 5000 rpm, also in custom |
| Blade 18 2026 | `RZ09-0582` | `02E1` | silent, custom | 0-3 | fixed 5200 rpm, also in custom |
| Blade 16 2025 | `RZ09-0528` | `02C6` | silent, custom | 0-2, not both 2 | fixed 5000 rpm, also in custom |
| Blade 18 2025 | `RZ09-0529` | `02C7` | silent, custom | 0-3 | fixed 5200 rpm, also in custom |
| Blade 14 2025 | `RZ09-0530` | `02C5` | silent, custom | 0-2, not both 2 | fixed 5500 rpm |
| Blade 14 2024 | `RZ09-0508` | `02B6` | silent, custom | 0-3 | full speed command |
| Blade 16 2024 | `RZ09-0510` | `02B7` | silent, custom | 0-3 | full speed command |
| Blade 18 2024 | `RZ09-0509` | `02B8` | silent, custom | 0-3 | full speed command |
| Blade 14 2023 | `RZ09-0482` | `029D` | silent, custom | 0-2, not both 2 | full speed command |
| Blade 18 2023 | `RZ09-0484` | `02A0` | silent, custom | 0-3 | full speed command |
| Blade 15 2023 | `RZ09-0485` | `029E` | silent, custom | 0-3 | fixed 5200 rpm |
| Blade 14 2022 | `RZ09-0427` | `028C` | silent, custom | 0-3 | fixed 5400 rpm |
| Blade 15 2022 | `RZ09-0421` | `028A` | silent, custom | 0-3 | fixed 5200 rpm |
| Blade 17 2022 | `RZ09-0423` | `028B` | silent, custom | 0-3 | fixed 3800 rpm |
| Blade 14 2021 | `RZ09-0370` | `0270` | custom | 0-3 | fixed 5400 rpm |
| Blade 17 2021 | `RZ09-0406` | `0279` | custom | 0-3 | fixed 4300 rpm |
| Blade 15 2021 | `RZ09-0409` | `0276` | custom | 0-3 | fixed 5200 rpm |
| Blade 15 2021 | `RZ09-0367` | `026D` | custom | 0-3 | fixed 5300 rpm |
| Blade Pro 17 2021 | `RZ09-0368` | `026E` | custom | 0-3 | fixed 4300 rpm |
| Blade 15 2021 | `RZ09-0369` | `026F` | gaming | none | fixed 5400 rpm |
| Blade 15 2021 | `RZ09-0410` | `027A` | gaming | none | fixed 5400 rpm |
| Blade 15 2020 | `RZ09-0330` | `0253` | custom | 0-2 | fixed 5300 rpm |
| Blade 15 2020 | `RZ09-0328` | `0255` | silent, custom | 0-2, not both 2 | fixed 5500 rpm |
| Blade 15 2020 | `RZ09-0351` | `0268` | gaming | none | fixed 5200 rpm |
| Blade Pro 17 2020 | `RZ09-0329` | `0256` | custom | 0-2 | fixed 4300 rpm |
| Blade Stealth 2020 | `RZ09-03102` | `0252` | gaming | none | fixed 5500 rpm |
| Blade Stealth 2020 | `RZ09-0327` | `0259` | gaming | none | fixed 5500 rpm |
| Blade 15 2019 | `RZ09-0301` | `0245` | custom | 0-2 | fixed 5300 rpm |
| Blade 15 2019 | `RZ09-0313` | `024B` | custom | 0-2 | fixed 5300 rpm |
| Blade 15 Studio 2019 | `RZ09-03135` | `024D` | custom | 0-2 | fixed 5300 rpm |
| Blade 15 2019 | `RZ09-0300` | `0246` | gaming | none | fixed 5500 rpm |
| Blade 15 2019 | `RZ09-0288` | `023A` | gaming | none | fixed 5300 rpm |
| Blade Pro 17 2019 | `RZ09-0287` | `0234` | custom | 0-2 | fixed 5200 rpm |
| Blade Pro 17 2019 | `RZ09-0314` | `024C` | custom | 0-2 | fixed 5200 rpm |
| Blade Stealth 2019 | `RZ09-0310` | `024A` | gaming | none | fixed 5500 rpm |
| Blade Stealth 2019 | `RZ09-0281` | `0239` | gaming | none | fixed 5300 rpm |
| Blade 15 2018 | `RZ09-0238` | `0233` | gaming | none | fixed 5000 rpm |
| Blade 15 2018 | `RZ09-0238` | `0240` | gaming | none | fixed 5000 rpm |
| Blade 15 2018 | `RZ09-0270` | `023B` | gaming | none | fixed 5300 rpm |

What they have in common: the same USB report, command `0x0D02` for the mode and automatic or fixed fans, `0x0D01` for the fixed
speed, `0x0D07` for the CPU and GPU levels of custom mode. What differs is in the table, `Profile.For` turns it into settings:

- Calm: balanced, or silent in Quiet. Under load: custom with the CPU level one step lower in Auto than in Work and Game. Models
  without custom use gaming mode, only in Game.
- Clock caps are a share of the highest clock of the processor (`Machine.Turbo`): Quiet 58%, Auto 69%, Work 73%, Game 80%. Small
  cores get 58% in all modes but Quiet on Intel 12th to 14th generation, the same kind as on the measured laptop. Other small cores are
  limited only in Work, to 67%. An unknown processor gets no cap.
- Windows has one cap for each kind of cores. The big ones are the last kind: `PROCFREQMAX` where all cores are the same, `PROCFREQMAX1`
  with small cores, `PROCFREQMAX2` where there are three kinds.
- `FanGuard` uses only its last step there, full speed. Most models take a fixed speed only in balanced, so custom mode gives way
  until the laptop is cooler. The laptop reports its highest speed (`0x0D83`), and the program never sets less than the fans already do.
- The speed chosen by hand works where it doesn't take the power mode away (`Model.AnySpeed`): the models that obey it in custom mode and
  the ones without custom mode, 16 of 39. On the others its button is grey.
- A fan command that doesn't hold after all attempts is given up: `Machine.NoFanControl`, the laptop runs its own fans.
- On battery these models have modes of their own. The program gives the fans back and changes nothing.

On an untested model the program asks once (`untested.txt`), then `Laptop.Plausible` reads the modes on every start. A wrong answer turns
everything off: no writes to the controller, the power plan or processes. Missing temperature or fan speed is not an error.

Not included: Blades before 2018, which use older commands, and Razer Book 13.

Sources: [OpenBlade](https://github.com/OpenBladeProject/openblade-core) (modes, levels and fan ranges read from Razer Synapse), razer-ctl and
its forks, owners' reports there, [linuxhw/DMI](https://github.com/linuxhw/DMI) (which processor is in which model). Only facts were used, no code.

To test this path on a tested laptop, build a scratch copy with another first row in `Machine.Known`. Three such groups (2022, 2024, 2025)
ran on the author's laptop in every mode, calm, loaded and hot. That proves the program's logic, not the other laptops.

## Razer controller

- Temperatures: command `0x0D85` (reply: 2, CPU, GPU). Fan speed: `0x0D88`, in steps of 100 rpm. No admin rights needed.
- Full fan speed: `0x070F`. The controller obeys it only in custom mode. In balanced and silent it confirms the command and does
  nothing, so with full fans Auto runs as custom 1/X and Quiet as custom 0/0 (about 40 W).
- Fixed fan speed: `0x0D02` switches a fan to manual, `0x0D01` sets its speed, in every mode. Switch both fans first and set the speeds
  after that: the switch puts the other fan back to the default speed, and reading the target back does not show it. The range comes
  from `0x0D83`:

| Mode | Lowest | Default | Highest |
|---|---|---|---|
| balanced, silent | 2000 rpm | 3500 rpm | 5000 rpm |
| custom | 3900 rpm | 4400 rpm | 5200 rpm |

- The controller sometimes confirms a write and silently rolls it back. The mode is checked right after the write and every 10 s.

## Background processes

Windows keeps heavy processes without a window on slow cores, here 4-6 times slower. In every mode except Quiet the app lifts
that throttling from busy processes of the same user and restores it when they calm down. Child processes don't inherit
the setting, so it looks again every 2 s.

## NVIDIA idle power

If the global "Power management mode" of the driver is "Prefer maximum performance", the card took about 45 W at idle. After
`tools/gpu-power-mode.ps1 default` and a reboot it took about 30 W. The app itself never changes this setting.

## Window and updates

- The window is drawn by hand in units of 420 x 756 and scaled to the screen it is on (`Panel.Rescale`), so it stays sharp when it moves
  between screens. On a low screen it shrinks to fit. No text is smaller than 14 units.
- The line above "Start with Windows" stays empty until something needs attention: heat, battery, an error.
- Texts: English is the key and Russian stands next to it in the code (`L.T`), the other seven languages are rows of `src/Texts.cs`.
  A text without a row stays English. The window does not wrap or shrink text, so `blade-cli selftest` measures every text of every
  language against its place (`Texts.Misfit`), and `tools/release.sh` looks for a row for every text of the code.
- Chinese, Japanese and Korean words are drawn in the font of their language (`Faces.Of`), the numbers stay in Segoe UI.
  The Chinese is Simplified: a Windows in Traditional Chinese starts in English.
- "avg" next to the CPU watts in the window is the usual power under a full load, the same number as in README. It is not a limit, see below.
- The memory of the graphics card: the clock comes from NVML. NVML gives no memory temperature for laptop cards, so it comes from `nvapi64.dll`
  (call `0x65FE3AAD`, not documented by NVIDIA; number and sensor places as in [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)).
  Sensor 9 on RTX 30, 7 on RTX 40, 2 on RTX 50; older cards show only the clock. It turns red at 100 °C, the fans don't react to it.
- The drives: `IOCTL_STORAGE_QUERY_PROPERTY`, no admin rights, every 10 s and only while the window is open. A drive turns red at its own limit.
- `Updates` reads `releases/latest` of this repository 20 s after the start and once a day. Drafts and pre-releases are not
  offered. A tag must look like `v1.2.3`.
- Settings and the log are in `%LOCALAPPDATA%\BladeBoss`. If `mode.txt` lies next to the exe, that folder is used instead.
- The notice about other power programs comes up at every start until the user closes it once (`notice.txt`), also after an update.
  The program already works while it is open. On a laptop the program doesn't manage it is not shown.
- `assets/blade-boss.ico` comes from `blade-cli icon assets/blade-boss.ico`, the tray icon from the same `Logo.Draw`.

## Memory sticks and chipset (optional)

Windows does not give these temperatures to ordinary programs. Download "Source code (zip)" from the
[latest release](https://github.com/Sokol-Games-GmbH/blade-boss/releases/latest) and unpack it. In that folder
`powershell -ExecutionPolicy Bypass -File tools\sensors.ps1 install` asks for
admin rights once and adds three things: the [PawnIO](https://pawnio.eu) driver (open source, signed), the folder `C:\Program Files\Blade Boss`
and the task "Blade Boss sensors", which starts `blade-sensors.exe` when you sign in. `remove` takes the folder and the task away,
the driver is removed in Settings, Apps. The script downloads the driver from its own releases and checks the hashes.

- `src/Sensors.cs` is the only code here with admin rights. It reads every 2 s, sets nothing and puts the numbers into shared memory
  (`src/Board.cs`). The window stays an ordinary program.
- Memory sticks: a DDR5 stick has a chip with a thermometer (SPD5118) on the SMBus, addresses `0x50`-`0x57`, register `0x31`, a quarter of a degree.
  Two versions of the PawnIO module `SmbusI801` are installed, one works through memory, the other through ports. The first one that sees a stick is used.
  HWMonitor and CPU-Z can run at the same time, all wait for the same mutex.
- Chipset: the PawnIO module `IntelPCHThermal`, Intel only.
- The sticks turn red at 85 °C, the chipset at 90 °C. The fans don't react to them.
- When `blade-sensors.exe` does not run, the window shows the drives again after half a minute.
- Nothing shows up? `blade-sensors.exe probe file.txt`, started as admin, writes down what it sees. `last-problem.txt` in the folder has the last error.

## Code

- `src/BladeBoss.cs`: laptop, power, logic, command line. The version number is `App.Version` in this file.
- `src/Sensors.cs`, `src/Board.cs`: the optional part above.
- `src/Window.cs`: window and tray. Texts are pairs `L.T("en", "ru")`.
- `build.sh` uses the .NET Framework compiler from Windows, so the code is C# 5. `tools/release.sh` prepares the exe
  for a release.
- `bin/blade-cli.exe`: `status`, `set quiet|auto|work|game`, `limits`, `burn`, `modes`, `load`, `selftest`, `version`.
- Checks: `blade-cli selftest`, `tools/stress.sh`, `tools/levels.sh`, `tools/limits.sh`, `tools/caps.sh`, `tools/cooling-test.sh`.
  Close the tray app before the scripts in `tools/`.
