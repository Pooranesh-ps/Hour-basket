<#
.SYNOPSIS
Installs the built installer silently, checks what it set up, upgrades over it and uninstalls again.
.DESCRIPTION
Meant for a test machine: it changes the current user's TimeTrace installation.
#>
$ErrorActionPreference = "Stop"
$setup = Get-ChildItem "$PSScriptRoot\..\dist\installer\TimeTrace-Setup-*.exe" | Select-Object -First 1
$folder = "$env:LOCALAPPDATA\Programs\TimeTrace"
$data = "$env:LOCALAPPDATA\TimeTrace"
$run = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$hosts = "Google\Chrome", "Microsoft\Edge", "BraveSoftware\Brave-Browser", "Chromium", "Mozilla" |
    ForEach-Object { "HKCU:\Software\$_\NativeMessagingHosts\com.timetrace.host" }

function Assert($condition, $what) {
    if (-not $condition) {
        Get-CimInstance Win32_Process -Filter "Name like 'TimeTrace%'" | Format-List ProcessId, ParentProcessId, CommandLine, CreationDate | Out-Host
        Get-Content "$data\*.log", "$env:TEMP\timetrace-setup.log" -ErrorAction SilentlyContinue | Where-Object { $_ -notmatch "Dest file|Time stamp|Version of|Installing the file|Successfully installed" } | Select-Object -Last 60 | Out-Host
        throw "Failed: $what"
    }
    Write-Host "OK: $what"
}

function Install {
    $process = Start-Process $setup.FullName "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/TASKS=startup", "/LOG=$env:TEMP\timetrace-setup.log" -PassThru
    # Not -Wait: that would also wait for the tracker, which an update starts again.
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) { Assert $false "the installer finished in time" }
    if ($process.ExitCode -ne 0) { Get-Content "$env:TEMP\timetrace-setup.log" -Tail 40 }
    Assert ($process.ExitCode -eq 0) "the installer finished"
}

function Get-Tracker { Get-Process TimeTrace.Tracker -ErrorAction SilentlyContinue | Where-Object Path -like "$folder\*" }

Install
Assert (Test-Path "$folder\TimeTrace.exe") "the app is installed for this user"
Assert (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\TimeTrace.lnk") "it is in the Start menu"
Assert ((Get-ItemProperty $run).TimeTrace -eq "`"$folder\TimeTrace.Tracker.exe`"") "it starts at sign-in"
foreach ($key in $hosts) {
    $manifest = (Get-Item $key).GetValue("")
    $program = Join-Path (Split-Path $manifest) (Get-Content $manifest | ConvertFrom-Json).path
    Assert (Test-Path $program) "$key leads to the browser host"
}

Start-Process "$folder\TimeTrace.Tracker.exe"
Start-Sleep 4
Assert (Get-Tracker) "the installed tracker runs"
Assert (Test-Path "$data\timetrace.db") "it created its database"

$before = (Get-Tracker).Id
Install
Start-Sleep 3
Assert ((Get-Tracker) -and (Get-Tracker).Id -ne $before) "installing again replaced the running tracker and started it again"
Assert (Test-Path "$data\timetrace.db") "installing again kept the history"

Start-Process "$folder\unins000.exe" "/VERYSILENT", "/SUPPRESSMSGBOXES" -Wait
# The uninstaller finishes from a temporary copy of itself.
for ($i = 0; $i -lt 60 -and (Test-Path $folder); $i++) { Start-Sleep -Milliseconds 500 }
Assert (-not (Get-Tracker)) "uninstalling closed the tracker"
Assert (-not (Test-Path $folder)) "uninstalling removed every file"
Assert (-not ($hosts | Where-Object { Test-Path $_ })) "uninstalling removed the browser registration"
Assert (-not (Get-ItemProperty $run).TimeTrace) "uninstalling removed the sign-in entry"
Assert (Test-Path "$data\timetrace.db") "a silent uninstall kept the history"
