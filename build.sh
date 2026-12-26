#!/usr/bin/env bash
# Builds both exe files with the compiler that ships with Windows. No SDK, no packages.
set -e
cd "$(dirname "$0")"
mkdir -p bin
CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
OPT="-nologo -optimize+ -platform:x64 -warn:4 -codepage:65001"
"$CSC" $OPT -target:exe -define:CLI '-out:bin\blade-cli.exe' 'src\BladeControl.cs' 'src\Window.cs'
"$CSC" $OPT -target:winexe '-win32icon:assets\blade-control.ico' '-out:bin\BladeControl.exe' 'src\BladeControl.cs' 'src\Window.cs'
ls -l bin/*.exe
