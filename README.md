![Blade Boss](assets/banner.png)

# Blade Boss

A small tray app that keeps a Razer Blade laptop quiet when you're not doing much and gives it full power when you are.
It covers the parts of ThrottleStop and Razer Synapse that I actually used, and nothing else.

[<img src="assets/download.png" width="380" alt="Download BladeBoss.exe for Windows">](https://github.com/Sokol-Games-GmbH/blade-boss/releases/latest/download/BladeBoss.exe)

It's one exe file. Download it, double-click it, and a green fan appears next to the clock. [How to start it](#how-to-start)

<img src="assets/window.png" width="420" alt="Blade Boss window: CPU and GPU load, temperature, watts and clocks, a graph, four modes, GPU level and fans">

## Why I made it

I have owned several Razer Blades over the last few years, and I like them a lot. Then my Blade 16 with an RTX 4090 overheated,
and its vapor chamber failed. That is the flat copper part that carries the heat away from the CPU and the GPU, and without it
the laptop can't cool itself.

Finding a new vapor chamber for the 4090 model turned out to be practically impossible. I tried to rework the old one, but in the
end I bought a second laptop, the same model with the same RTX 4090, used and working. I'm very happy with it.

It taught me one thing: if you want a laptop like this to last, you have to watch its temperature. For that I had to limit the
cores and keep two programs running just to get the power settings right. So I wrote one program with only the functions I need.
It works well on my laptop, so I'm sharing it for free with everyone who has the same problem.

## How to start

1. Press the green button above. The green "Code" button at the top of GitHub downloads the source code, not the program.
2. Put `BladeBoss.exe` somewhere it can stay, for example in Documents, and double-click it.
3. Windows may say "Windows protected your PC", because the exe isn't signed. Press "More info", then "Run anyway". If you don't
   trust it, read the code and build it yourself.
4. Close Razer Synapse and ThrottleStop and turn off their autostart, otherwise they will fight over the same settings.
   ThrottleStop limits stay in the CPU until a reboot, so restart the laptop.
5. Set the Windows power plan to Balanced. If you never changed it, it already is. To be sure, run
   `powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e` in a terminal.

A left click on the fan next to the clock opens the window, a right click opens the menu. If you don't see the fan, look under
the small arrow there. Turn on "Start with Windows" and you can forget about it.

**Update.** The app asks GitHub once a day whether there is a newer version, and shows a green "Update" button if there is.
You can also click the version number to check now. The button opens the download page, nothing is installed by itself.
Choose Exit in the tray menu, then replace the exe. The request is a plain page read, the app sends nothing about you or your laptop.

**Remove.** Turn off "Start with Windows", choose Exit in the tray menu, delete the exe and the folder
`%LOCALAPPDATA%\BladeBoss`. Exit also removes the clock caps from the power plan. If you kill the process instead, the caps
stay until you start the app and exit properly.

## What it does

You pick a mode and forget about it:

| Mode | When | CPU power under full load | P-core clock cap | CPU temperature under full load |
|---|---|---|---|---|
| Quiet | reading, video, night | about 30 W | 3.2 GHz | not measured |
| Auto | everyday use | about 60 W | 4.0 GHz | about 80 °C |
| Work | long heavy tasks: rendering, video export, compiling | 85-90 W | 4.4 GHz | 87-90 °C |
| Game | games and benchmarks, full CPU and GPU power | about 110 W | 4.6 GHz | 91-92 °C |

These are my own measurements on an i9-13950HX with an RTX 4090, with a steady load. Short spikes go higher, and yours will
differ. On another processor the clock caps are the same share of its highest clock. The "max" next to the CPU watts in the window is the limit for such a short spike: 40 W in Quiet, 90 W in Auto,
95 W in Work and 115 W in Game.

- Auto stays quiet and raises the power by itself when the CPU or GPU is busy for more than 10 seconds.
- The fans react to heat in every mode. At 84 °C they speed up, at 90 °C (83 °C for the GPU) they go to full speed at once,
  and they calm down when the laptop has cooled. If the CPU still stays at 95 °C, the app cuts the power for a while.
- You can switch the fans to full speed by hand in any mode, and choose one of three GPU power levels.
- The window shows load, temperature, watts and clocks of the CPU and the GPU, and the fan speed. The graph keeps the load of the
  last 10 minutes with the peak temperatures under it, so you can run a benchmark and look at the result afterwards.
- If something needs attention, a short message appears in the window: the laptop is hot, it runs on battery, or another program
  changes the mode.
- Work goes back to Auto after about 10 calm minutes. It also gives compilers normal priority.
- English and Russian. It follows the Windows language, or you can choose in the tray menu.

Why the clock caps: without them one busy core on my CPU jumps to 5.3 GHz, takes up to 79 W and hits 96 °C with almost no
work done. The price is single-core speed. Compared with 5.3 GHz it can be up to 13% lower in Game and 25% lower in Auto.

## Supported laptops

Razer Blade laptops from 2018 to 2026, with Intel Core i7, i9, Core Ultra 9 and AMD Ryzen. They all take the same basic commands
for power modes and fans.

**I have tested only one of them, my own.** The others are built in from public research, and nobody has checked them with this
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
- Watt limits are hidden, because I only measured my own.

If you try it, please [open an issue](https://github.com/Sokol-Games-GmbH/blade-boss/issues) and tell me how it went, good or bad.
If your model isn't in the list, send the model number from the bottom of the laptop (it starts with `RZ09-`), the CPU and the GPU.
On any other laptop the app shows an error and doesn't touch power, fans or processes.

## Known limits

- Only one laptop model is tested, see above.
- It has no undervolting, keyboard lighting, macros or battery charge limit. If you need those, keep Synapse or ThrottleStop.
- Clock caps and boost work only on mains power.
- I have not tested it properly after sleep and on battery.
- The fans need about 25 seconds to reach full speed (about 4900 rpm).

This program changes power and fan settings. It only ever forces the fans to high speeds and never uses the controller's
overclock step, but you use it at your own risk.

## Build

You don't need an SDK, the C# compiler that comes with Windows is enough. From Git Bash:

```bash
bash build.sh                 # bin/BladeBoss.exe and bin/blade-cli.exe
./bin/blade-cli.exe selftest
```

How it works inside, with the measurements: [docs/how-it-works.md](docs/how-it-works.md).

## If you like it

Use it for free. If it made your Blade cooler, please leave a star, I'd be glad to see it.

## Credits and license

[MIT](LICENSE), Sokol Games GmbH. The Razer USB protocol facts come from
[razer-ctl](https://github.com/tdakhran/razer-ctl) by Tarek Dakhran (MIT), thank you. Facts about the other
models come from the public research of [OpenBlade](https://github.com/OpenBladeProject/openblade-core), the razer-ctl forks by
[blauzim](https://github.com/blauzim/razer-ctl) and [sqmagellan](https://github.com/sqmagellan/razer-ctl), and
[linuxhw/DMI](https://github.com/linuxhw/DMI). No code was taken from them.

This is not a Razer product and it isn't affiliated with Razer Inc. Razer, Razer Blade and Razer Synapse are trademarks of
Razer Inc. ThrottleStop belongs to its author.
