# Builds the home edition: the installable input method, zipped with its
# installer. Run 'T5Input.exe --download-dict' for the portable build first.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

& (Join-Path $root 'build.ps1') -HomeEdition

$build = Join-Path $root 'home-build'
& (Join-Path $root 'home\build-tsf.ps1') -OutDir $build

$releaseRoot = Join-Path $root 'release'
$stage = Join-Path $releaseRoot 'T5Input-Home'
$appDir = Join-Path $stage 'app'
$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
$zipPath = Join-Path $releaseRoot "T5Input-Home-v$version.zip"

if (Test-Path $stage) { Remove-Item -Path $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $appDir 't5-data') -Force | Out-Null

foreach ($f in 'T5Input.exe', 't5tsf64.dll', 't5tsf32.dll') {
    Copy-Item -Path (Join-Path $build $f) -Destination $appDir
}
Copy-Item -Path (Join-Path $root 'THIRD_PARTY_LICENSES.txt') -Destination $appDir
foreach ($f in 'dict_entries.tsv', 'assoc_index.tsv', 'jyutping_index.tsv', 'dict_meta.json') {
    Copy-Item -Path (Join-Path (Join-Path $root 't5-data') $f) -Destination (Join-Path $appDir 't5-data')
}
foreach ($f in 'Install.cmd', 'Uninstall.cmd', 'setup.ps1', 'README.txt') {
    Copy-Item -Path (Join-Path (Join-Path $root 'home') $f) -Destination $stage
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $zipPath) { Remove-Item -Path $zipPath -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Write-Output "Packaged: $zipPath"
