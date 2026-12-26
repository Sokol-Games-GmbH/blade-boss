![Blade Control](assets/banner.png)

# Blade Control

A small tray app that keeps my Razer Blade 16 quiet when I'm not doing much and gives it full power when I am.
It covers the parts of ThrottleStop and Razer Synapse that I actually used, and nothing else.

[<img src="assets/download.png" width="380" alt="Download BladeControl.exe for Windows">](https://github.com/Sokol-Games-GmbH/blade-control/releases/latest/download/BladeControl.exe)

It's one exe file. Download it, double-click it, and a green fan appears next to the clock. [How to start it](#how-to-start)

<img src="assets/window.png" width="420" alt="Blade Control window: CPU and GPU load, temperature, watts and clocks, a graph, four modes, GPU level and fans">

## Why I made it

I have owned several Razer Blades over the last few years. My Razer Blade 16 with an RTX 4090 died from overheating, and that
was a painful loss. I still bought the same laptop again, because I like it. This time I watch the temperature and don't let
it overheat.

For that I had to limit the cores and keep two programs running just to get the power settings right. So I wrote one program
with only the functions I need. It works well on my laptop, so I'm sharing it with everyone who has the same problem.

## How to start

1. Press the green button above. The green "Code" button at the top of GitHub downloads the source code, not the program.
2. Put `BladeControl.exe` somewhere it can stay, for example in Documents, and double-click it.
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
`%LOCALAPPDATA%\BladeControl`. Exit also removes the clock caps from the power plan. If you kill the process instead, the caps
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
differ a bit. The "max" next to the CPU watts in the window is the limit for such a short spike: 40 W in Quiet, 90 W in Auto,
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

Why the clock caps: without them one busy core on this CPU jumps to 5.3 GHz, takes up to 79 W and hits 96 °C with almost no
work done. The price is single-core speed. Compared with 5.3 GHz it can be up to 13% lower in Game and 25% lower in Auto.

## Supported laptops

The commands depend on the laptop model, not only on the processor, so I can't promise "every i7 and i9".

| Laptop | Status |
|---|---|
| Razer Blade 16 2023 (`RZ09-0483`), i9-13950HX | Works. Tested with an RTX 4090, this is the one I use |
| Razer Blade 16 2024 (`RZ09-0510`), i9 | Should work, not tested |
| Razer Blade 15 2022 (`RZ09-0421`), i7 and i9 | Should work, not tested |
| Razer Blade 17 2022 (`RZ09-0423`), i7 and i9 | Should work, not tested |
| Other models, including AMD Ryzen | Not yet. The app shows an error and doesn't touch power, fans or processes |

"Not tested" means that owners of these models use the same commands with other open source tools, but nobody has run this
program on them. It asks you first, then checks that the laptop answers as expected. If the answers look wrong, it changes
nothing. Watt limits are hidden there, because I only measured my own.

If you try it on one of them, please open an issue and tell me how it went. If your model isn't in the list, open an issue with the
model number from the bottom of the laptop (it starts with `RZ09-`), the CPU and the GPU.

## Known limits

- It has no undervolting, keyboard lighting, macros or battery charge limit. If you need those, keep Synapse or ThrottleStop.
- Clock caps and boost work only on mains power.
- I have not tested it properly after sleep and on battery.
- The fans need about 25 seconds to reach full speed (about 4900 rpm).

This program changes power and fan settings. It only ever forces the fans to high speeds and never uses the controller's
overclock step, but you use it at your own risk.

## Build

You don't need an SDK, the C# compiler that comes with Windows is enough. From Git Bash:

```bash
bash build.sh                 # bin/BladeControl.exe and bin/blade-cli.exe
./bin/blade-cli.exe selftest
```

How it works inside, with the measurements: [docs/how-it-works.md](docs/how-it-works.md).

## If you like it

Use it for free. If it made your Blade cooler, please leave a star, I'd be glad to see it.

## Credits and license

[MIT](LICENSE), Sokol Games GmbH. The Razer USB protocol facts come from
[razer-ctl](https://github.com/tdakhran/razer-ctl) by Tarek Dakhran (MIT), thank you. The list of other models comes from
its [fork by blauzim](https://github.com/blauzim/razer-ctl) (MIT) and from owners' reports there.

This is not a Razer product and it isn't affiliated with Razer Inc. Razer, Razer Blade and Razer Synapse are trademarks of
Razer Inc. ThrottleStop belongs to its author.
