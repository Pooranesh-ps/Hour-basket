<#
.SYNOPSIS
Packs dist\app into an MSIX package for the Microsoft Store.
.DESCRIPTION
The defaults are the values that the Store gave HourBasket under "Product identity". They are not secret.
The Store wants a version that does not start with 0 and ends with 0.
.PARAMETER ForTests
Adds a way to start the tracker by itself from outside, which the desktop tests need. The Store allows only one app in a package.
.PARAMETER Certificate
Thumbprint of a certificate to sign with. The Store signs packages itself, so only tests need one.
#>
param(
    [string]$Version = "1.0.0.0",
    [string]$Name = "PooraneshS.366926ECEFD5",
    [string]$Publisher = "CN=CC643306-6885-4549-A1A8-1B879CEF7EFD",
    [string]$DisplayName = "HourBasket",
    [string]$PublisherDisplayName = "Pooranesh S",
    [string]$Output = "$PSScriptRoot\..\dist\msix\HourBasket.msix",
    [switch]$ForTests,
    [string]$Certificate)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$stage = Join-Path ([IO.Path]::GetTempPath()) "hourbasket-msix"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Copy-Item "$root\dist\app" $stage -Recurse

# Browsers can't find a program inside a package, so they connect to the tracker directly.
Remove-Item "$stage\HourBasket.BrowserHost.exe", "$stage\native-host-*.json"

# Packaged programs look for their interface under this name.
Copy-Item "$stage\HourBasket.pri" "$stage\resources.pri"

Add-Type -AssemblyName System.Drawing
New-Item "$stage\Logos" -ItemType Directory | Out-Null
$picture = [Drawing.Image]::FromFile("$root\assets\HourBasket.png")
foreach ($logo in @{ Store = 50; Small = 44; Medium = 150 }.GetEnumerator()) {
    $scaled = [Drawing.Bitmap]::new($logo.Value, $logo.Value)
    $canvas = [Drawing.Graphics]::FromImage($scaled)
    $canvas.InterpolationMode = "HighQualityBicubic"
    $canvas.DrawImage($picture, 0, 0, $logo.Value, $logo.Value)
    $scaled.Save("$stage\Logos\$($logo.Key).png")
    $canvas.Dispose(); $scaled.Dispose()
}
$picture.Dispose()

$manifest = Get-Content "$root\packaging\msix\AppxManifest.xml" -Raw
$values = @{ Name = $Name; Publisher = $Publisher; Version = $Version; DisplayName = $DisplayName; PublisherDisplayName = $PublisherDisplayName }
foreach ($value in $values.GetEnumerator()) { $manifest = $manifest.Replace("{$($value.Key)}", $value.Value) }
if ($ForTests) {
    $tracker = @'
    <Application Id="Tracker" Executable="HourBasket.Tracker.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements AppListEntry="none" DisplayName="HourBasket tracker" Description="Counts time in the background" BackgroundColor="transparent" Square150x150Logo="Logos\Medium.png" Square44x44Logo="Logos\Small.png" />
      <Extensions>
        <uap5:Extension Category="windows.appExecutionAlias" Executable="HourBasket.Tracker.exe" EntryPoint="Windows.FullTrustApplication">
          <uap5:AppExecutionAlias>
            <uap5:ExecutionAlias Alias="HourBasket.Tracker.exe" />
          </uap5:AppExecutionAlias>
        </uap5:Extension>
      </Extensions>
    </Application>
'@
    $manifest = $manifest.Replace("  </Applications>", "$tracker`n  </Applications>")
}
Set-Content "$stage\AppxManifest.xml" $manifest -Encoding utf8

$tools = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $tools) { throw "The Windows SDK is not installed." }
New-Item (Split-Path $Output) -ItemType Directory -Force | Out-Null
& $tools.FullName pack /o /d $stage /p $Output | Select-Object -Last 5
if ($LASTEXITCODE -ne 0) { throw "Packing failed." }
if ($Certificate) {
    & "$($tools.DirectoryName)\signtool.exe" sign /fd SHA256 /sha1 $Certificate $Output
    if ($LASTEXITCODE -ne 0) { throw "Signing failed." }
}
Write-Host ("Packed {0} ({1:N0} MB)" -f $Output, ((Get-Item $Output).Length / 1MB))
