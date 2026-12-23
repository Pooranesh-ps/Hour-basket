<#
.SYNOPSIS
Builds dist\installer\HourBasket-Setup-<version>.exe. Needs Inno Setup 6.
#>
param([switch]$SkipPublish)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
if (-not $SkipPublish) { & "$PSScriptRoot\publish.ps1" }

$compiler = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) { throw "Inno Setup 6 is not installed. Run: winget install JRSoftware.InnoSetup" }

$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
& $compiler /Qp "/DVersion=$version" "$root\installer\HourBasket.iss"
if ($LASTEXITCODE -ne 0) { throw "Building the installer failed." }

# Lets people check that a download is complete and unchanged.
Get-ChildItem "$root\dist\installer\*.exe" | ForEach-Object {
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.Name)" | Set-Content "$($_.FullName).sha256" -Encoding ascii
}
Get-ChildItem "$root\dist\installer\*.exe" | ForEach-Object { Write-Host ("{0} ({1:N0} MB)" -f $_.FullName, ($_.Length / 1MB)) }
