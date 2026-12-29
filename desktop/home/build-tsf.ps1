# Builds the input method DLLs (64-bit and 32-bit) and the test program.
# Needs the Visual Studio C++ tools.
param([Parameter(Mandatory = $true)][string]$OutDir)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$OutDir = (Resolve-Path $OutDir).Path

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Visual Studio C++ tools not found' }
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvarsall.bat'

$libs = 'ole32.lib oleaut32.lib uuid.lib advapi32.lib user32.lib'
$flags = '/nologo /O2 /MT /EHsc /W3 /utf-8 /DUNICODE /D_UNICODE'
$obj = Join-Path $OutDir 'obj'
New-Item -ItemType Directory -Path $obj -Force | Out-Null

# Name and version shown in the DLLs' properties. Code signing requires them.
$version = (Get-Content (Join-Path $here '..\VERSION') -Raw).Trim()
$numbers = $version.Replace('.', ',') + ',0'
@"
#include <winver.h>
VS_VERSION_INFO VERSIONINFO
FILEVERSION $numbers
PRODUCTVERSION $numbers
FILEOS VOS_NT_WINDOWS32
FILETYPE VFT_DLL
BEGIN
  BLOCK "StringFileInfo"
  BEGIN
    BLOCK "040904b0"
    BEGIN
      VALUE "CompanyName", "henneslam7"
      VALUE "FileDescription", "T5 Input text service"
      VALUE "FileVersion", "$version"
      VALUE "LegalCopyright", "Copyright (c) 2026 henneslam7. MIT License."
      VALUE "ProductName", "T5 Input"
      VALUE "ProductVersion", "$version"
    END
  END
  BLOCK "VarFileInfo"
  BEGIN
    VALUE "Translation", 0x409, 1200
  END
END
"@ | Set-Content -Path (Join-Path $obj 'version.rc') -Encoding ASCII
cmd /c "`"$vcvars`" x64 >nul && cd /d `"$obj`" && rc /nologo /fo version.res version.rc"
if ($LASTEXITCODE -ne 0) { throw 'rc failed' }
$res = Join-Path $obj 'version.res'

function Invoke-Cl([string]$arch, [string]$arguments) {
    cmd /c "`"$vcvars`" $arch >nul && cd /d `"$obj`" && cl $flags $arguments"
    if ($LASTEXITCODE -ne 0) { throw "cl ($arch) failed" }
}

Invoke-Cl 'x64' "/LD `"$here\T5Tsf.cpp`" `"$res`" /Fe`"$OutDir\t5tsf64.dll`" /link /DEF:`"$here\T5Tsf.def`" $libs"
Invoke-Cl 'x86' "/LD `"$here\T5Tsf.cpp`" `"$res`" /Fe`"$OutDir\t5tsf32.dll`" /link /DEF:`"$here\T5Tsf.def`" $libs"
Invoke-Cl 'x64' "`"$here\T5E2E.cpp`" /Fe`"$OutDir\obj\t5e2e.exe`" /link $libs"
