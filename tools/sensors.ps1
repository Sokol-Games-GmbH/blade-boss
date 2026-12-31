# Temperatures of the memory sticks and of the chipset in the window. Optional: Windows does not give them to ordinary programs.
# Usage: powershell -ExecutionPolicy Bypass -File tools\sensors.ps1 [show|prepare|install|remove]
# install asks for admin rights once and adds three things to the computer:
#   1. the PawnIO driver (https://pawnio.eu, open source, signed), unless it is already there;
#   2. the folder "C:\Program Files\Blade Boss": blade-sensors.exe, built here from src\Sensors.cs, and three modules for the driver;
#   3. the task "Blade Boss sensors", which starts blade-sensors.exe with admin rights when you sign in.
# remove takes the task and the folder away. The driver stays because other programs may use it: Settings, Apps, PawnIO.
# prepare only downloads and builds, into bin\sensors.
param([ValidateSet('show', 'prepare', 'install', 'remove')][string]$Do = 'show', [string]$For = "$env:USERDOMAIN\$env:USERNAME")
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$root = Split-Path $PSScriptRoot; $box = Join-Path $root 'bin\sensors'; $place = Join-Path $env:ProgramFiles 'Blade Boss'; $task = 'Blade Boss sensors'
$driver = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO'
$from = 'https://github.com/namazso'
$files = @(
  @{ Name = 'PawnIO_setup.exe'; Url = "$from/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"; Sha = '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032' }
  @{ Name = 'modules.zip'; Url = "$from/PawnIO.Modules/releases/download/0.2.12/release_0_2_12.zip"; Sha = '09698897ce19b92f1043a2e322cfcf0b1fe823e0b576971b178a65244fb0af9d'; Take = @{ 'IntelPCHThermal.bin' = 'IntelPCHThermal.bin'; 'SmbusI801.bin' = 'SmbusI801.bin' } }
  @{ Name = 'modules-ports.zip'; Url = "$from/PawnIO.Modules/releases/download/0.2.9/release_0_2_9.zip"; Sha = '5eb25b128b0940c53c36418dc4f74fba66d5a80e6bf3d95eb0ae62f4d946222d'; Take = @{ 'SmbusI801.bin' = 'SmbusI801-ports.bin' } }
)

function Check($file, $sha) { if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $sha) { throw "$file is not the file this script was written for" } }

function Prepare {
  New-Item -ItemType Directory -Force $box | Out-Null
  [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
  foreach ($f in $files) { $to = Join-Path $box $f.Name; if (-not (Test-Path $to)) { Invoke-WebRequest $f.Url -OutFile $to -UseBasicParsing }; Check $to $f.Sha }
  $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
  & $csc -nologo -optimize+ -platform:x64 -warn:4 -codepage:65001 -target:winexe "-out:$box\blade-sensors.exe" "$root\src\Sensors.cs" "$root\src\Board.cs"
  if ($LASTEXITCODE) { throw 'blade-sensors.exe was not built' }
}

function Remove-Reader {
  if (Get-ScheduledTask $task -ErrorAction SilentlyContinue) { Stop-ScheduledTask $task; Unregister-ScheduledTask $task -Confirm:$false }
  Get-Process blade-sensors -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process $_ -Force; $_.WaitForExit(5000) | Out-Null }
  if (Test-Path $place) { Remove-Item $place -Recurse -Force }
}

function Install-Reader {
  Remove-Reader
  New-Item -ItemType Directory $place | Out-Null
  Copy-Item "$box\blade-sensors.exe" $place
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  foreach ($f in $files) { # checked again in a folder that only an admin can change
    $to = Join-Path $place $f.Name; Copy-Item (Join-Path $box $f.Name) $to; Check $to $f.Sha
    if ($f.Take) {
      $zip = [IO.Compression.ZipFile]::OpenRead($to)
      try { foreach ($e in $zip.Entries) { if ($f.Take[$e.Name]) { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $place $f.Take[$e.Name]), $true) } } } finally { $zip.Dispose() }
    } elseif (-not (Test-Path $driver)) {
      $p = Start-Process $to -ArgumentList '-install', '-silent' -Wait -PassThru
      "driver setup finished with code $($p.ExitCode)"
      if (-not (Test-Path $driver)) { throw 'the PawnIO driver was not installed' }
    }
    Remove-Item $to
  }
  $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -Priority 5
  Register-ScheduledTask $task -Description 'Reads the temperature of the memory sticks and of the chipset for the Blade Boss window' -Settings $settings `
    -Action (New-ScheduledTaskAction -Execute "$place\blade-sensors.exe") -Trigger (New-ScheduledTaskTrigger -AtLogOn -User $For) `
    -Principal (New-ScheduledTaskPrincipal -UserId $For -LogonType Interactive -RunLevel Highest) | Out-Null
  Start-ScheduledTask $task
}

function Show {
  'driver: ' + $(if (Test-Path $driver) { 'PawnIO ' + (Get-ItemProperty $driver).DisplayVersion } else { 'not installed' })
  'folder: ' + $(if (Test-Path $place) { (Get-ChildItem $place | ForEach-Object Name) -join ', ' } else { 'none' })
  $t = Get-ScheduledTask $task -ErrorAction SilentlyContinue; 'task: ' + $(if ($t) { $t.State } else { 'none' })
  if (Test-Path "$place\last-problem.txt") { 'last problem: ' + (Get-Content "$place\last-problem.txt" -Raw) }
}

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if ($Do -eq 'prepare' -or ($Do -eq 'install' -and -not $admin)) { Prepare }
if ($Do -in 'install', 'remove') {
  if ($admin) { if ($Do -eq 'install') { Install-Reader; Start-Sleep 4 } else { Remove-Reader } }
  else { Start-Process powershell.exe -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $Do -For `"$For`"" }
}
Show
