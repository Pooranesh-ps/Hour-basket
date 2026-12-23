<#
.SYNOPSIS
Installs the built installer silently, checks what it set up, upgrades over it and uninstalls again.
.DESCRIPTION
Meant for a test machine: it changes the current user's HourBasket installation.
.PARAMETER Earlier
An installer from when HourBasket was called TimeTrace, to update from.
#>
param([string]$Earlier)

$ErrorActionPreference = "Stop"
$setup = Get-ChildItem "$PSScriptRoot\..\dist\installer\HourBasket-Setup-*.exe" | Select-Object -First 1
$folder = "$env:LOCALAPPDATA\Programs\HourBasket"
$data = "$env:LOCALAPPDATA\HourBasket"
$run = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$hosts = "Google\Chrome", "Microsoft\Edge", "BraveSoftware\Brave-Browser", "Chromium", "Mozilla" |
    ForEach-Object { "HKCU:\Software\$_\NativeMessagingHosts\com.hourbasket.host" }

function Assert($condition, $what) {
    if (-not $condition) {
        Get-CimInstance Win32_Process -Filter "Name like 'HourBasket%'" | Format-List ProcessId, ParentProcessId, CommandLine, CreationDate | Out-Host
        Get-Content "$data\*.log", "$env:TEMP\hourbasket-setup.log" -ErrorAction SilentlyContinue | Where-Object { $_ -notmatch "Dest file|Time stamp|Version of|Installing the file|Successfully installed" } | Select-Object -Last 60 | Out-Host
        throw "Failed: $what"
    }
    Write-Host "OK: $what"
}

function Install($file = $setup.FullName, $tasks = "startup") {
    $process = Start-Process $file "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/TASKS=$tasks", "/LOG=$env:TEMP\hourbasket-setup.log" -PassThru
    # Not -Wait: that would also wait for the tracker, which an update starts again.
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) { Assert $false "the installer finished in time" }
    if ($process.ExitCode -ne 0) { Get-Content "$env:TEMP\hourbasket-setup.log" -Tail 40 }
    Assert ($process.ExitCode -eq 0) "the installer finished"
}

function Get-Tracker { Get-Process HourBasket.Tracker -ErrorAction SilentlyContinue | Where-Object Path -like "$folder\*" }

Install
Assert (Test-Path "$folder\HourBasket.exe") "the app is installed for this user"
Assert (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\HourBasket.lnk") "it is in the Start menu"
Assert ((Get-ItemProperty $run).HourBasket -eq "`"$folder\HourBasket.Tracker.exe`"") "it starts at sign-in"
foreach ($key in $hosts) {
    $manifest = (Get-Item $key).GetValue("")
    $program = Join-Path (Split-Path $manifest) (Get-Content $manifest | ConvertFrom-Json).path
    Assert (Test-Path $program) "$key leads to the browser host"
}

Start-Process "$folder\HourBasket.Tracker.exe"
Start-Sleep 4
Assert (Get-Tracker) "the installed tracker runs"
Assert (Test-Path "$data\hourbasket.db") "it created its database"

$before = (Get-Tracker).Id
Remove-ItemProperty $run HourBasket # As Settings does.
Install
Start-Sleep 3
Assert ((Get-Tracker) -and (Get-Tracker).Id -ne $before) "installing again replaced the running tracker and started it again"
Assert (Test-Path "$data\hourbasket.db") "installing again kept the history"
Assert (-not (Get-ItemProperty $run).HourBasket) "installing again did not turn on starting at sign-in"

Start-Process "$folder\unins000.exe" "/VERYSILENT", "/SUPPRESSMSGBOXES" -Wait
# The uninstaller finishes from a temporary copy of itself.
for ($i = 0; $i -lt 60 -and (Test-Path $folder); $i++) { Start-Sleep -Milliseconds 500 }
Assert (-not (Get-Tracker)) "uninstalling closed the tracker"
Assert (-not (Test-Path $folder)) "uninstalling removed every file"
Assert (-not ($hosts | Where-Object { Test-Path $_ })) "uninstalling removed the browser registration"
Assert (-not (Get-ItemProperty $run).HourBasket) "uninstalling removed the sign-in entry"
Assert (Test-Path "$data\hourbasket.db") "a silent uninstall kept the history"


if ($Earlier) {
    $folder = "$env:LOCALAPPDATA\Programs\TimeTrace"
    Install $Earlier
    Start-Process "$folder\TimeTrace.Tracker.exe"
    Start-Sleep 6
    Assert (Test-Path "$env:LOCALAPPDATA\TimeTrace\timetrace.db") "TimeTrace is installed and has a history"
    Remove-Item $data -Recurse

    Install -tasks ""
    Start-Sleep 5
    Assert (Get-Tracker) "HourBasket replaced TimeTrace and went on tracking"
    Assert ((Test-Path "$data\hourbasket.db") -and -not (Test-Path "$env:LOCALAPPDATA\TimeTrace")) "the history moved"
    $atSignIn = Get-ItemProperty $run
    Assert ($atSignIn.HourBasket -eq "`"$folder\HourBasket.Tracker.exe`"" -and -not $atSignIn.TimeTrace) "it still starts at sign-in"
    Assert (-not (Get-ChildItem $folder -Recurse -Filter "*TimeTrace*")) "no file has the old name"
    Assert (-not (Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs" -Filter "TimeTrace*")) "the old Start menu entry is gone"
    Assert (-not ($hosts | Where-Object { Test-Path $_.Replace("hourbasket", "timetrace") })) "the old browser registration is gone"
    Assert (-not ($hosts | Where-Object { -not (Test-Path $_) })) "browsers find the new one"
    $entries = @(Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*" | Where-Object DisplayName -match "TimeTrace|HourBasket")
    Assert ($entries.Count -eq 1 -and $entries[0].DisplayName -eq "HourBasket") "Windows lists one app, HourBasket"
}
