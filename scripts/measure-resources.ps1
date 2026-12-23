<#
.SYNOPSIS
Measures the memory and processor time of published builds while windows change.
.DESCRIPTION
Meant for a test machine. Every build in -Folders runs at the same time with its own empty history,
so they are compared under the same conditions. Nothing is written to the user's own history.
.EXAMPLE
./scripts/measure-resources.ps1 -Folders dist\app -Minutes 10
#>
param(
    [string[]]$Folders = @("$PSScriptRoot\..\dist\app"),
    [int]$Minutes = 5,
    [double]$SecondsBetweenChanges = 5,
    [switch]$SkipDashboard)

$ErrorActionPreference = "Stop"

function Start-Program($path, $data, [switch]$AsHost) {
    $start = [Diagnostics.ProcessStartInfo]::new($path)
    $start.UseShellExecute = $false
    $start.Environment["HOURBASKET_DATA"] = $data
    $start.RedirectStandardInput = $AsHost
    $start.RedirectStandardOutput = $AsHost
    $process = [Diagnostics.Process]::Start($start)

    # A browser reads every answer. Unread, they fill up after some minutes and everything waits.
    if ($AsHost) { $null = $process.StandardOutput.BaseStream.CopyToAsync([IO.Stream]::Null) }
    $process
}

# What a browser sends: the length of the message, then the message.
function Send-Tab($browserHost, $sequence, $domain) {
    $message = [Text.Encoding]::UTF8.GetBytes("{`"type`":`"tab`",`"sequence`":$sequence,`"domain`":`"$domain`"}")
    $stream = $browserHost.StandardInput.BaseStream
    $stream.Write([BitConverter]::GetBytes($message.Length), 0, 4)
    $stream.Write($message, 0, $message.Length)
    $stream.Flush()
}

function Get-Use($name, $process, $cpuBefore, $seconds) {
    $process.Refresh()
    [pscustomobject]@{
        Program = $name
        "CPU ms" = [math]::Round($process.TotalProcessorTime.TotalMilliseconds - $cpuBefore)
        "CPU % of one core" = [math]::Round(($process.TotalProcessorTime.TotalMilliseconds - $cpuBefore) / $seconds / 10, 3)
        "Private MB" = [math]::Round($process.PrivateMemorySize64 / 1MB, 1)
        "Working set MB" = [math]::Round($process.WorkingSet64 / 1MB, 1)
        Threads = $process.Threads.Count
        Handles = $process.HandleCount
    }
}

$programs = @()
$windows = @()
$shell = New-Object -ComObject WScript.Shell
try {
    foreach ($folder in $Folders) {
        $folder = (Resolve-Path $folder).Path
        $data = Join-Path $env:TEMP "hourbasket-measure-$([guid]::NewGuid().ToString('N'))"
        $programs += @{ Name = "Tracker      $folder"; Process = Start-Program "$folder\HourBasket.Tracker.exe" $data; Data = $data; Folder = $folder }
        Start-Sleep 3
        $programs += @{ Name = "Browser host $folder"; Process = Start-Program "$folder\HourBasket.BrowserHost.exe" $data -AsHost; Data = $data; IsHost = $true; Folder = $folder }
    }

    $windows = "charmap.exe", "notepad.exe" | ForEach-Object { Start-Process $_ -PassThru }
    Start-Sleep 5
    foreach ($program in $programs) {
        $program.Process.Refresh()
        if ($program.Process.HasExited) { throw "$($program.Name) closed with code $($program.Process.ExitCode)." }
        $program.Cpu = $program.Process.TotalProcessorTime.TotalMilliseconds
    }

    # One change of window and of website every five seconds is already busier than most people are.
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $step = 0
    $report = 1
    while ($clock.Elapsed.TotalMinutes -lt $Minutes) {
        $step++
        $null = $shell.AppActivate($windows[$step % $windows.Count].Id)
        foreach ($program in $programs | Where-Object IsHost) { Send-Tab $program.Process $step "site$($step % 40).example" }
        Start-Sleep $SecondsBetweenChanges
        if ($clock.Elapsed.TotalMinutes -ge $report) {
            Write-Host "After $report min:"
            $programs | ForEach-Object { Get-Use $_.Name $_.Process $_.Cpu $clock.Elapsed.TotalSeconds } | Format-Table -AutoSize | Out-String -Width 220 | Write-Host
            $report = [math]::Max($report + 1, $report * 2)
        }
    }

    Write-Host "After $Minutes min, $step changes:"
    $programs | ForEach-Object { Get-Use $_.Name $_.Process $_.Cpu $clock.Elapsed.TotalSeconds } | Format-Table -AutoSize | Out-String -Width 220 | Write-Host

    if (-not $SkipDashboard) {
        foreach ($program in $programs | Where-Object { -not $_.IsHost }) {
            $dashboard = Start-Program "$($program.Folder)\HourBasket.exe" $program.Data
            Start-Sleep 15
            Get-Use "Dashboard    $($program.Folder)" $dashboard 0 15 | Format-Table -AutoSize | Out-String -Width 220 | Write-Host
            if ($dashboard.HasExited) { throw "The dashboard closed with code $($dashboard.ExitCode)." }
            $dashboard.Kill()
        }
    }
}
finally {
    foreach ($process in @($programs.Process) + $windows) { if ($process -and -not $process.HasExited) { $process.Kill() } }
    Start-Sleep 1
    foreach ($program in $programs) { Remove-Item $program.Data -Recurse -Force -ErrorAction SilentlyContinue }
}
