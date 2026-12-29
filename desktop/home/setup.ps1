# Installs or removes the T5 home edition. Asks for administrator rights.
param([switch]$Remove, [switch]$Unattended)

$ErrorActionPreference = 'Stop'
$source = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'app'
$target = Join-Path $env:ProgramFiles 'T5Input'
$tip = '0C04:{6F0B8A4E-2C1D-4B7A-9A53-1E7D4C882B91}{B3D2E917-58A4-4F0C-863E-7A15C9D0642F}'
$runKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
$shortcut = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\T5 筆畫輸入法.lnk'

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators')
if (-not $admin) {
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$($MyInvocation.MyCommand.Path)`""
    if ($Remove) { $arguments += ' -Remove' }
    Start-Process powershell -Verb RunAs -ArgumentList $arguments
    exit
}

function Register([string]$dll, [string]$system, [switch]$Off) {
    $arguments = @('/s')
    if ($Off) { $arguments += '/u' }
    $arguments += "`"$dll`""
    $p = Start-Process (Join-Path $env:SystemRoot "$system\regsvr32.exe") -ArgumentList $arguments -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "regsvr32 $dll 失敗（代碼 $($p.ExitCode)）" }
}

# Adds T5 to (or removes it from) this user's Windows input methods.
function Set-InputList([bool]$Wanted) {
    try {
        $list = Get-WinUserLanguageList
        $hk = $list | Where-Object { $_.LanguageTag -in 'zh-Hant-HK', 'zh-HK' } | Select-Object -First 1
        if ($Wanted) {
            if (-not $hk) {
                $list.Add('zh-Hant-HK')
                $hk = $list[$list.Count - 1]
            }
            if ($hk.InputMethodTips -notcontains $tip) { $hk.InputMethodTips.Add($tip) }
        } elseif ($hk) {
            [void]$hk.InputMethodTips.Remove($tip)
        } else {
            return
        }
        Set-WinUserLanguageList -LanguageList $list -Force -WarningAction SilentlyContinue
    } catch {
        Write-Warning "未能自動更新輸入法清單：$($_.Exception.Message)"
        Write-Warning '請到「設定」→「時間與語言」→「語言與地區」→ 中文（香港）→「語言選項」手動新增或移除。'
    }
}

# Say what will change and wait for a yes before touching the system.
if (-not $Remove -and -not $Unattended) {
    Write-Host '安裝程式會對這部電腦作以下改動：'
    Write-Host "  1. 複製程式到 $target"
    Write-Host '  2. 向 Windows 註冊 T5 輸入法（兩個 DLL）'
    Write-Host '  3. 登入 Windows 時自動啟動 T5'
    Write-Host '  4. 在「開始」功能表加入捷徑'
    Write-Host '  5. 將 T5 加到你的輸入法清單（如未有「中文（香港）」會一併加入）'
    Write-Host '  6. T5 第一次啟動時，令圖示固定顯示在工作列（Windows 11）'
    Write-Host '日後可用 Uninstall.cmd 移除。'
    if ((Read-Host '按 Y 然後 Enter 繼續') -ne 'y') {
        Write-Host '已取消，沒有作任何改動。'
        Read-Host '按 Enter 關閉' | Out-Null
        exit
    }
}

try {
    Get-Process T5Input -ErrorAction SilentlyContinue | Stop-Process -Force

    if ($Remove) {
        Set-InputList $false
        $dll64 = Join-Path $target 't5tsf64.dll'
        $dll32 = Join-Path $target 't5tsf32.dll'
        if (Test-Path $dll64) { Register $dll64 'System32' -Off }
        if (Test-Path $dll32) { Register $dll32 'SysWOW64' -Off }
        Remove-ItemProperty -Path $runKey -Name 'T5InputHome' -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $shortcut -Force -ErrorAction SilentlyContinue
        if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue }
        if (Test-Path $target) {
            Write-Host "有程式仍在使用輸入法檔案。重新開機後，請手動刪除：$target"
        }
        Write-Host '已移除。你的自訂字及記錄仍保留在 %LOCALAPPDATA%\T5Input。'
    } else {
        New-Item -ItemType Directory -Path (Join-Path $target 't5-data') -Force | Out-Null
        # A DLL that programs have loaded cannot be overwritten, but can be renamed.
        Get-ChildItem -Path $target -Filter '*.old' | Remove-Item -Force -ErrorAction SilentlyContinue
        Get-ChildItem -Path $target -Filter '*.dll' | ForEach-Object {
            Rename-Item -LiteralPath $_.FullName -NewName "$($_.Name).$([DateTime]::Now.Ticks).old"
        }
        Copy-Item -Path (Join-Path $source '*') -Destination $target -Recurse -Force

        Register (Join-Path $target 't5tsf64.dll') 'System32'
        Register (Join-Path $target 't5tsf32.dll') 'SysWOW64'

        $exe = Join-Path $target 'T5Input.exe'
        New-ItemProperty -Path $runKey -Name 'T5InputHome' -Value "`"$exe`" --background" -PropertyType String -Force | Out-Null
        # WScript.Shell cannot save a Chinese file name on every system, so rename after.
        $plain = Join-Path (Split-Path -Parent $shortcut) 'T5Input.lnk'
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($plain)
        $link.TargetPath = $exe
        $link.WorkingDirectory = $target
        $link.Save()
        Move-Item -LiteralPath $plain -Destination $shortcut -Force

        Set-InputList $true
        # Started through Explorer so that it does not run as administrator.
        if (-not $Unattended) { Start-Process explorer.exe "`"$exe`"" }
        Write-Host '安裝完成。按 Win + Space 選「T5 筆畫輸入法」。'
    }
} catch {
    Write-Host "失敗：$($_.Exception.Message)" -ForegroundColor Red
    if ($Unattended) { exit 1 }
}
if (-not $Unattended) { Read-Host '按 Enter 關閉' | Out-Null }
