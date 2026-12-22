<#
.SYNOPSIS
Tells browsers where the TimeTrace browser host is, for the current user only.
.DESCRIPTION
The installer does this by itself. Use this script when running a build from dist\app.
.PARAMETER Folder
The folder with TimeTrace.BrowserHost.exe.
.PARAMETER Remove
Removes the registration.
#>
param([string]$Folder = "$PSScriptRoot\..\dist\app", [switch]$Remove)

$ErrorActionPreference = "Stop"
$name = "com.timetrace.host"
$browsers = [ordered]@{
    "Software\Google\Chrome"                = "chromium"
    "Software\Microsoft\Edge"               = "chromium"
    "Software\BraveSoftware\Brave-Browser"  = "chromium"
    "Software\Chromium"                     = "chromium"
    "Software\Mozilla"                      = "firefox"
}

foreach ($browser in $browsers.Keys) {
    $key = "HKCU:\$browser\NativeMessagingHosts\$name"
    if ($Remove) {
        if (Test-Path $key) { Remove-Item $key }
        continue
    }

    $manifest = Resolve-Path (Join-Path $Folder "native-host-$($browsers[$browser]).json")
    New-Item $key -Force | Out-Null
    Set-Item $key $manifest.Path
}

Write-Host $(if ($Remove) { "Removed." } else { "Registered $(Resolve-Path $Folder)." })
