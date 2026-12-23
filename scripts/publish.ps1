<#
.SYNOPSIS
Builds everything that gets installed into dist\app.
#>
param([string]$Output = "$PSScriptRoot\..\dist\app")

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }

# Compiled ahead of time: small programs that start fast and need no .NET runtime.
foreach ($project in "HourBasket.App", "HourBasket.Tracker", "HourBasket.BrowserBridge") {
    dotnet publish "$root\src\$project" --configuration Release --runtime win-x64 --self-contained `
        --output $Output -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false
    if ($LASTEXITCODE -ne 0) { throw "Publishing $project failed." }
}

python "$root\scripts\build-extensions.py"
if ($LASTEXITCODE -ne 0) { throw "Building the extensions failed." }
New-Item "$Output\extensions" -ItemType Directory -Force | Out-Null
Copy-Item "$root\dist\extensions\chromium" "$Output\extensions" -Recurse
Copy-Item "$root\dist\extensions\firefox" "$Output\extensions" -Recurse

# These point to the browser host in the same folder.
Copy-Item "$root\extensions\native-host\chromium.json" "$Output\native-host-chromium.json"
Copy-Item "$root\extensions\native-host\firefox.json" "$Output\native-host-firefox.json"

Copy-Item "$root\LICENSE", "$root\THIRD-PARTY-NOTICES.md" $Output

if (-not (Test-Path "$Output\HourBasket.pri")) { throw "The interface resources are missing." }

$unsigned = Get-ChildItem $Output -Recurse -File -Include *.exe, *.dll | Where-Object { (Get-AuthenticodeSignature $_.FullName).Status -ne "Valid" }
Write-Host "Not signed ($($unsigned.Count)): $($unsigned.Name -join ', ')"

Get-ChildItem $Output -Recurse -File | Sort-Object Length -Descending | Select-Object -First 25 |
    ForEach-Object { Write-Host ("{0,8:N1} MB  {1}" -f ($_.Length / 1MB), $_.Name) }
$size = (Get-ChildItem $Output -Recurse | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Published to {0} ({1:N0} MB)" -f (Resolve-Path $Output), $size)
