# -HomeEdition builds the installed version (game mode). Without it you get the portable company version.
param([switch]$HomeEdition)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Add-Type -AssemblyName System.Drawing

function New-IconPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $rect = New-Object System.Drawing.Rectangle(1, 1, ($size - 2), ($size - 2))
    $r = [Math]::Max(3, [int]($size * 0.22))
    $d = $r * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.Left, $rect.Top, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Top, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.Left, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(158, 14, 14))
    $g.FillPath($bg, $path)

    $fontSize = [single]($size * 0.54)
    $font = New-Object System.Drawing.Font('Microsoft JhengHei UI', $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $fg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(232, 228, 216))
    $g.DrawString('中', $font, $fg, (New-Object System.Drawing.RectangleF(0, 0.5, $size, $size)), $sf)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose(); $fg.Dispose(); $sf.Dispose(); $font.Dispose(); $bg.Dispose(); $path.Dispose(); $g.Dispose(); $bmp.Dispose()
    return ,$bytes
}

$sizes = @(16, 32, 48)
$pngList = @()
foreach ($s in $sizes) {
    $pngList += ,(New-IconPngBytes $s)
}

$icoPath = Join-Path $root 't5.ico'
$fs = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $pngList[$i]
    $bw.Write([byte]$s)
    $bw.Write([byte]$s)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngList[$i])
}
$bw.Close()
$fs.Close()

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem -Path (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }

$outDir = $root
if ($HomeEdition) {
    $outDir = Join-Path $root 'home-build'
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}
$outExe = Join-Path $outDir 'T5Input.exe'
$stageExe = Join-Path $outDir 'T5Input.new.exe'
$oldExe = Join-Path $outDir 'T5Input.old.exe'

Remove-Item -Path $stageExe -Force -ErrorAction SilentlyContinue

$compileArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/codepage:65001',
    "/win32icon:$icoPath",
    "/out:$stageExe",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Net.Http.dll',
    '/r:System.Web.Extensions.dll'
)
if ($HomeEdition) { $compileArgs += '/define:HOME' }
# Name and version shown in the file's properties. Code signing requires them.
$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
$infoPath = Join-Path $env:TEMP 't5-assembly-info.cs'
@"
using System.Reflection;
[assembly: AssemblyTitle("T5 Input")]
[assembly: AssemblyProduct("T5 Input")]
[assembly: AssemblyCompany("henneslam7")]
[assembly: AssemblyCopyright("Copyright (c) 2026 henneslam7. MIT License.")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $infoPath -Encoding UTF8
$compileArgs += $sources
$compileArgs += $infoPath

& $csc @compileArgs
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

Remove-Item -Path $oldExe -Force -ErrorAction SilentlyContinue

try {
    Move-Item -Path $stageExe -Destination $outExe -Force -ErrorAction Stop
} catch {
    try {
        Move-Item -Path $outExe -Destination $oldExe -Force -ErrorAction Stop
        Move-Item -Path $stageExe -Destination $outExe -Force -ErrorAction Stop
        Write-Output "Note: Replaced running T5Input.exe (old binary moved to T5Input.old.exe; safe to delete after exiting old instance)."
    } catch {
        throw "Could not replace $outExe (staged build left at $stageExe): $($_.Exception.Message)"
    }
}

Write-Output "Build succeeded: $outExe"
Get-Item $outExe | Select-Object Name, Length, LastWriteTime
