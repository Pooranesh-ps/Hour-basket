<#
.SYNOPSIS
Installs trial packages, checks what works from inside a package, updates and uninstalls.
.DESCRIPTION
Only for a disposable test machine: it trusts a certificate made for this run.
Every result is printed. A check that fails does not stop the ones after it.
#>
$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$aliases = "$env:LOCALAPPDATA\Microsoft\WindowsApps"
$name = "TimeTrace.Trial"
$failed = 0

function Check($what, [scriptblock]$condition) {
    $result = try { [bool](& $condition) } catch { Write-Host "  $_"; $false }
    if (-not $result) { $script:failed++ }
    Write-Host "$(if ($result) { 'OK' } else { 'FAILED' }): $what"
}

function Wait-Until([scriptblock]$condition, $seconds = 20) {
    for ($i = 0; $i -lt $seconds * 2; $i++) { if (& $condition) { return $true }; Start-Sleep -Milliseconds 500 }
    $false
}

function Get-Program($program) { Get-Process $program -ErrorAction SilentlyContinue | Where-Object Path -like "*\WindowsApps\$name*" }

function Get-Registration($browser) { (Get-Item "HKCU:\Software\$browser\NativeMessagingHosts\com.timetrace.host" -ErrorAction SilentlyContinue)?.GetValue("") }

# The usual desktop tests, run against the package. The data has to be outside AppData to be seen from here.
function Test-Package($methods) {
    $temp = $env:TEMP
    $env:TIMETRACE_APP = "$aliases\$family"
    $env:TIMETRACE_PACKAGED = "1"
    $env:TMP = $env:TEMP = (New-Item C:\tt -ItemType Directory -Force).FullName
    & "$aliases\TimeTrace.Tracker.exe" --quit
    Start-Sleep 2
    foreach ($method in $methods) {
        Write-Host "-- $method"
        & "$root\tests\TimeTrace.DesktopTests\bin\Release\net10.0-windows\TimeTrace.DesktopTests.exe" -showLiveOutput -method $method
        if ($LASTEXITCODE -ne 0) { $script:failed++ }
    }
    $env:TMP = $env:TEMP = $temp
}

function Remove-Trial {
    Get-AppxPackage $name | Remove-AppxPackage
    Start-Sleep 2
}

$certificate = New-SelfSignedCertificate -Type Custom -Subject "CN=TimeTrace Trial" -KeyUsage DigitalSignature `
    -CertStoreLocation Cert:\CurrentUser\My -TextExtension "2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}"
$file = "$env:TEMP\trial.cer"
[IO.File]::WriteAllBytes($file, $certificate.RawData)
Import-Certificate $file -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null

$build = "$root\scripts\build-msix.ps1"
& $build -Version 0.1.0.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\plain.msix"
& $build -Version 0.1.0.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\visible.msix" -VisibleRegistration
& $build -Version 0.1.1.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\update.msix" -VisibleRegistration

Write-Host "`n== Package without the restricted capability"
Add-AppxPackage "$root\dist\msix\plain.msix"
$package = Get-AppxPackage $name
$family = $package.PackageFamilyName
$store = "$env:LOCALAPPDATA\Packages\$family"
Write-Host "Installed $($package.PackageFullName)"
Start-Process "shell:AppsFolder\$family!Dashboard"
Check "the dashboard opens from the Start menu entry" { Wait-Until { (Get-Program TimeTrace).MainWindowTitle -eq "TimeTrace" } 40 }
Check "it started the tracker inside the package" { Wait-Until { Get-Program TimeTrace.Tracker } }
Start-Sleep 5
Get-ChildItem $store -Recurse -File -Include *.db, *.json, *.log | ForEach-Object { Write-Host "  $($_.FullName.Replace($store, '')) $($_.Length)" }
Check "the history is in the package's private folder" { Test-Path "$store\LocalCache\Local\TimeTrace\timetrace.db" }
Check "nothing was written to the usual folder" { -not (Test-Path "$env:LOCALAPPDATA\TimeTrace\timetrace.db") }
Write-Host "  Chrome's registration seen from outside: '$(Get-Registration 'Google\Chrome')'"
Check "as expected, browsers can't see the registration" { -not (Get-Registration "Google\Chrome") }
Get-Program TimeTrace | Stop-Process
Write-Host "Browsers now have to use the direct connection."
Test-Package "*BrowserTests.Chrome_and_Brave*", "*BrowserTests.Edge*", "*BrowserTests.Firefox*"
Start-Process "$aliases\TimeTrace.Tracker.exe"
$null = Wait-Until { Get-Program TimeTrace.Tracker }
Remove-Trial
Check "uninstalling closed the programs" { -not (Get-Program TimeTrace.Tracker) -and -not (Get-Program TimeTrace) }
Check "uninstalling deleted the history" { -not (Test-Path "$store\LocalCache\Local\TimeTrace\timetrace.db") }

Write-Host "`n== Package with the restricted capability"
Add-AppxPackage "$root\dist\msix\visible.msix"
foreach ($program in "TimeTrace.exe", "TimeTrace.Tracker.exe", "TimeTrace.BrowserHost.exe") {
    Check "$program has an alias" { (Get-Item "$aliases\$family\$program" -Force).Exists }
}
Start-Process "$aliases\TimeTrace.Tracker.exe"
Check "the tracker starts through its alias" { Wait-Until { Get-Program TimeTrace.Tracker } }
Start-Sleep 3
foreach ($browser in "Google\Chrome", "Microsoft\Edge", "BraveSoftware\Brave-Browser", "Chromium", "Mozilla") {
    Write-Host "  $browser -> $(Get-Registration $browser)"
    Check "$browser can see the registration" { Test-Path (Get-Registration $browser) }
}

Test-Package "*BrowserTests.Chrome_and_Brave*", "*BrowserTests.Edge*", "*BrowserTests.Firefox*", "*The_tray_menu*", "*Start_with_Windows*", "*Resource_use*", "*Every_page*"

Write-Host "`n== Update and uninstall"
Start-Process "$aliases\TimeTrace.Tracker.exe"
$null = Wait-Until { Get-Program TimeTrace.Tracker }
Start-Sleep 5
$history = "$store\LocalCache\Local\TimeTrace\timetrace.db"
$created = (Get-Item $history).CreationTimeUtc
try { Add-AppxPackage "$root\dist\msix\update.msix"; Write-Host "  Updating a running package: allowed" }
catch { Write-Host "  Updating a running package: $(($_.Exception.Message -split "`n")[0])" }
Add-AppxPackage "$root\dist\msix\update.msix" -ForceApplicationShutdown -ErrorAction Continue
Check "the update is installed" { (Get-AppxPackage $name).Version -eq "0.1.1.0" }
Write-Host "  Tracker running after the update: $([bool](Get-Program TimeTrace.Tracker))"
Check "the update kept the history" { (Get-Item $history).CreationTimeUtc -eq $created }
Start-Process "$aliases\TimeTrace.Tracker.exe"
Check "the updated tracker starts" { Wait-Until { Get-Program TimeTrace.Tracker } }
Remove-Trial
Check "uninstalling closed the tracker" { -not (Get-Program TimeTrace.Tracker) }
Check "uninstalling deleted the history" { -not (Test-Path $history) }
Check "uninstalling removed the aliases" { -not (Test-Path "$aliases\TimeTrace.Tracker.exe") }
Write-Host "  Chrome's registration left behind: '$(Get-Registration 'Google\Chrome')'"

Write-Host "`n$failed checks failed."
exit [math]::Min($failed, 1)
