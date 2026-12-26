![Blade Control](assets/banner.png)

# Blade Control

A small tray app that keeps my Razer Blade 16 quiet when I'm not doing much and gives it full power when I am.
It covers the parts of ThrottleStop and Razer Synapse that I actually used, and nothing else.

Free, with no installer, driver, account or admin rights.

<img src="assets/window.png" width="360" alt="Blade Control window: load, watts, clocks and temperatures, four modes, GPU level and fans">

## Why I made it

I have used the Razer Blade 16 for several generations, and heat was a problem on every one of them. I had to limit the
cores, watch the temperatures and keep two programs running just to get the power settings right.

So I wrote one program for myself with only the functions I need. It works well on my laptop, so I'm sharing it.

## What it does

You pick a mode and forget about it:

| Mode | When | CPU power under full load | P-core clock cap | CPU temperature under full load |
|---|---|---|---|---|
| Quiet | reading, video, night | about 30 W | 3.2 GHz | not measured |
| Auto | everything else | about 60 W | 4.0 GHz | about 80 °C |
| Build | long compiles | 85-90 W | 4.4 GHz | 87-90 °C |
| Maximum | benchmarks, rendering | about 110 W | 4.6 GHz | 91-92 °C |

These are my own measurements on an i9-13950HX with an RTX 4090. Yours will differ a bit.

- Auto stays quiet and raises the power by itself when the CPU or GPU is busy for more than 10 seconds.
- The fans react to heat in every mode. At 84 °C they speed up, at 90 °C (83 °C for the GPU) they go to full speed at once,
  and they calm down when the laptop has cooled. If the CPU still stays at 95 °C, the app cuts the power for a while.
- You can switch the fans to full speed by hand in any mode, and choose one of three GPU power levels.
- The window shows load, watts, clocks, temperatures and fan speed. The graph keeps the last 10 minutes with the peaks,
  so you can run a benchmark and look at the result afterwards.
- Build mode gives compilers normal priority, times the build and goes back to Auto when nothing has been building for 10 minutes.
- English and Russian. It follows the Windows language, or you can choose in the tray menu.

Why the clock caps: without them one busy core on this CPU jumps to 5.3 GHz, takes up to 79 W and hits 96 °C with almost no
work done. The price is single-core speed. Compared with 5.3 GHz it can be up to 13% lower in Maximum and 25% lower in Auto.

## Supported laptops

| Laptop | Status |
|---|---|
| Razer Blade 16 2023 (`RZ09-0483`), i9-13950HX, RTX 4090 | Works. This is the one I use |
| Razer Blade 16 2023 with another GPU | Should work, not tested. The GPU watt limits in the window will be off |
| Any other laptop | Not supported. The app shows an error and doesn't touch power, fans or processes |

I may add other Razer models later. If you want yours, open an issue with the model number from the bottom of the laptop
(it starts with `RZ09-`), the CPU and the GPU.

## Install

1. Download the zip from [Releases](../../releases) and unpack it into any folder you can write to. The settings and the log
   are stored next to the exe.
2. Close Razer Synapse and ThrottleStop and turn off their autostart, otherwise they will fight over the same settings.
   ThrottleStop limits stay in the CPU until a reboot, so restart the laptop.
3. Set the Windows power plan to Balanced: `powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e`
4. Run `BladeControl.exe`. A left click on the tray icon opens the window, a right click opens the menu.

The exe isn't signed, so Windows SmartScreen may warn you. If you don't trust it, read the code and build it yourself.

To remove it, turn off "Start with Windows", choose Exit in the tray menu and delete the folder. Exit also removes the clock
caps from the power plan. If you kill the process instead, the caps stay until you start the app and exit properly.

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
[razer-ctl](https://github.com/tdakhran/razer-ctl) by Tarek Dakhran (MIT), thank you.

This is not a Razer product and it isn't affiliated with Razer Inc. Razer, Razer Blade and Razer Synapse are trademarks of
Razer Inc. ThrottleStop belongs to its author.
