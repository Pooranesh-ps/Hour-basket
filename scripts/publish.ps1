<#
.SYNOPSIS
Builds everything that gets installed into dist\app.
#>
param([string]$Output = "$PSScriptRoot\..\dist\app")

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }

# All three programs share one folder, and so one copy of .NET.
foreach ($project in "TimeTrace.App", "TimeTrace.Tracker", "TimeTrace.BrowserBridge") {
    dotnet publish "$root\src\$project" --configuration Release --runtime win-x64 --self-contained `
        --output $Output -p:DebugType=none -p:PublishReadyToRun=true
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

$size = (Get-ChildItem $Output -Recurse | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Published to {0} ({1:N0} MB)" -f (Resolve-Path $Output), $size)
