<#
.SYNOPSIS
Installs the Store package, checks what works from inside a package, updates and uninstalls.
.DESCRIPTION
The desktop tests need a package with one more entry, so they run after an update to that one.
Only for a disposable test machine: it trusts a certificate made for this run, in the name that the Store signs with.
Every result is printed. A check that fails does not stop the ones after it.
#>
$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$aliases = "$env:LOCALAPPDATA\Microsoft\WindowsApps"
$name = "PooraneshS.366926ECEFD5"
$publisher = "CN=CC643306-6885-4549-A1A8-1B879CEF7EFD"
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

# The usual desktop tests, run against the package. The data has to be outside AppData to be seen from here.
function Test-Package($methods) {
    $temp = $env:TEMP
    $env:HOURBASKET_APP = "$aliases\$family"
    $env:HOURBASKET_PACKAGED = "1"
    $env:TMP = $env:TEMP = (New-Item C:\tt -ItemType Directory -Force).FullName
    & "$aliases\HourBasket.Tracker.exe" --quit
    Start-Sleep 2
    foreach ($method in $methods) {
        Write-Host "-- $method"
        & "$root\tests\HourBasket.DesktopTests\bin\Release\net10.0-windows\HourBasket.DesktopTests.exe" -showLiveOutput -method $method
        if ($LASTEXITCODE -ne 0) { $script:failed++ }
    }
    $env:TMP = $env:TEMP = $temp
}

function Remove-Trial {
    Get-AppxPackage $name | Remove-AppxPackage
    Start-Sleep 2
}

$certificate = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature `
    -CertStoreLocation Cert:\CurrentUser\My -TextExtension "2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}"
$file = "$env:TEMP\trial.cer"
[IO.File]::WriteAllBytes($file, $certificate.RawData)
Import-Certificate $file -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null

$build = "$root\scripts\build-msix.ps1"
& $build -Version 1.0.0.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\first.msix"
& $build -Version 1.0.1.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\update.msix"
& $build -Version 1.0.2.0 -Certificate $certificate.Thumbprint -Output "$root\dist\msix\tests.msix" -ForTests

function Open-Dashboard {
    Start-Process "shell:AppsFolder\$family!Dashboard"
    Wait-Until { (Get-Program HourBasket).MainWindowTitle -eq "HourBasket" } 40
}

Write-Host "`n== Install"
Add-AppxPackage "$root\dist\msix\first.msix"
$package = Get-AppxPackage $name
$family = $package.PackageFamilyName
$store = "$env:LOCALAPPDATA\Packages\$family"
$history = "$store\LocalState\hourbasket.db"
Write-Host "Installed $($package.PackageFullName)"
Check "the identity is the one the Store expects" { $family -eq "PooraneshS.366926ECEFD5_p2f6qdkhjqcve" }
Check "the dashboard opens from the Start menu entry" { Open-Dashboard }
Check "it started the tracker inside the package" { Wait-Until { Get-Program HourBasket.Tracker } }
Start-Sleep 5
Get-ChildItem $store -Recurse -File -Include *.db, *.json, *.log | ForEach-Object { Write-Host "  $($_.FullName.Replace($store, '')) $($_.Length)" }
Check "the history is in the package's private folder" { Test-Path $history }
Check "nothing was written to the usual folder" { -not (Test-Path "$env:LOCALAPPDATA\HourBasket\hourbasket.db") }
Check "HourBasket.exe has an alias" { (Get-Item "$aliases\$family\HourBasket.exe" -Force).Exists }
Get-Program HourBasket | Stop-Process

Write-Host "`n== Update"
Start-Sleep 65 # Windows only starts programs again that ran for a minute.
$created = (Get-Item $history).CreationTimeUtc
try { Add-AppxPackage "$root\dist\msix\update.msix"; Write-Host "  Updating a running package: allowed" }
catch { Write-Host "  Updating a running package: $(($_.Exception.Message -split "`n")[0])" }
Add-AppxPackage "$root\dist\msix\update.msix" -ForceApplicationShutdown -ErrorAction Continue
Check "the update is installed" { (Get-AppxPackage $name).Version -eq "1.0.1.0" }
$restarted = Wait-Until { Get-Program HourBasket.Tracker } 30
Write-Host "  Tracker running after the update: $restarted"
Check "the update kept the history" { (Get-Item $history).CreationTimeUtc -eq $created }
Check "the updated dashboard and tracker start" { (Open-Dashboard) -and (Wait-Until { Get-Program HourBasket.Tracker }) }

Write-Host "`n== Use"
Add-AppxPackage "$root\dist\msix\tests.msix" -ForceApplicationShutdown
Test-Package "*BrowserTests.Chrome_and_Brave*", "*BrowserTests.Edge*", "*BrowserTests.Firefox*", "*The_tray_menu*", "*Start_with_Windows*", "*Resource_use*", "*Every_page*"

Write-Host "`n== Uninstall"
Check "it opens once more" { (Open-Dashboard) -and (Wait-Until { Get-Program HourBasket.Tracker }) }
Remove-Trial
Check "uninstalling closed the programs" { -not (Get-Program HourBasket.Tracker) -and -not (Get-Program HourBasket) }
Check "uninstalling deleted the history" { -not (Test-Path $history) }
Check "uninstalling removed the aliases" { -not (Test-Path "$aliases\HourBasket.exe") }

Write-Host "`n$failed checks failed."
exit [math]::Min($failed, 1)
