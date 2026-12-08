# Entwürfe von Spec 003, Task 0.2: CSS beider Richtungen und Bildschirmfotos auf 1280 und 360 Pixeln.
# Voraussetzungen: ein Build von src/Weibel.Web (lädt die Tailwind-CLI nach .tools/tailwind/) und von
# tests/Weibel.Browser.Tests mit installiertem Chromium (README, Abschnitt «Entwicklung»).
#   powershell -File docs/design/003/build.ps1            # CSS und Bilder
#   powershell -File docs/design/003/build.ps1 -CssOnly   # nur CSS
param([switch]$CssOnly)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..\..\..')
$version = (Get-Content (Join-Path $root 'src\Weibel.Web\tailwind.json') -Raw | ConvertFrom-Json).version
$tailwind = Join-Path $root ".tools\tailwind\$version\tailwindcss-windows-x64.exe"
$playwright = Join-Path $root 'tests\Weibel.Browser.Tests\bin\Debug\net10.0\playwright.ps1'

if (-not (Test-Path $tailwind)) { throw "Tailwind-CLI fehlt: zuerst 'dotnet build src/Weibel.Web'." }

$directions = @{ 'a' = 'a-dossier'; 'b' = 'b-arbeitsplatz' }
foreach ($folder in $directions.Values) {
    & $tailwind -i (Join-Path $here "$folder\style.input.css") -o (Join-Path $here "$folder\style.css") --minify
    if ($LASTEXITCODE -ne 0) { throw "Tailwind ist für $folder fehlgeschlagen." }
}

if ($CssOnly) { return }
if (-not (Test-Path $playwright)) { throw "Playwright fehlt: zuerst 'dotnet build tests/Weibel.Browser.Tests'." }

$pictures = Join-Path $here 'bilder'
New-Item -ItemType Directory -Force $pictures | Out-Null
foreach ($key in $directions.Keys) {
    foreach ($page in 'neues-briefing', 'freigabe', 'briefings') {
        $url = ([Uri](Join-Path $here "$($directions[$key])\$page.html")).AbsoluteUri
        foreach ($width in 1280, 360) {
            $target = Join-Path $pictures "$($directions[$key])-$page-$width.png"
            & $playwright screenshot --full-page --lang de-CH --viewport-size "$width, 800" --wait-for-timeout 300 $url $target | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "Bildschirmfoto $target fehlgeschlagen." }
        }
    }
}

Write-Host "Bilder in $pictures"
