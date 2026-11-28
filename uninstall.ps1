# WattWatch - odinstalowanie jedna komenda (cmd albo PowerShell):
#
#   powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/uninstall.ps1 | iex"
#
# Usuwa: aplikacje z %LOCALAPPDATA%\Programs\WattWatch, skrot z menu Start, autostart,
# ustawienia i log (%APPDATA%\WattWatch) oraz wpisy WattWatch z "Inne ikony na pasku zadan".

$ErrorActionPreference = 'SilentlyContinue'
$dir = if ($env:WATTWATCH_DIR) { $env:WATTWATCH_DIR } else { Join-Path $env:LOCALAPPDATA 'Programs\WattWatch' }

Write-Host ''
Write-Host '  WattWatch - odinstalowanie / uninstalling' -ForegroundColor Yellow

Get-Process WattWatch | Stop-Process -Force
Start-Sleep -Milliseconds 500

Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'WattWatch'
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'WattWatch.lnk') -Force
Remove-Item $dir -Recurse -Force
Remove-Item (Join-Path $env:APPDATA 'WattWatch') -Recurse -Force

# wpisy ikon zasobnika, ktore Windows zapamietuje na stale
Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' |
    Where-Object { (Get-ItemProperty $_.PSPath).ExecutablePath -match '\\WattWatch\.exe$' } |
    Remove-Item -Recurse -Force

Write-Host '  Gotowe - WattWatch usuniety. / Done - WattWatch removed.' -ForegroundColor Yellow
Write-Host ''
