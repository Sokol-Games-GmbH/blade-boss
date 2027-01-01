#!/usr/bin/env bash
# Builds the exe files with the compiler that ships with Windows. No SDK, no packages.
set -e
cd "$(dirname "$0")"
mkdir -p bin
CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
OPT="-nologo -optimize+ -platform:x64 -warn:4 -codepage:65001"
"$CSC" $OPT -target:exe -define:CLI '-out:bin\blade-cli.exe' 'src\BladeBoss.cs' 'src\Window.cs' 'src\Board.cs' 'src\Texts.cs'
"$CSC" $OPT -target:winexe '-win32icon:assets\blade-boss.ico' '-out:bin\BladeBoss.exe' 'src\BladeBoss.cs' 'src\Window.cs' 'src\Board.cs' 'src\Texts.cs'
# optional, see tools/sensors.ps1
"$CSC" $OPT -target:winexe '-out:bin\blade-sensors.exe' 'src\Sensors.cs' 'src\Board.cs'
ls -l bin/*.exe
