# WattWatch - instalacja i aktualizacja jedna komenda (cmd albo PowerShell):
#
#   powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/install.ps1 | iex"
#
# Co robi: pobiera najnowsze wydanie z GitHuba, wypakowuje WattWatch.exe do
# %LOCALAPPDATA%\Programs\WattWatch, dodaje skrot w menu Start i autostart (do wylaczenia w menu
# aplikacji), uruchamia aplikacje. Bez uprawnien administratora, nic poza tymi miejscami.
# Ponowne uruchomienie = aktualizacja do najnowszej wersji (ustawienia zostaja).

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # szybsze pobieranie w Windows PowerShell 5.1
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repo = 'Grayekk/wattwatch'
$dir  = if ($env:WATTWATCH_DIR) { $env:WATTWATCH_DIR } else { Join-Path $env:LOCALAPPDATA 'Programs\WattWatch' }
$exe  = Join-Path $dir 'WattWatch.exe'

Write-Host ''
Write-Host '  WattWatch - instalacja / installing' -ForegroundColor Green
Write-Host ''

# 1) najnowsze wydanie
$release = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ 'User-Agent' = 'WattWatch-installer' }
$asset = $release.assets | Where-Object { $_.name -eq 'WattWatch.zip' } | Select-Object -First 1
if (-not $asset) { throw "Nie znaleziono WattWatch.zip w wydaniu $($release.tag_name)." }
Write-Host "  Wersja / version: $($release.tag_name)"

$zip = Join-Path $env:TEMP "WattWatch-$($release.tag_name).zip"
Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing

# 2) zamknij zainstalowana kopie (aktualizacja) i wypakuj
Get-Process WattWatch -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path -like "$dir*" } |
    Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Force $dir | Out-Null
Expand-Archive $zip -DestinationPath $dir -Force
Remove-Item $zip -ErrorAction SilentlyContinue
if (-not (Test-Path $exe)) { throw "Brak $exe po wypakowaniu." }
Write-Host "  Zainstalowano / installed: $exe"

# 3) skrot w menu Start
if (-not $env:WATTWATCH_NO_SHORTCUT) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'WattWatch.lnk'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $dir
    $shortcut.Description = 'WattWatch - battery levels in the taskbar'
    $shortcut.Save()
    Write-Host '  Skrot w menu Start / Start menu shortcut: OK'
}

# 4) autostart (wylaczysz w menu aplikacji: "Uruchamiaj razem z Windows")
if (-not $env:WATTWATCH_NO_AUTOSTART) {
    Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'WattWatch' -Value "`"$exe`""
    Write-Host '  Autostart: OK'
}

# 5) start
if (-not $env:WATTWATCH_NO_START) {
    Start-Process $exe -WorkingDirectory $dir
    Write-Host ''
    Write-Host '  Gotowe! WattWatch jest obok zegara (jesli go nie widac - strzalka ^ na pasku zadan).' -ForegroundColor Green
    Write-Host '  Done! WattWatch is next to the clock (if hidden - the ^ arrow on the taskbar).' -ForegroundColor Green
}
Write-Host ''
