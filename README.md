<p align="center"><img src="docs/icon.png" width="104" alt="WattWatch"></p>

<h1 align="center">WattWatch</h1>

<p align="center">
  <b>Bateria myszy, słuchawek, klawiatury i pada obok zegara w Windows</b><br>
  <i>Mouse, headset, keyboard & controller battery right next to the Windows clock</i>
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

**WattWatch** pokazuje procent baterii Twoich urządzeń bezprzewodowych na pasku zadań – obok zegara –
oraz w małym widgecie na pulpicie: **myszy i klawiatury Logitech i Razer, słuchawki Razer i Logitech G,
słuchawki HyperX Cloud III S, pady Xbox oraz wszystko na Bluetooth**, czego baterię zna Windows (np. słuchawki douszne).
Urządzenia **wykrywają się same** – widzisz to, co masz włączone. Działa **bez G HUB i Synapse**,
nie wysyła żadnych danych i zajmuje ~15 MB pamięci. Nowe wersje instaluje **jednym kliknięciem** (baner w menu).

### ✨ Funkcje

**Ikona obok zegara** – domyślnie **logo WattWatch**; poziomy baterii widać po najechaniu (dymek z listą urządzeń),
w menu i w widgecie. W menu (*Ikony na pasku zadań*) przełączysz na **jedną ikonę z najniższym poziomem baterii**
albo na **osobną ikonę dla każdego urządzenia**. Wyłączone urządzenia znikają same.

<img src="docs/tray-icons.png" width="480" alt="Górny rząd: styl Procent. Dolny rząd: styl Ikona – bateria zbiorcza, mysz, klawiatura, słuchawki, douszne, pad">

| Styl | Wygląd |
|---|---|
| **Procent** | liczba + pasek poziomu |
| **Ikona** | bateria (ikona zbiorcza) albo sylwetka urządzenia – mysz, klawiatura, słuchawki, **douszne**, pad – wypełniona jak bateria |

Rodzaj rozpoznaje się sam (np. „MeloBuds” → douszne), a w *Urządzenia → [urządzenie]* możesz wybrać ikonę ręcznie.

🟢 dużo · 🟠 ≤ 35% · 🔴 ≤ 15% (czerwony cały kontur) · zielona liczba = ładowanie · szara = urządzenie wyłączone (ostatni znany poziom).
Po najechaniu dymek pokazuje „Mysz: 72%” / „Słuchawki: 49%”.

**Widget na pulpicie** – pełny albo minimalny:

<img src="docs/widget.png" alt="Widget pełny: nazwy urządzeń, stan i paski"> &nbsp; <img src="docs/widget-minimal.png" alt="Widget minimalny: ikona myszy 72%, ikona słuchawek 18% (ładowanie)">

- przezroczystość 0–50%, opcjonalnie zawsze na wierzchu,
- **zapamiętuje położenie** – stoi dokładnie tam, gdzie go postawisz (także na pasku drugiego monitora),
- **blokada położenia**, żeby go przypadkiem nie przesunąć,
- **kolor aplikacji**: zielony, czerwony, pomarańczowy, żółty, niebieski, indygo, fioletowy albo biały (menu → *Kolor aplikacji*),
- **chowanie po najechaniu** – widget znika pod kursorem i przepuszcza kliknięcia do okna pod spodem (z **Ctrl** zostaje, żeby go przesunąć).

**Do tego:**
- **Urządzenia** w menu: dla każdego wykrytego urządzenia „Pokazuj” i wybór ikony; „Ukrywaj wyłączone urządzenia”,
- menu w stylu Windows 11 (lewy lub prawy klik na ikonę), jasny / ciemny motyw jak w systemie,
- odświeżanie co 30 s, 1, 2, 5, 15, 30, 45 min albo co godzinę – a po włączeniu / podłączeniu urządzenia,
  połączeniu Bluetooth i wybudzeniu komputera **od razu** (ok. 2 s),
- **powiadomienia**: niski poziom (próg 10–30%, ogólnie albo osobno dla urządzenia) i **„naładowano”** na ładowarce (80 / 90 / 100%),
- **szacowany czas pracy**, np. „Mysz · ok. 3 dni” – liczony z tempa rozładowania od ostatniego ładowania,
- **własne nazwy** urządzeń i **kolejność** (Przesuń wyżej / niżej),
- **„Moje urządzenie nie działa”** – kopiuje opis urządzeń (bez numerów seryjnych i adresów) do zgłoszenia na GitHubie,
- autostart z Windows,
- język polski / angielski / jak w systemie – zmiana od razu, bez restartu.

### 📥 Instalacja – jedna komenda

Wklej w **cmd** albo **PowerShell** (bez uprawnień administratora):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/install.ps1 | iex"
```

Pobiera najnowszą wersję do `%LOCALAPPDATA%\Programs\WattWatch`, dodaje skrót w menu Start i autostart, uruchamia
aplikację. **Ta sama komenda aktualizuje** do najnowszej wersji (ustawienia zostają). Bez ostrzeżenia SmartScreen.

Odinstalowanie (aplikacja, skrót, autostart, ustawienia):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/uninstall.ps1 | iex"
```

<details><summary>Ręcznie, bez komendy</summary>

1. Pobierz z [**Releases**](../../releases/latest): **`WattWatch.zip`** (samodzielny `.exe`) albo `WattWatch-lite.exe`
   (~300 KB, wymaga [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).
2. Wypakuj `WattWatch.exe` w stałe miejsce i uruchom; w menu włącz **„Uruchamiaj razem z Windows”**.
3. Plik nie jest podpisany certyfikatem – SmartScreen może pokazać „Nieznany wydawca” → **Więcej informacji → Uruchom mimo to**.

</details>

> **Nie widać ikon obok zegara?** Windows 11 chowa nowe ikony pod strzałką `^`. Przeciągnij je na pasek
> albo w menu WattWatch wybierz *Ikony na pasku zadań → Przypnij ikony obok zegara…*

### 🎧 Obsługiwane urządzenia

| Urządzenia | Połączenie | Jak | Sprawdzone |
|---|---|---|---|
| **Logitech** – myszy i klawiatury (G Pro X Superlight 2, G502 X, MX…) | LIGHTSPEED / Unifying / Bolt / kabel | HID++ 2.0: `0x1004`, `0x1000`, `0x1001` | ✅ Superlight 2 |
| **Logitech G** – słuchawki (G733, G PRO X / X 2, G933/G935, G533…) | odbiornik | HID++ `0x1F20` | – |
| **Razer** – słuchawki BlackShark V2 Pro (2023) | odbiornik 2.4 GHz | protokół „PA” | ✅ |
| **HyperX** – słuchawki Cloud III S Wireless | odbiornik USB (`03F0:02CC`) | raport `0x0C` (jak NGENUITY) | – |
| **Razer** – myszy i klawiatury bezprzewodowe (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow…) | HyperSpeed / dock / kabel | raport 90 B (`0x07:0x80`), ~90 modeli z OpenRazer | – |
| **Pady Xbox** (Series X\|S, One, Elite) | Xbox Wireless Adapter / USB | XInput – 4 poziomy (≈) | – |
| **Bluetooth** – słuchawki, douszne, myszy, klawiatury, pady | Bluetooth | poziom, który pokazuje Windows | ✅ QCY MeloBuds N70 |

„–” = zaimplementowane według dokumentacji i sprawdzonych projektów (OpenRazer, Solaar, HeadsetControl, HaloBattery),
ale bez testu na prawdziwym urządzeniu. Masz takie? Zgłoś w Issues, czy działa.

Uśpiona mysz Logitech odpowiada po ~1 s (odbiornik musi ją wybudzić) – WattWatch na to czeka.
Mysz na kablu jest rozpoznawana jako to samo urządzenie co przez odbiornik.

### 🔒 Prywatność

WattWatch **nie wysyła żadnych danych** – nie ma telemetrii ani kont. Jedyne połączenie z internetem to
**sprawdzanie aktualizacji**: co kilka godzin zwykłe zapytanie do GitHuba o najnowsze wydanie (`api.github.com`),
a po kliknięciu banera – pobranie nowej wersji z GitHuba, sprawdzenie jej sumy SHA-256 i podmiana pliku.
Wyłączysz to w menu: **Sprawdzaj aktualizacje**. Zapisuje tylko na Twoim komputerze:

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

**WattWatch** shows the battery level of your wireless gear in the Windows taskbar – right next to the clock – and in a
small desktop widget: **Logitech and Razer mice and keyboards, Razer, Logitech G and HyperX Cloud III S headsets, Xbox controllers and any
Bluetooth device** whose battery Windows knows (e.g. earbuds). Devices are **detected automatically** – you see what's
switched on. Works **without G HUB or Synapse**, sends no data, ~15 MB of memory. New versions install **in one click**
(banner in the menu).

### ✨ Features

**Tray icon** – by default **the WattWatch logo**; battery levels are in its tooltip, the menu and the widget.
In the menu (*Taskbar icons*) you can switch to **one icon showing the lowest battery level** or to **a separate icon per
device**. Devices that are off disappear.

| Style | Looks like |
|---|---|
| **Percentage** | number + level bar |
| **Icon** | a battery (summary icon) or the device silhouette – mouse, keyboard, headset, **earbuds**, controller – filled like a battery |

The device type is detected automatically (e.g. “MeloBuds” → earbuds); you can pick the icon by hand in *Devices → [device]*.

🟢 plenty · 🟠 ≤ 35% · 🔴 ≤ 15% (whole outline turns red) · green number = charging · grey = device off (last known level).
Hover for “Mouse: 72%” / “Headset: 49%”.

**Desktop widget** – full or minimal (see screenshots above):
- 0–50% transparency, optional always-on-top,
- **remembers its position** – stays exactly where you put it (even on a second monitor's taskbar),
- **position lock** so you don't move it by accident,
- **app color**: green, red, orange, yellow, blue, indigo, violet or white (menu → *App color*),
- **hide on hover** – the widget disappears under the cursor and lets clicks through to the window below (hold **Ctrl** to keep it, e.g. to move it).

**Also:**
- **Devices** menu: “Show” and icon choice for every detected device; “Hide devices that are off”,
- Windows 11–style menu (left or right click), follows the system light / dark theme,
- refresh every 30 s, 1, 2, 5, 15, 30, 45 min or every hour – and **instantly** (~2 s) when a device is plugged in /
  switched on, Bluetooth connects or the PC wakes up,
- **notifications**: low battery (10–30% threshold, global or per device) and **“charged”** on the charger (80 / 90 / 100%),
- **estimated time left**, e.g. “Mouse · about 3 days left” – from the discharge rate since the last charge,
- **custom device names** and **order** (Move up / down),
- **“My device isn't supported”** – copies a device description (no serial numbers or addresses) for a GitHub issue,
- start with Windows,
- Polish / English / same as Windows – switches instantly, no restart.

### 📥 Install – one command

Paste into **cmd** or **PowerShell** (no admin rights needed):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/install.ps1 | iex"
```

Downloads the latest version to `%LOCALAPPDATA%\Programs\WattWatch`, adds a Start menu shortcut and autostart, runs the
app. **The same command updates** to the latest version (settings are kept). No SmartScreen warning.

Uninstall (app, shortcut, autostart, settings):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/uninstall.ps1 | iex"
```

<details><summary>Manually, without the command</summary>

1. Download from [**Releases**](../../releases/latest): **`WattWatch.zip`** (self-contained `.exe`) or `WattWatch-lite.exe`
   (~300 KB, needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).
2. Put `WattWatch.exe` somewhere permanent and run it; turn on **“Start with Windows”** in the menu.
3. The file isn't code-signed – SmartScreen may say “Unknown publisher” → **More info → Run anyway**.

</details>

> **Icons not next to the clock?** Windows 11 hides new icons under the `^` arrow. Drag them onto the taskbar
> or use *Taskbar icons → Pin icons next to the clock…* in the WattWatch menu.

### 🎧 Supported devices

| Devices | Connection | How | Tested |
|---|---|---|---|
| **Logitech** mice & keyboards | LIGHTSPEED / Unifying / Bolt / cable | HID++ 2.0: `0x1004`, `0x1000`, `0x1001` | ✅ Superlight 2 |
| **Logitech G** headsets (G733, G PRO X / X 2, G933/G935, G533…) | receiver | HID++ `0x1F20` | – |
| **Razer** BlackShark V2 Pro (2023) headset | 2.4 GHz receiver | “PA” protocol | ✅ |
| **HyperX** Cloud III S Wireless headset | USB dongle (`03F0:02CC`) | report `0x0C` (as NGENUITY) | – |
| **Razer** wireless mice & keyboards (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow…) | HyperSpeed / dock / cable | 90-byte report (`0x07:0x80`), ~90 models from OpenRazer | – |
| **Xbox controllers** (Series X\|S, One, Elite) | Xbox Wireless Adapter / USB | XInput – 4 levels (≈) | – |
| **Bluetooth** headsets, earbuds, mice, keyboards, controllers | Bluetooth | the level Windows shows | ✅ QCY MeloBuds N70 |

“–” = implemented from documentation and proven projects (OpenRazer, Solaar, HeadsetControl, HaloBattery), not yet
tested on real hardware. Got one? Let us know in Issues.

### 🔒 Privacy

WattWatch **sends no data anywhere** – no telemetry, no accounts. Its only network access is the **update check**: every
few hours a plain request to GitHub for the latest release (`api.github.com`), and – when you click the banner – downloading
the new version from GitHub, verifying its SHA-256 and swapping the file. Turn it off in the menu: **Check for updates**.
It only writes to your own PC:
`%APPDATA%\WattWatch\` (settings, widget position, log) and – only if you enable it – the
`HKCU\…\CurrentVersion\Run` autostart entry.

**Uninstall:** turn off autostart in the menu, exit, delete `WattWatch.exe` and `%APPDATA%\WattWatch`.

### 🛠️ Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):
`git clone https://github.com/Grayekk/wattwatch && cd wattwatch && dotnet run --project src/WattWatch`

---

## 🙏 Podziękowania / Credits

- Razer “PA” frame format – reverse-engineered by the [OpenRazer](https://github.com/openrazer/openrazer) community (PR #2862).
- Logitech HID++ – documented by the [Solaar](https://github.com/pwr-Solaar/Solaar) project; Logitech G headsets – [HeadsetControl](https://github.com/Sapd/HeadsetControl).
- Razer mouse table and many device details – [HaloBattery](https://github.com/HeyOkay/HaloBattery).
- HyperX Cloud III S Wireless – [HyperHeadset](https://github.com/LennardKittner/HyperHeadset) and its NGENUITY USB captures.

WattWatch nie jest powiązany z Logitech ani Razer · WattWatch is not affiliated with Logitech or Razer.
Nazwy produktów należą do ich właścicieli · Product names belong to their respective owners.

[MIT License](LICENSE) © 2026 Grayekk
