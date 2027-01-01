![Blade Boss](assets/banner.png)

# Blade Boss

A free control center for your Razer Blade: temperatures, power and fans in one small window. It keeps the laptop from overheating
in games and makes it much quieter the rest of the time.

[<img src="assets/download.png" width="380" alt="Download BladeBoss.exe for Windows">](https://github.com/Sokol-Games-GmbH/blade-boss/releases/latest/download/BladeBoss.exe)

The app speaks nine languages: English, Русский, Deutsch, Français, Español, Português, 中文, 日本語 and 한국어.

I have used Razer Blades for many years. They are powerful, very well made premium laptops in a stylish, very thin aluminium case.
And they have always had the same problem: all that expensive hardware runs into heat.

After 15-20 minutes of a game the case is burning hot, the processor is at 100 °C and it starts to throttle. The standard Razer
Synapse sets a mode, but as far as I could find, it doesn't lower the power after that. Nothing happens until the processor
itself drops its clocks. That spoils the game: the FPS jumps and the picture stutters. You notice it most in games that need
concentration, like Counter-Strike.

The processor isn't the only hot part. On my Blade 16 in Quiet mode, with the graphics card at 7%, the chipset is at 77 °C, as hot as
the processor, and the graphics memory is at 80 °C, 15 degrees hotter than the graphics card itself. With laptops this hot you want to
see the temperature of every part in one place, and to do something about it right there.

Usually that takes three programs: Synapse for the modes, ThrottleStop for the clocks and the voltage, and HWMonitor or something
like it for the sensors. It works, but it's a hassle.

Blade Boss is one program instead, made only for the Razer Blade. The window shows the processor, the graphics card, its memory and
the drives, or the memory sticks and the chipset if you turn them on. Right below you choose the mode, the graphics power and the fans.
The fans speed up by themselves when the processor or the graphics card gets hot. For heat, power and noise it replaces Synapse,
ThrottleStop and the sensor programs.

It also works differently. It limits the clocks from the start and watches the CPU and GPU temperature all the time. If the
processor still gets too hot, it lowers the clocks a little without waiting for the throttling. In my games that means a smooth,
even FPS for a small loss of peak power.

There are also Auto and Quiet modes for everyday work. The laptop gets much quieter, I can hardly hear it, and I can work on it all
day.

I made this program and put it here for free. If you need it, give it a try and
[leave a comment](https://github.com/Sokol-Games-GmbH/blade-boss/issues). If you like it, leave a star.

Good luck, everyone!<br>
Sokol Games

<img src="assets/window.png" width="420" alt="Blade Boss window: CPU and GPU load, temperature, watts and clocks, temperatures of the memory and the chipset, a graph, four modes, GPU level and fans">

## One window instead of three programs

| What you need | Usually | In Blade Boss |
|---|---|---|
| Modes and fans | Razer Synapse | four modes, the graphics level, automatic fans, a speed of your choice or full speed with one button |
| Clock limits against the heat | ThrottleStop | built into every mode, nothing to tune |
| Temperatures | HWMonitor or another sensor program | processor, graphics card, graphics memory and drives; memory sticks and chipset with an [optional driver](docs/how-it-works.md#memory-sticks-and-chipset-optional) |

Undervolting, keyboard lighting and macros are not here, see [known limits](#known-limits).

## How it differs from Razer Synapse

A Razer Blade is a very thin laptop. All the power of an i9 and an RTX 4090 comes down to what the cooling system, the vapor
chamber, can carry away.

The top settings in Synapse give the laptop everything it can take. That looks good in benchmarks, but in our experience you can't
really play like that. After 15-20 minutes the case is warm through, the CPU sits at 100 °C and slows itself down, and the
game starts to stutter. We looked through the Synapse files and found nothing that lowers the power when the laptop gets hot.

For playing, a steady temperature below that limit matters more than peak numbers. So Game in Blade Boss uses the same top power
setting of the laptop, but caps the clocks, runs the fans at full speed from the start and steps in only at 98 °C. The CPU stays
around 95 °C. In our heaviest test it touched 98-99 °C, and there Blade Boss lowered the power, before the 100 °C limit Intel sets for
this processor.

Two more things are simpler here. You don't have to pick power values yourself: there are four modes, and each has sensible limits.
And you can turn the fans to full speed in any mode, also in Quiet and Auto, with one button, and the mode remembers it. In
Synapse we found that switch only in the Custom mode. Between automatic and full there are three more speeds: 3500, 4000 and 4500 rpm.

What we measured on our Blade 16 (i9-13950HX, RTX 4090): the top setting in Synapse (Custom, CPU Boost, GPU High, automatic fans)
against Game in Blade Boss.

| Load | Top setting in Synapse | Game in Blade Boss |
|---|---|---|
| All cores busy, 60-90 s | 97-100 °C, 108 W | 95-96 °C, 109-118 W, 7-20% more work done |
| 8 busy threads, 45 s | 100 °C almost all the time, 114 W | 87 °C, 81 W, 13% more work done |
| Graphics card at 100% and 8 busy threads | CPU 93 °C, GPU 81 °C | CPU 84-89 °C, GPU 77 °C, 12% less CPU work, about the same GPU power |
| One busy thread, 10 s | 5.4 GHz, 91 °C | 4.3 GHz, 74 °C, 19% slower |
| The built-in frame test, 5 minutes, two and four runs | 154-155 FPS, worst moments 99-110 FPS, 100 °C | 137-160 FPS, worst moments 67-121 FPS, 98-99 °C |
| Fans under load | about 4100 rpm | about 4900 rpm, full speed |

Under a long heavy load Game does the same work or more, at a lower temperature. Short single-core bursts are slower, and so is
the CPU side while the graphics card is fully loaded. In the built-in frame test the two give about the same frame rate,
the runs differ more from each other than the modes do, and Game is 1-2 °C cooler. In our experience, over many hours in many games, the frame rate stays within
about 7% of the top setting, and that difference lasts only the first 15-20 minutes, until the laptop warms up.

For this test Synapse was closed and we set the laptop's own modes directly, the same ones Synapse selects. Synapse also has a
maximum fan speed switch, we haven't compared with it turned on. More numbers are in
[docs/how-it-works.md](docs/how-it-works.md#the-laptops-own-modes-and-synapse).

## Why we made it

We are game developers at Sokol Games. We use Razer Blade laptops a lot and we love them, but they really do run hot.

One of our leads had a Blade 16 with an RTX 4090. It overheated and died: the vapor chamber failed, the part that carries the
heat away from the CPU and the GPU. Anyone who has faced this knows that a new vapor chamber for these laptops is almost
impossible to find, so we couldn't repair it. The RTX 5090 models have the same problem, they run very hot too.

We used to keep them cool with two programs: ThrottleStop for undervolting, and Razer Synapse to limit the power in games and at
work. Then we made one small program of our own that manages the power and the fans, with sensible limits for work and for games.

We are releasing it for free, just for the community, for enthusiasts like us who use these laptops and like them.

## How to start

1. Download `BladeBoss.exe` and put it anywhere you like, on the desktop or in a folder.
2. Close Razer Synapse and ThrottleStop if you use them, and turn off their autostart. After ThrottleStop, restart the laptop.
3. Double-click `BladeBoss.exe`. A green fan appears next to the clock, click it to open the window.
   The first time a short notice reminds you of step 2.
4. Turn on "Start with Windows", and the program will start by itself.
5. Want to see the memory sticks and the chipset too? This part is optional and needs a driver. Download "Source code (zip)" from the
   [latest release](https://github.com/Sokol-Games-GmbH/blade-boss/releases/latest), unpack it, open PowerShell in that folder and run
   `powershell -ExecutionPolicy Bypass -File tools\sensors.ps1 install`. Windows asks for admin rights once. It reads DDR5 sticks and
   Intel chipsets, and we have checked it only on our Blade 16.
   [What it adds and how to remove it](docs/how-it-works.md#memory-sticks-and-chipset-optional).

If Windows says "Windows protected your PC", press "More info", then "Run anyway". The exe isn't signed.

To update, choose Exit in the tray menu and replace the exe. To remove the program, turn off "Start with Windows", choose Exit
and delete the exe. Always close it with Exit, because that also removes its clock limits from Windows.

## What it does

You pick a mode and forget about it:

| Mode | When | CPU power under full load | P-core clock cap | CPU temperature under full load |
|---|---|---|---|---|
| Quiet | reading, video, night | about 30 W | 3.2 GHz | about 75 °C |
| Auto | everyday use, turn it on and forget | about 60 W | 3.8 GHz | about 80 °C |
| Work | long heavy tasks: rendering, video export, compiling | about 90 W | 4.0 GHz | about 88 °C |
| Game | games: graphics on High, fans at full speed | about 110 W | 4.4 GHz | about 95 °C |

We measured this on an i9-13950HX with an RTX 4090, with all cores busy for a minute. Yours will differ. On another
processor the clock caps are the same share of its highest clock. The "avg" next to the watts in the window is
the same number as here. It is the usual power under a full load, not a limit: the app limits the clocks, and the watts depend on the task.
In our tests Auto took 59-71 W, Work 63-105 W and Game 80-121 W. The first seconds can go higher, up to about 90 W in Auto and
130 W in Game.

- Auto stays quiet and raises the power by itself when the CPU or GPU is busy for more than 10 seconds.
- The fans react to heat in every mode. At 84 °C they speed up, at 90 °C (83 °C for the GPU) they go to full speed at once,
  and they calm down when the laptop has cooled. If the CPU still stays at 95 °C, the app cuts the power for a while.
  Game keeps its clock longer and gives way only at 98 °C.
- Game switches the graphics to High and the fans to full speed by itself. The other modes start with Low and automatic fans.
- You can change the fans and the GPU power level by hand in any mode, and each mode remembers your choice.
- The fan button with a number holds 3500, 4000 or 4500 rpm, press it again for the next speed. It is the lowest speed: if the laptop
  gets hot, the fans still go higher, and come back when it has cooled. In Work, in Game and under a long load the laptop itself
  doesn't go below 3900 rpm with a fixed speed, so 3500 means 3900 there. The button is grey on the models where a fixed speed would
  cost you the power mode.
- The window shows load, temperature, watts and clocks of the CPU and the GPU, and the fan speed.
  Under the GPU is its memory, which can be hotter than the GPU itself, even at rest. Under the CPU are the drives. With an optional driver
  the memory sticks and the chipset take their place, see [how it works](docs/how-it-works.md#memory-sticks-and-chipset-optional). The graph keeps the load and
  the fan speed of the last 10 minutes with the peak temperatures and watts under it, so you can run a benchmark and look at the result afterwards.
- A test is built in. Press TEST above the graph, and for five minutes the app plays a fixed scenario of frames, like an active
  game that wants 240 frames a second, more than our Blade 16 gives, so the FPS shows what the laptop can do. Every frame is the same work for the processor and the graphics card, heavier and lighter
  scenes go in three laps. Then the app shows the hottest temperatures, the average FPS and the FPS in the worst moments ("FPS ↓"), with what you have set. Your two previous runs stay under it in grey. Change the mode or the graphics level,
  run it again and compare. Nothing is drawn, it is a calculation, so a real game will give other numbers.
- If something needs attention, a short message appears in the window: the laptop is hot, it runs on battery, or another program
  changes the mode.
- Work goes back to Auto after about 10 calm minutes. It also gives compilers normal priority.
- Nine languages: English, Russian, German, French, Spanish, Portuguese, Chinese, Japanese and Korean. It follows the Windows language,
  or you can choose in the tray menu.

<img src="assets/test.png" width="420" alt="Test result: CPU and GPU temperature, FPS and FPS in the worst moments, the last run in white and the one before in grey">

Why the clock caps: without them one busy core on our test CPU jumps to 5.3 GHz, takes up to 79 W and hits 96 °C with almost no
work done. The price is single-core speed. Compared with 5.3 GHz it is about 19% lower in Game and 28% lower in Auto.

## Supported laptops

Razer Blade laptops from 2018 to 2026, with Intel Core i7, i9, Core Ultra 9 and AMD Ryzen. They all take the same basic commands
for power modes and fans.

**We have tested only one of them, the Blade 16 with an RTX 4090.** The others are built in from public research, and nobody has checked them with this
program yet.

| Year | Laptops | Processors |
|---|---|---|
| 2026 | Blade 16, Blade 18 | Core Ultra 9 |
| 2025 | Blade 14, Blade 16 | Ryzen AI 9 |
| 2025 | Blade 18 | Core Ultra 9 275HX |
| 2024 | Blade 14 | Ryzen 9 8945HS |
| 2024 | Blade 16, Blade 18 | i9-14900HX |
| 2023 | **Blade 16 (`RZ09-0483`), tested** | i9-13950HX |
| 2023 | Blade 15, Blade 18 | i7-13800H, i9-13950HX, i9-13980HX |
| 2023 | Blade 14 | Ryzen 9 7940HS |
| 2022 | Blade 15, Blade 17 | i7-12800H, i9-12900H |
| 2022 | Blade 14 | Ryzen 9 6900HX |
| 2021 | Blade 15, Blade 17, Blade Pro 17 | i7-10750H, i7-10875H, i7-11800H, i9-11900H |
| 2021 | Blade 14 | Ryzen 9 5900HX |
| 2020 | Blade 15, Blade Pro 17, Blade Stealth 13 | i7-10750H, i7-10875H, i7-1065G7, i7-1165G7 |
| 2018-2019 | Blade 15, Blade Pro 17, Blade Stealth 13 | i7-8750H, i7-9750H, i7-8565U, i7-1065G7 |

The laptop model decides, not the processor, so another processor in the same model is fine too. Exact model numbers are in
[docs/how-it-works.md](docs/how-it-works.md#laptop-models).

What happens on an untested model:

- The app asks you first, then checks that the laptop answers as expected. If the answers look wrong, it changes nothing.
- It uses only the modes that this model has. Older ones have no GPU levels, and some don't report fan speed or CPU temperature.
  Without a CPU temperature the app speeds up the fans only for a hot GPU, and the laptop looks after the CPU itself.
- When it's hot, it turns the fans to full speed. If the laptop doesn't obey, it leaves the fans to the laptop.
- Watt limits are hidden, because we only measured the tested one.

Try it and [leave a comment](https://github.com/Sokol-Games-GmbH/blade-boss/issues) about how it went, good or bad. Fixes are welcome too.
If your model isn't in the list, send the model number from the bottom of the laptop (it starts with `RZ09-`), the CPU and the GPU.
On any other laptop the app shows an error and doesn't touch power, fans or processes.

## Known limits

- Only one laptop model is tested, see above.
- It has no undervolting, keyboard lighting, macros or battery charge limit. If you need those, keep Synapse or ThrottleStop.
- Clock caps and boost work only on mains power.
- We have not tested it properly after sleep and on battery.
- The Windows power plan should be Balanced, which is the default.
- Once a day the app asks GitHub whether there is a newer version. It sends nothing about you or your laptop.
- The fans need about 25 seconds to reach full speed (about 4900 rpm).

This program changes power and fan settings. It only ever forces the fans to high speeds and never uses the controller's
overclock step, but you use it at your own risk.

## Build

You don't need an SDK, the C# compiler that comes with Windows is enough. From Git Bash:

```bash
bash build.sh                 # bin/BladeBoss.exe and bin/blade-cli.exe
./bin/blade-cli.exe selftest
./bin/blade-cli.exe modes     # loads every mode of the running app for a while and checks clocks, watts and temperature
```

How it works inside, with the measurements: [docs/how-it-works.md](docs/how-it-works.md).

## If you like it

Use it for free. If it made your Blade cooler, please leave a star.

## Credits and license

[MIT](LICENSE), Sokol Games GmbH. The Razer USB protocol facts come from
[razer-ctl](https://github.com/tdakhran/razer-ctl) by Tarek Dakhran (MIT), thank you. Facts about the other
models come from the public research of [OpenBlade](https://github.com/OpenBladeProject/openblade-core), the razer-ctl forks by
[blauzim](https://github.com/blauzim/razer-ctl) and [sqmagellan](https://github.com/sqmagellan/razer-ctl), and
[linuxhw/DMI](https://github.com/linuxhw/DMI). No code was taken from them.

This is not a Razer product and it isn't affiliated with Razer Inc. Razer, Razer Blade and Razer Synapse are trademarks of
Razer Inc. ThrottleStop belongs to its author.
