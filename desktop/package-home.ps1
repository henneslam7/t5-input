# Builds the home edition as one installer, release\T5Input-Home-Setup.exe.
# Run 'T5Input.exe --download-dict' for the portable build first.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

& (Join-Path $root 'build.ps1') -HomeEdition

$build = Join-Path $root 'home-build'
& (Join-Path $root 'home\build-tsf.ps1') -OutDir $build

$releaseRoot = Join-Path $root 'release'
$stage = Join-Path $releaseRoot 'T5Input-Home'
$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()

if (Test-Path $stage) { Remove-Item -Path $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $stage 't5-data') -Force | Out-Null

foreach ($f in 'T5Input.exe', 't5tsf64.dll', 't5tsf32.dll') {
    Copy-Item -Path (Join-Path $build $f) -Destination $stage
}
Copy-Item -Path (Join-Path $root 'THIRD_PARTY_LICENSES.txt') -Destination $stage
foreach ($f in 'dict_entries.tsv', 'assoc_index.tsv', 'jyutping_index.tsv', 'dict_meta.json') {
    Copy-Item -Path (Join-Path (Join-Path $root 't5-data') $f) -Destination (Join-Path $stage 't5-data')
}

# The program files go inside the installer.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$payload = Join-Path $releaseRoot 'payload.zip'
if (Test-Path $payload) { Remove-Item -Path $payload -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $payload, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$infoPath = Join-Path $env:TEMP 't5-setup-info.cs'
@"
using System.Reflection;
[assembly: AssemblyTitle("T5 Input Setup")]
[assembly: AssemblyProduct("T5 Input")]
[assembly: AssemblyCompany("henneslam7")]
[assembly: AssemblyCopyright("Copyright (c) 2026 henneslam7. MIT License.")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $infoPath -Encoding UTF8

$setupExe = Join-Path $releaseRoot 'T5Input-Home-Setup.exe'
$setup = Join-Path $root 'setup'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
    "/out:$setupExe" "/win32manifest:$setup\app.manifest" "/win32icon:$root\t5.ico" "/resource:$payload,payload.zip" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll `
    "$setup\Installer.cs" "$setup\SetupForm.cs" $infoPath
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }
Remove-Item -Path $payload -Force
Write-Output "Built: $setupExe"
