<p align="center"><img src="docs/icon.png" width="104" alt="WattWatch"></p>

<h1 align="center">WattWatch</h1>

<p align="center">
  <b>Bateria myszy i słuchawek obok zegara w Windows</b><br>
  <i>Mouse & headset battery right next to the Windows clock</i>
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/Grayekk/wattwatch?label=release&color=3DD68C" alt="Release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-lightgrey" alt="MIT"></a>
</p>

<p align="center">
  🇵🇱 <a href="#-polski"><b>Polski</b></a> &nbsp;·&nbsp; 🇬🇧 <a href="#-english"><b>English</b></a>
</p>

<p align="center">
  <img src="docs/menu.png" alt="Menu WattWatch: karty urządzeń z procentem baterii i przełączniki ustawień / WattWatch menu: device cards with battery level and settings toggles">
</p>

---

## 🇵🇱 Polski

**WattWatch** pokazuje procent baterii myszy **Logitech G Pro X Superlight 2** i słuchawek
**Razer BlackShark V2 Pro (2023)** na pasku zadań – obok zegara – oraz w małym widgecie na pulpicie.
Działa **bez Logitech G HUB i bez Razer Synapse**, nie łączy się z internetem i zajmuje ~13 MB pamięci.

### ✨ Funkcje

**Ikony obok zegara** – osobno mysz i słuchawki, w jednym z dwóch stylów:

<img src="docs/tray-icons.png" width="400" alt="Górny rząd: procent z paskiem. Dolny rząd: sylwetka myszy i słuchawek wypełniona jak bateria">

| Styl | Wygląd |
|---|---|
| **Procent** | liczba + pasek poziomu |
| **Ikona urządzenia** | sylwetka myszy / słuchawek wypełniona jak bateria – od razu widać, co jest czym |

🟢 dużo · 🟠 ≤ 35% · 🔴 ≤ 15% (czerwony cały kontur) · zielona liczba = ładowanie · szara = urządzenie wyłączone (ostatni znany poziom).
Po najechaniu dymek pokazuje „Mysz: 72%” / „Słuchawki: 49%”.

**Widget na pulpicie** – pełny albo minimalny:

<img src="docs/widget.png" alt="Widget pełny: nazwy urządzeń, stan i paski"> &nbsp; <img src="docs/widget-minimal.png" alt="Widget minimalny: ikona myszy 72%, ikona słuchawek 18% (ładowanie)">

- przezroczystość 0–50%, opcjonalnie zawsze na wierzchu,
- **zapamiętuje położenie** – stoi dokładnie tam, gdzie go postawisz (także na pasku drugiego monitora),
- **blokada położenia**, żeby go przypadkiem nie przesunąć.

**Do tego:**
- menu w stylu Windows 11 (lewy lub prawy klik na ikonę), jasny / ciemny motyw jak w systemie,
- odświeżanie co 30 s, 1, 2, 5, 15, 30, 45 min albo co godzinę,
- powiadomienie o niskiej baterii, autostart z Windows,
- język polski / angielski / jak w systemie – zmiana od razu, bez restartu.

### 📥 Instalacja

1. Pobierz z [**Releases**](../../releases/latest):
   - **`WattWatch.zip`** – samodzielny `.exe`, działa od razu *(polecane)*,
   - `WattWatch-lite.exe` – ~300 KB, wymaga [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Wypakuj `WattWatch.exe` w stałe miejsce (np. `C:\Programy\WattWatch\`) i uruchom.
3. Kliknij ikonę → włącz **„Uruchamiaj razem z Windows”**.

> **SmartScreen:** plik nie jest podpisany certyfikatem, więc Windows może pokazać „Nieznany wydawca”.
> Kliknij **Więcej informacji → Uruchom mimo to**.

> **Nie widać ikon obok zegara?** Windows 11 chowa nowe ikony pod strzałką `^`. Przeciągnij je na pasek
> albo w menu WattWatch wybierz *Ikony na pasku zadań → Przypnij ikony obok zegara…*

### 🎧 Obsługiwane urządzenia

| Urządzenie | Połączenie | Protokół |
|---|---|---|
| Logitech G Pro X Superlight 2 | odbiornik LIGHTSPEED (`046D:C54D`) lub kabel | HID++ 2.0 – Unified Battery `0x1004` |
| Inne myszy Logitech z HID++ 2.0 | LIGHTSPEED / Unifying / kabel | `0x1004` lub Battery Status `0x1000` |
| Razer BlackShark V2 Pro (2023) | odbiornik 2.4 GHz (`1532:0555`) | protokół „PA” (raporty 64 B) |

Uśpiona mysz odpowiada po ~1 s (odbiornik musi ją wybudzić) – WattWatch na to czeka. Wyłączone urządzenie
pokazuje ostatni znany poziom na szaro, a odczyt jest ponawiany coraz rzadziej.

### 🔒 Prywatność

WattWatch **nie wysyła żadnych danych** – nie ma telemetrii ani połączeń sieciowych. Zapisuje tylko na Twoim komputerze:

| Co | Gdzie |
|---|---|
| ustawienia i położenie widgetu (`settings.json`) | `%APPDATA%\WattWatch\` |
| log (`log.txt`, max 256 KB) | `%APPDATA%\WattWatch\` |
| autostart – tylko jeśli go włączysz | rejestr `HKCU\…\CurrentVersion\Run` → `WattWatch` |

**Odinstalowanie:** wyłącz autostart w menu, zamknij aplikację, usuń `WattWatch.exe` i folder `%APPDATA%\WattWatch`.

### 🛠️ Budowanie ze źródeł

Wymagany [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/Grayekk/wattwatch
cd wattwatch
dotnet run --project src/WattWatch

# samodzielny WattWatch.exe (bez kompresji – kompresja potraja zużycie RAM)
dotnet publish src/WattWatch -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Wydania budują się automatycznie (GitHub Actions) po wypchnięciu taga `v*`.
Nowe urządzenie = klasa implementująca `IBatteryProvider` + dopisanie jej w `TrayApp.cs`.

---

## 🇬🇧 English

**WattWatch** shows the battery level of a **Logitech G Pro X Superlight 2** mouse and a
**Razer BlackShark V2 Pro (2023)** headset in the Windows taskbar – right next to the clock – and in a small desktop widget.
It works **without Logitech G HUB or Razer Synapse**, never goes online and uses ~13 MB of memory.

### ✨ Features

**Tray icons** – one for the mouse, one for the headset, in two styles:

| Style | Looks like |
|---|---|
| **Percentage** | number + level bar |
| **Device icon** | mouse / headset silhouette filled like a battery – instantly tells which is which |

🟢 plenty · 🟠 ≤ 35% · 🔴 ≤ 15% (whole outline turns red) · green number = charging · grey = device off (last known level).
Hover for “Mouse: 72%” / “Headset: 49%”.

**Desktop widget** – full or minimal (see screenshots above):
- 0–50% transparency, optional always-on-top,
- **remembers its position** – stays exactly where you put it (even on a second monitor's taskbar),
- **position lock** so you don't move it by accident.

**Also:**
- Windows 11–style menu (left or right click), follows the system light / dark theme,
- refresh every 30 s, 1, 2, 5, 15, 30, 45 min or every hour,
- low battery notifications, start with Windows,
- Polish / English / same as Windows – switches instantly, no restart.

### 📥 Install

1. Download from [**Releases**](../../releases/latest):
   - **`WattWatch.zip`** – self-contained `.exe`, just run it *(recommended)*,
   - `WattWatch-lite.exe` – ~300 KB, needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Put `WattWatch.exe` somewhere permanent (e.g. `C:\Programs\WattWatch\`) and run it.
3. Click the icon → turn on **“Start with Windows”**.

> **SmartScreen:** the file isn't code-signed, so Windows may say “Unknown publisher”.
> Click **More info → Run anyway**.

> **Icons not next to the clock?** Windows 11 hides new icons under the `^` arrow. Drag them onto the taskbar
> or use *Taskbar icons → Pin icons next to the clock…* in the WattWatch menu.

### 🎧 Supported devices

| Device | Connection | Protocol |
|---|---|---|
| Logitech G Pro X Superlight 2 | LIGHTSPEED receiver (`046D:C54D`) or cable | HID++ 2.0 – Unified Battery `0x1004` |
| Other Logitech mice with HID++ 2.0 | LIGHTSPEED / Unifying / cable | `0x1004` or Battery Status `0x1000` |
| Razer BlackShark V2 Pro (2023) | 2.4 GHz receiver (`1532:0555`) | “PA” protocol (64-byte reports) |

### 🔒 Privacy

WattWatch **sends no data anywhere** – no telemetry, no network access. It only writes to your own PC:
`%APPDATA%\WattWatch\` (settings, widget position, log) and – only if you enable it – the
`HKCU\…\CurrentVersion\Run` autostart entry.

**Uninstall:** turn off autostart in the menu, exit, delete `WattWatch.exe` and `%APPDATA%\WattWatch`.

### 🛠️ Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):
`git clone https://github.com/Grayekk/wattwatch && cd wattwatch && dotnet run --project src/WattWatch`

---

## 🙏 Podziękowania / Credits

- Razer “PA” frame format – reverse-engineered by the [OpenRazer](https://github.com/openrazer/openrazer) community (PR #2862).
- Logitech HID++ – documented by the [Solaar](https://github.com/pwr-Solaar/Solaar) project.

WattWatch nie jest powiązany z Logitech ani Razer · WattWatch is not affiliated with Logitech or Razer.
Nazwy produktów należą do ich właścicieli · Product names belong to their respective owners.

[MIT License](LICENSE) © 2026 Grayekk
