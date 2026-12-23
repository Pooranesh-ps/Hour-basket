<#
.SYNOPSIS
Packs dist\app into an MSIX package. A trial of the Microsoft Store route, not a release.
.PARAMETER VisibleRegistration
Lets browsers see the browser host's registration. This needs a restricted capability, which
Microsoft has to approve for the Store.
.PARAMETER Certificate
Thumbprint of a certificate to sign with. The Store signs packages itself, so only tests need one.
#>
param(
    [string]$Version = "0.1.0.0",
    [string]$Name = "TimeTrace.Trial",
    [string]$Publisher = "CN=TimeTrace Trial",
    [string]$DisplayName = "TimeTrace",
    [string]$PublisherDisplayName = "TimeTrace",
    [string]$Output = "$PSScriptRoot\..\dist\msix\TimeTrace.msix",
    [string]$Certificate,
    [switch]$VisibleRegistration)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$stage = Join-Path ([IO.Path]::GetTempPath()) "timetrace-msix"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Copy-Item "$root\dist\app" $stage -Recurse

# Packaged programs look for their interface under this name.
Copy-Item "$stage\TimeTrace.pri" "$stage\resources.pri"

Add-Type -AssemblyName System.Drawing
New-Item "$stage\Logos" -ItemType Directory | Out-Null
$picture = [Drawing.Image]::FromFile("$root\assets\TimeTrace.png")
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
if ($VisibleRegistration) {
    $keys = "Google\Chrome", "Microsoft\Edge", "BraveSoftware\Brave-Browser", "Chromium", "Mozilla" |
        ForEach-Object { "<virtualization:ExcludedKey>HKEY_CURRENT_USER\Software\$_\NativeMessagingHosts</virtualization:ExcludedKey>" }
    # Windows 11 leaves out only these keys. Windows 10 can only leave out all of them.
    $manifest = $manifest.Replace("<!-- {BrowserRegistration} -->",
        "<desktop6:RegistryWriteVirtualization>disabled</desktop6:RegistryWriteVirtualization>" +
        "<virtualization:RegistryWriteVirtualization><virtualization:ExcludedKeys>$keys</virtualization:ExcludedKeys></virtualization:RegistryWriteVirtualization>")
    $manifest = $manifest.Replace("<!-- {BrowserCapability} -->", '<rescap:Capability Name="unvirtualizedResources" />')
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
