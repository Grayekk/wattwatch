<p align="center"><img src="docs/icon.png" width="96" alt="WattWatch"></p>

<h1 align="center">WattWatch</h1>

<p align="center">
  <b>Bateria myszy, słuchawek, klawiatury i pada – obok zegara w Windows</b><br>
  <i>Mouse, headset, keyboard & controller battery – right next to the Windows clock</i>
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/Grayekk/wattwatch?label=release&color=3DD68C" alt="Release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet" alt=".NET 10">
  <img src="https://img.shields.io/badge/RAM-~15%20MB-555" alt="~15 MB RAM">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-lightgrey" alt="MIT"></a>
</p>

<p align="center">
  🌐 <a href="https://grayekk.github.io/wattwatch/"><b>grayekk.github.io/wattwatch</b></a> &nbsp;·&nbsp;
  🇵🇱 <a href="#-polski"><b>Polski</b></a> &nbsp;·&nbsp; 🇬🇧 <a href="#-english"><b>English</b></a>
</p>

---

## 🇵🇱 Polski

<table>
  <tr>
    <td align="center" valign="top"><img src="docs/menu-pl.png" width="330" alt="Menu WattWatch: karty urządzeń z poziomem baterii i szacowanym czasem pracy, przełączniki ustawień"><br><sub>Menu – lewy lub prawy klik na ikonę</sub></td>
    <td align="center" valign="top">
      <img src="docs/widget-pl.gif" alt="Widget pełny: nazwy, stan, szacowany czas pracy i paski"><br><sub>Widget na pulpicie – pełny</sub><br><br>
      <img src="docs/widget-minimal-pl.gif" alt="Widget minimalny: ikona i procent dla myszy, słuchawek i dousznych"><br><sub>…albo minimalny</sub><br><br>
      <img src="docs/tray-icons.gif" width="300" alt="Style ikon na pasku: procent albo sylwetka urządzenia wypełniona jak bateria"><br><sub>Ikony na pasku zadań</sub>
    </td>
  </tr>
</table>

**WattWatch** pokazuje procent baterii Twoich urządzeń bezprzewodowych obok zegara i w małym widgecie na pulpicie:
**myszy i klawiatury Logitech, Razer, SteelSeries, Corsair i MCHOSE, słuchawki Razer, Logitech G, SteelSeries, Corsair
i HyperX, pady PlayStation, Xbox, 8BitDo i Switch oraz wszystko na Bluetooth**, czego baterię zna Windows (np. słuchawki
douszne). Urządzenia **wykrywają się same** – widzisz to, co masz włączone. Bez G HUB, Synapse, iCUE, GG i innych
programów producentów.

### 📥 Instalacja – jedna komenda

Wklej w **cmd** albo **PowerShell** (bez uprawnień administratora):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/install.ps1 | iex"
```

Instaluje do `%LOCALAPPDATA%\Programs\WattWatch`, dodaje skrót w menu Start i autostart, uruchamia aplikację – bez
ostrzeżenia SmartScreen. Kolejne wersje: **jedno kliknięcie w baner** w menu aplikacji (albo ta sama komenda).

<details><summary>Odinstalowanie · instalacja ręczna</summary>

Odinstalowanie (aplikacja, skrót, autostart, ustawienia):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/uninstall.ps1 | iex"
```

Ręcznie: pobierz z [**Releases**](../../releases/latest) **`WattWatch.zip`** (samodzielny `.exe`) albo `WattWatch-lite.exe`
(~300 KB, wymaga [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)), wypakuj w stałe miejsce
i uruchom. Plik nie jest podpisany certyfikatem – SmartScreen może pokazać „Nieznany wydawca” → **Więcej informacji → Uruchom mimo to**.

</details>

> **Nie widać ikony obok zegara?** Windows 11 chowa nowe ikony pod strzałką `^` – przeciągnij ją na pasek
> albo w menu wybierz *Ikony na pasku zadań → Przypnij ikony obok zegara…*

### ✨ Co potrafi

| | |
|---|---|
| 🔋 **Pasek zadań** | logo WattWatch, najniższy poziom baterii albo osobna ikona dla każdego urządzenia; po najechaniu – lista urządzeń |
| 🪟 **Widget** | pełny lub minimalny, przezroczystość 0–50%, zawsze na wierzchu, **pamięta położenie**, blokada, **chowa się pod kursorem** i przepuszcza kliknięcia (Ctrl – pokaż) |
| ⚡ **Od razu** | włączenie / podłączenie urządzenia, Bluetooth, wybudzenie komputera → nowy odczyt w ~2 s; wyłączone urządzenia znikają same |
| ⏱️ **Czas pracy** | szacowany z tempa rozładowania, np. „Mysz · ok. 7 dni” |
| 🔔 **Powiadomienia** | niski poziom (10–30%, też osobno dla urządzenia) i „naładowano” na ładowarce (80 / 90 / 100%) |
| 🎨 **Kolor aplikacji** | zielony, czerwony, pomarańczowy, żółty, niebieski, indygo, fioletowy, biały – motyw jasny / ciemny jak w Windows |
| 🖱️ **Urządzenia** | własne nazwy, kolejność, ikona (mysz, klawiatura, słuchawki, douszne, pad), pokaż / ukryj |
| 🔄 **Aktualizacje** | baner w menu → jedno kliknięcie (pobranie z GitHuba, weryfikacja SHA-256, restart) |
| 🌍 **Język** | polski / angielski / jak w systemie, bez restartu |

<p align="center"><img src="docs/colors-pl.png" alt="Menu WattWatch w kolorach: zielonym, niebieskim, fioletowym, czerwonym, żółtym i białym"><br><sub>Kolor aplikacji – menu → <i>Kolor aplikacji</i></sub></p>

<p align="center"><img src="docs/devices-pl.png" width="760" alt="Menu Urządzenia: lista wykrytych urządzeń; podmenu urządzenia z nazwą, kolejnością, progiem niskiej baterii i wyborem ikony"><br><sub>Urządzenia – każde z własnymi ustawieniami</sub></p>

### 🎧 Obsługiwane urządzenia

| Urządzenia | Połączenie | Sprawdzone |
|---|---|---|
| **Logitech** – myszy i klawiatury (G Pro X Superlight 2, G502 X, MX…) | LIGHTSPEED / Unifying / Bolt / kabel | ✅ Superlight 2 |
| **Logitech G** – słuchawki (G733, G PRO X / X 2, G933 / G935, G533…) | odbiornik | – |
| **Razer** – słuchawki BlackShark V2 Pro (2023) | odbiornik 2.4 GHz | ✅ |
| **Razer** – myszy i klawiatury (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow… ~90 modeli) | HyperSpeed / dock / kabel | – |
| **SteelSeries** – słuchawki Arctis Nova 7 / 5 / 3, Nova Pro Wireless, Arctis 7+ / 7 / 9 / 1 / Pro, GameBuds | odbiornik / stacja bazowa | – |
| **SteelSeries** – myszy Aerox 3 / 5 / 9 Wireless, Rival 3 Wireless | odbiornik 2.4 GHz | – |
| **Corsair** – słuchawki Void / HS70 Wireless, Virtuoso RGB Wireless SE / XT | odbiornik / kabel | – |
| **Corsair** – myszy i klawiatury Slipstream: M65 RGB Ultra, M75, Dark Core RGB Pro SE, K65 PLUS Wireless | odbiornik / kabel | – |
| **MCHOSE** – myszy M7 / L7 / A7, A7 V2 Pro / Ultra, G7, A5 Pro Max | odbiornik 2.4 GHz / kabel | – |
| **HyperX** – słuchawki Cloud III S Wireless | odbiornik USB | ✅ |
| **PlayStation** – DualSense, DualSense Edge, DualShock 4 ¹ | USB / Bluetooth | – |
| **8BitDo** – Ultimate 2, Pro 2 / 3, SN30 / SF30 Pro ¹ | odbiornik / USB / Bluetooth | – |
| **Nintendo Switch** – Pro Controller, Joy-Cony i pady w trybie Switch – 5 poziomów (≈) | Bluetooth | – |
| **Pady Xbox** (Series X\|S, One, Elite) i zgodne (8BitDo w trybie X) – 4 poziomy (≈) | Xbox Wireless Adapter / USB | – |
| **Bluetooth** – słuchawki, douszne, myszy, klawiatury, pady | Bluetooth | ✅ QCY MeloBuds N70 |

¹ Przez Bluetooth (i 8BitDo w trybie D) poziom widać, gdy pad pracuje w trybie pełnym – włącza go Steam albo gra.
WattWatch sam go nie przełącza, bo wtedy gry na DirectInput przestają widzieć pada.

„–” = zrobione według dokumentacji i sprawdzonych projektów (OpenRazer, Solaar, HeadsetControl, sterowniki Linuksa,
SDL, HaloBattery), ale jeszcze bez testu na prawdziwym sprzęcie. **Masz takie urządzenie? Zostań testerem** –
wystarczy [krótki raport z testu](../../issues/new?template=device-test.yml), także gdy wszystko działa.
Twoje nie działa? Menu → *Urządzenia → Moje urządzenie nie działa…* skopiuje opis do zgłoszenia w [Issues](../../issues).

<details><summary>🔒 Prywatność i pliki</summary>

WattWatch **nie wysyła żadnych danych** – nie ma telemetrii ani kont. Jedyne połączenie z internetem to **sprawdzanie
aktualizacji**: co kilka godzin zapytanie do GitHuba o najnowsze wydanie, a po kliknięciu banera pobranie nowej wersji
i sprawdzenie jej sumy SHA-256. Wyłączysz to w menu: **Sprawdzaj aktualizacje**.

| Co | Gdzie |
|---|---|
| ustawienia, położenie widgetu, historia baterii (`settings.json`) | `%APPDATA%\WattWatch\` |
| log (`log.txt`, max 256 KB) | `%APPDATA%\WattWatch\` |
| autostart – tylko jeśli go włączysz | rejestr `HKCU\…\CurrentVersion\Run` → `WattWatch` |

</details>

<details><summary>🛠️ Budowanie ze źródeł</summary>

Wymagany [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```powershell
git clone https://github.com/Grayekk/wattwatch
cd wattwatch
dotnet run --project src/WattWatch

# samodzielny WattWatch.exe (bez kompresji – kompresja potraja zużycie RAM)
dotnet publish src/WattWatch -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Wydania budują się same (GitHub Actions) po wypchnięciu taga `v*`. Nowe urządzenie = klasa implementująca
`IDeviceSource` w `src/WattWatch/Devices` + dopisanie jej w `TrayApp.cs`.

</details>

---

## 🇬🇧 English

<table>
  <tr>
    <td align="center" valign="top"><img src="docs/menu-en.png" width="330" alt="WattWatch menu: device cards with battery level and estimated time left, settings toggles"><br><sub>Menu – left or right click the icon</sub></td>
    <td align="center" valign="top">
      <img src="docs/widget-en.gif" alt="Full widget: names, status, time left and level bars"><br><sub>Desktop widget – full</sub><br><br>
      <img src="docs/widget-minimal-en.gif" alt="Minimal widget: icon and percentage for mouse, headset and earbuds"><br><sub>…or minimal</sub><br><br>
      <img src="docs/tray-icons.gif" width="300" alt="Tray icon styles: percentage or a device silhouette filled like a battery"><br><sub>Taskbar icons</sub>
    </td>
  </tr>
</table>

**WattWatch** shows the battery level of your wireless gear next to the clock and in a small desktop widget:
**Logitech, Razer, SteelSeries, Corsair and MCHOSE mice and keyboards, Razer, Logitech G, SteelSeries, Corsair and HyperX
headsets, PlayStation, Xbox, 8BitDo and Switch controllers and any Bluetooth device** whose battery Windows knows (e.g.
earbuds). Devices are **detected automatically** – you see what's switched on. No G HUB, Synapse, iCUE, GG or other
vendor software needed.

### 📥 Install – one command

Paste into **cmd** or **PowerShell** (no admin rights needed):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/install.ps1 | iex"
```

Installs to `%LOCALAPPDATA%\Programs\WattWatch`, adds a Start menu shortcut and autostart, runs the app – no SmartScreen
warning. New versions: **one click on the banner** in the app's menu (or the same command).

<details><summary>Uninstall · manual install</summary>

Uninstall (app, shortcut, autostart, settings):

```cmd
powershell -ExecutionPolicy Bypass -c "irm https://raw.githubusercontent.com/Grayekk/wattwatch/main/uninstall.ps1 | iex"
```

Manually: download **`WattWatch.zip`** (self-contained `.exe`) or `WattWatch-lite.exe` (~300 KB, needs the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)) from [**Releases**](../../releases/latest),
put it somewhere permanent and run it. The file isn't code-signed – SmartScreen may say “Unknown publisher” → **More info → Run anyway**.

</details>

> **Icon not next to the clock?** Windows 11 hides new icons under the `^` arrow – drag it onto the taskbar
> or use *Taskbar icons → Pin icons next to the clock…* in the menu.

### ✨ What it does

| | |
|---|---|
| 🔋 **Taskbar** | the WattWatch logo, the lowest battery level or a separate icon per device; hover for the device list |
| 🪟 **Widget** | full or minimal, 0–50% transparency, always on top, **remembers its position**, lock, **hides under the cursor** and lets clicks through (hold Ctrl to show) |
| ⚡ **Instant** | device switched on / plugged in, Bluetooth connects, PC wakes up → new reading in ~2 s; devices that are off disappear |
| ⏱️ **Time left** | estimated from the discharge rate, e.g. “Mouse · about 7 days left” |
| 🔔 **Notifications** | low battery (10–30%, also per device) and “charged” on the charger (80 / 90 / 100%) |
| 🎨 **App color** | green, red, orange, yellow, blue, indigo, violet, white – light / dark theme like Windows |
| 🖱️ **Devices** | custom names, order, icon (mouse, keyboard, headset, earbuds, controller), show / hide |
| 🔄 **Updates** | banner in the menu → one click (download from GitHub, SHA-256 check, restart) |
| 🌍 **Language** | Polish / English / same as Windows, no restart |

<p align="center"><img src="docs/colors-en.png" alt="WattWatch menu in green, blue, violet, red, yellow and white"><br><sub>App color – menu → <i>App color</i></sub></p>

<p align="center"><img src="docs/devices-en.png" width="760" alt="Devices menu: detected devices; a device's submenu with name, order, low battery threshold and icon choice"><br><sub>Devices – each with its own settings</sub></p>

### 🎧 Supported devices

| Devices | Connection | Tested |
|---|---|---|
| **Logitech** mice & keyboards (G Pro X Superlight 2, G502 X, MX…) | LIGHTSPEED / Unifying / Bolt / cable | ✅ Superlight 2 |
| **Logitech G** headsets (G733, G PRO X / X 2, G933 / G935, G533…) | receiver | – |
| **Razer** BlackShark V2 Pro (2023) headset | 2.4 GHz receiver | ✅ |
| **Razer** mice & keyboards (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow… ~90 models) | HyperSpeed / dock / cable | – |
| **SteelSeries** headsets Arctis Nova 7 / 5 / 3, Nova Pro Wireless, Arctis 7+ / 7 / 9 / 1 / Pro, GameBuds | dongle / base station | – |
| **SteelSeries** mice Aerox 3 / 5 / 9 Wireless, Rival 3 Wireless | 2.4 GHz receiver | – |
| **Corsair** headsets Void / HS70 Wireless, Virtuoso RGB Wireless SE / XT | dongle / cable | – |
| **Corsair** Slipstream mice & keyboards: M65 RGB Ultra, M75, Dark Core RGB Pro SE, K65 PLUS Wireless | receiver / cable | – |
| **MCHOSE** mice M7 / L7 / A7, A7 V2 Pro / Ultra, G7, A5 Pro Max | 2.4 GHz receiver / cable | – |
| **HyperX** Cloud III S Wireless headset | USB dongle | ✅ |
| **PlayStation** DualSense, DualSense Edge, DualShock 4 ¹ | USB / Bluetooth | – |
| **8BitDo** Ultimate 2, Pro 2 / 3, SN30 / SF30 Pro ¹ | receiver / USB / Bluetooth | – |
| **Nintendo Switch** Pro Controller, Joy-Con and pads in Switch mode – 5 levels (≈) | Bluetooth | – |
| **Xbox controllers** (Series X\|S, One, Elite) and compatible (8BitDo in X mode) – 4 levels (≈) | Xbox Wireless Adapter / USB | – |
| **Bluetooth** headsets, earbuds, mice, keyboards, controllers | Bluetooth | ✅ QCY MeloBuds N70 |

¹ Over Bluetooth (and 8BitDo in D mode) the level shows while the controller runs in its full mode – Steam or a game
turns it on. WattWatch doesn't switch it itself, because DirectInput games then stop seeing the controller.

“–” = implemented from documentation and proven projects (OpenRazer, Solaar, HeadsetControl, Linux drivers, SDL,
HaloBattery), not yet tested on real hardware. **Got one? Become a tester** – a
[short test report](../../issues/new?template=device-test.yml) is enough, also when everything works.
Yours doesn't work? Menu → *Devices → My device isn't supported…* copies a description for an [issue](../../issues).

<details><summary>🔒 Privacy & files</summary>

WattWatch **sends no data anywhere** – no telemetry, no accounts. Its only network access is the **update check**: every
few hours a request to GitHub for the latest release, and – when you click the banner – downloading the new version and
verifying its SHA-256. Turn it off in the menu: **Check for updates**. It only writes `%APPDATA%\WattWatch\` (settings,
widget position, battery history, log) and – only if you enable it – the `HKCU\…\CurrentVersion\Run` autostart entry.

</details>

<details><summary>🛠️ Build from source</summary>

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```powershell
git clone https://github.com/Grayekk/wattwatch
cd wattwatch
dotnet run --project src/WattWatch
```

A new device = a class implementing `IDeviceSource` in `src/WattWatch/Devices`, registered in `TrayApp.cs`.

</details>

---

## 🙏 Podziękowania / Credits

- Razer “PA” frame format – [OpenRazer](https://github.com/openrazer/openrazer) community (PR #2862).
- Logitech HID++ – [Solaar](https://github.com/pwr-Solaar/Solaar); Logitech G headsets – [HeadsetControl](https://github.com/Sapd/HeadsetControl).
- Razer mouse table, MCHOSE and many device details – [HaloBattery](https://github.com/HeyOkay/HaloBattery); MCHOSE protocol – [mchose-linux](https://github.com/alexfrih/mchose-linux).
- HyperX Cloud III S Wireless – [HyperHeadset](https://github.com/LennardKittner/HyperHeadset) and its NGENUITY USB captures.
- SteelSeries & Corsair headsets – [HeadsetControl](https://github.com/Sapd/HeadsetControl); SteelSeries mice – [rivalcfg](https://github.com/flozz/rivalcfg), [steel-mouse](https://github.com/yurtemre7/steel-mouse); Corsair Slipstream – [ckb-next](https://github.com/ckb-next/ckb-next), [OpenLinkHub](https://github.com/jurkovic-nikola/OpenLinkHub).
- PlayStation – Linux `hid-playstation` and [SDL](https://github.com/libsdl-org/SDL); Switch – [dekuNukem](https://github.com/dekuNukem/Nintendo_Switch_Reverse_Engineering) and SDL; 8BitDo – SDL and [8bitdo-ultimate2-linux](https://github.com/MiguelSanzBr/8bitdo-ultimate2-linux); hardware confirmations – [HaloBattery](https://github.com/HeyOkay/HaloBattery).

## ✍️ Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)
(once the project is accepted – until then releases are unsigned).

- **Committers and reviewers:** [Grayekk](https://github.com/Grayekk) · **Approvers:** [Grayekk](https://github.com/Grayekk)
- Only files built by GitHub Actions from this repository's source are signed; every release is approved by hand.
- **Privacy:** this program will not transfer any information to other networked systems unless specifically requested
  by the user, except the update check – a request to the GitHub API for the latest release (can be turned off in the
  menu: *Check for updates*).

WattWatch nie jest powiązany z wymienionymi producentami ani z Microsoft · WattWatch is not affiliated with Logitech,
Razer, SteelSeries, Corsair, HyperX, MCHOSE, Sony, Nintendo, 8BitDo or Microsoft. Nazwy produktów należą do ich właścicieli ·
Product names belong to their respective owners.

[MIT License](LICENSE) © 2026 Grayekk
