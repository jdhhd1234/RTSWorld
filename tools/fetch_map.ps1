# Downloads the US map (OpenStreetMap data, about 9.7 GB) to mapdata\us.pmtiles.
# Usage: .\tools\fetch_map.ps1 [-Force]
param([switch]$Force)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$ToolUrl = 'https://github.com/protomaps/go-pmtiles/releases/download/v1.31.2/go-pmtiles_1.31.2_Windows_x86_64.zip'
$ToolHash = 'A658BAA4D7E55020AEF6CA17BD9FF9FAA1582671266B36F58C52DB0AC8E785A1'
$folder = Join-Path (Split-Path $PSScriptRoot) 'mapdata'
$target = Join-Path $folder 'us.pmtiles'
$partial = Join-Path $folder 'us.part.pmtiles'
$tool = Join-Path $folder 'tool\pmtiles.exe'

if ((Test-Path $target) -and -not $Force) {
    Write-Output "Already downloaded: $target (use -Force to replace it)"
    exit 0
}
if ((Get-Item $folder).PSDrive.Free -lt 11GB) { throw 'At least 11 GB of free disk space is required' }

if (-not (Test-Path $tool)) {
    New-Item -ItemType Directory -Force (Split-Path $tool) | Out-Null
    $zip = Join-Path $folder 'tool\pmtiles.zip'
    Invoke-WebRequest -UseBasicParsing $ToolUrl -OutFile $zip
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $ToolHash) { throw 'pmtiles download is corrupted' }
    Expand-Archive -Force $zip (Split-Path $tool)
    Remove-Item $zip
}

# Protomaps keeps only recent daily builds, so use the newest one available.
$source = $null
foreach ($day in 0..7) {
    $url = 'https://build.protomaps.com/{0}.pmtiles' -f (Get-Date).ToUniversalTime().AddDays(-$day).ToString('yyyyMMdd')
    try {
        Invoke-WebRequest -UseBasicParsing -Method Head $url | Out-Null
        $source = $url
        break
    } catch { }
}
if (-not $source) { throw 'No recent Protomaps build was found' }

Write-Output "Extracting the US from $source"
& $tool extract $source $partial "--region=$folder\us_region.geojson" --maxzoom=14 --download-threads=8
if ($LASTEXITCODE) { throw "Map extraction failed (exit code $LASTEXITCODE)" }
Move-Item -Force $partial $target
Write-Output "Saved $target"
