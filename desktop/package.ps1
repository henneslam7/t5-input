$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

# 1. Build latest executable
& (Join-Path $root 'build.ps1')

# 2. Prepare clean portable staging directory
$releaseRoot = Join-Path $root 'release'
$stageDir = Join-Path $releaseRoot 'T5Input-Portable'
$stageDataDir = Join-Path $stageDir 't5-data'
$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
$zipPath = Join-Path $releaseRoot "T5Input-Portable-v$version.zip"

if (Test-Path $stageDir) {
    Remove-Item -Path $stageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $stageDataDir -Force | Out-Null

Copy-Item -Path (Join-Path $root 'T5Input.exe') -Destination $stageDir -Force
Copy-Item -Path (Join-Path $root 'README.txt') -Destination $stageDir -Force
Copy-Item -Path (Join-Path $root 'THIRD_PARTY_LICENSES.txt') -Destination $stageDir -Force

$dataFiles = @('dict_entries.tsv', 'assoc_index.tsv', 'jyutping_index.tsv', 'dict_meta.json')
foreach ($f in $dataFiles) {
    $src = Join-Path (Join-Path $root 't5-data') $f
    if (-not (Test-Path $src)) {
        throw "Required dictionary cache file missing: $src. Run 'T5Input.exe --download-dict' first."
    }
    Copy-Item -Path $src -Destination $stageDataDir -Force
}

# 3. Create shareable zip using System.IO.Compression (preserves UTF-8 names cleanly)
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $zipPath) {
    Remove-Item -Path $zipPath -Force
}
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stageDir,
    $zipPath,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $true
)

Write-Output "Packaged: $zipPath"
Get-Item $zipPath | Select-Object Name, Length, LastWriteTime

$zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
Write-Output '--- ZIP CONTENTS ---'
$zip.Entries | Select-Object FullName, Length | Format-Table -AutoSize
$zip.Dispose()
