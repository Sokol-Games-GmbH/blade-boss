# Changelog

## 1.5.0

- Seven more languages: German, French, Spanish, Portuguese, Chinese (Simplified), Japanese and Korean. The app follows the Windows language, or you choose one in the tray menu
- At the first start a short notice asks you to close the other programs that control the power and the fans, like Razer Synapse or ThrottleStop. It is shown once, also after an update

## 1.4.0

- A fan speed of your choice. The new button between AUTO and MAX holds 3500, 4000 or 4500 rpm, press it again for the next one. Each mode remembers it, and heat still raises the fans above it
- The first step of the overheat protection sets both fans to 4200 rpm. Before, one of them ran at the laptop's own 4400 rpm. This step no longer changes the power mode, so Quiet stays in its quiet one

## 1.3.0

- The graphics card shows the temperature of its memory and its clock. The temperature needs an RTX 30, 40 or 50 card and is checked on an RTX 4090 only
- The processor shows the temperature of the drives under it
- Optional: the temperature of the memory sticks (DDR5) and of the chipset in place of the drives. This needs the PawnIO driver and admin rights once, `tools/sensors.ps1` installs it. Checked on the Blade 16 2023 only

## 1.2.0

- A test in the window. TEST above the graph plays a fixed five-minute scenario of frames, like an active game that wants 240 frames a second. Then it shows the temperatures, the average FPS and the FPS in the worst moments, next to your previous runs
- The "avg" watts of the graphics card are measured again: 110 W in Quiet and Auto, 130, 145 and 165 W for Low, Mid and High in Work and Game
- Peak watts next to the peak temperatures under the graph
- For developers: `blade-cli load` runs the same load alone

## 1.1.3

- Fan speed on the graph is a dotted line, and calm fans lie low: 2500 rpm is the lowest grid line, 5000 rpm is the top

## 1.1.2

- The number next to the watts now says "avg": it is the usual power under load, not a limit. The clock keeps "max"
- The graph shows the fan speed as a white dashed line
- New check for developers: `blade-cli modes` loads every mode and compares it with the numbers in the window

## 1.1.1

- Game keeps its clock: the overheat cut waits for 98 °C instead of 95 °C
- README: how Blade Boss differs from Razer Synapse, with measurements

## 1.1.0

- Cooler Auto, Work and Game: new clock caps, also for the small cores. Under a load like compiling Auto takes about 65 W instead of up to 92 W for 4% of speed
- Game switches the graphics to High and the fans to full speed by itself, the other modes use Low and automatic fans. Change it by hand, each mode remembers
- "max" next to the CPU watts is now the power the mode holds, the same number as in README

## 1.0.0

First version.

- Quiet, Auto, Work and Game modes for Razer Blade laptops. Tested on the Blade 16 2023 (`RZ09-0483`)
- 39 more Razer Blade versions from 2018 to 2026, with Intel and AMD processors, can be tried after a question, not tested yet
- Fans react to CPU and GPU temperature in every mode, full speed by hand
- Three GPU power levels, remembered for each mode
- Window with load, watts, clocks, temperatures, fan speed and a 10-minute graph with peak temperatures
- Sharp on every screen, whatever its scale
- Update button when GitHub has a newer version
- English and Russian
