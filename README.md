<p align="center"><img src="docs/icon.png" width="96" alt="WattWatch"></p>

<h1 align="center">WattWatch</h1>

<p align="center">
  <b>Bateria myszy, słuchawek, klawiatury i pada – obok zegara w Windows</b><br>
  <i>Mouse, headset, keyboard & controller battery – right next to the Windows clock</i>
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/Grayekk/wattwatch?label=release&color=3DD68C" alt="Release"></a>
  <a href="../../releases"><img src="https://img.shields.io/github/downloads/Grayekk/wattwatch/total?color=3DD68C" alt="Downloads"></a>
  <a href="../../actions/workflows/release.yml"><img src="https://img.shields.io/github/actions/workflow/status/Grayekk/wattwatch/release.yml?branch=main&label=build" alt="Build"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/RAM-~15%20MB-555" alt="~15 MB RAM">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-lightgrey" alt="MIT"></a>
</p>

<p align="center">
  <a href="../../releases/latest/download/WattWatch.zip"><img src="https://img.shields.io/badge/%E2%AC%87%20Pobierz%20%C2%B7%20Download-WattWatch.zip-3DD68C?style=for-the-badge" alt="Pobierz / Download WattWatch.zip"></a>
</p>

<p align="center">
  <img src="docs/widget-pl.gif" width="358" alt="Widget WattWatch: mysz, słuchawki, pad i słuchawki douszne z poziomem baterii">
</p>

<p align="center">
  🌐 <a href="https://grayekk.github.io/wattwatch/"><b>Strona projektu · Website</b></a> &nbsp;·&nbsp;
  🇵🇱 <a href="#-polski"><b>Polski</b></a> &nbsp;·&nbsp; 🇬🇧 <a href="#-english"><b>English</b></a>
</p>

---

## 🇵🇱 Polski

<table>
  <tr>
    <td align="center" valign="top"><img src="docs/menu-pl.png" width="330" alt="Menu WattWatch: karty urządzeń z poziomem baterii i szacowanym czasem pracy, przełączniki ustawień"><br><sub>Menu – lewy lub prawy klik na ikonę</sub></td>
    <td align="center" valign="top">
      <img src="docs/widget-minimal-pl.gif" alt="Widget minimalny: ikona i procent dla myszy, słuchawek i dousznych"><br><sub>Widget minimalny (pełny – na górze strony)</sub><br><br>
      <img src="docs/tray-icons.gif" width="300" alt="Style ikon na pasku: procent albo sylwetka urządzenia wypełniona jak bateria"><br><sub>Ikony na pasku zadań</sub>
    </td>
  </tr>
</table>

**WattWatch** pokazuje procent baterii myszy, klawiatury, słuchawek i pada obok zegara i w małym widgecie na pulpicie.

- 🔌 **Bez programów producentów** – nie potrzebujesz G HUB, Synapse, iCUE ani GG (ale działa też obok nich)
- 🔍 **Wykrywa sam** – widzisz to, co masz włączone; nowy odczyt ~2 s po włączeniu urządzenia
- 🪶 **Lekki i prywatny** – ~15 MB RAM, bez telemetrii i kont, darmowy i open source

**Logitech · Razer · SteelSeries · Corsair · HyperX · MCHOSE · PlayStation · Xbox · 8BitDo · Nintendo Switch · Bluetooth**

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

> [!NOTE]
> **Nie widać ikony obok zegara?** Windows 11 chowa nowe ikony pod strzałką `^` – przeciągnij ją na pasek
> albo w menu wybierz *Ikony na pasku zadań → Przypnij ikony obok zegara…*

### ✨ Co potrafi

| | |
|---|---|
| 🔋 **Pasek zadań** | logo WattWatch, najniższy poziom baterii albo osobna ikona dla każdego urządzenia; po najechaniu – lista urządzeń |
| 🪟 **Widget** | pełny lub minimalny, **pionowo lub poziomo** (procent obok ikony albo pod nią), linie między urządzeniami, **własna ramka** (grubość, kolor, też według najniższej baterii), rogi, tło (też półprzezroczyste albo **bez tła**) i rozmiar 60–200% (też Ctrl + kółko myszy), przezroczystość 0–50%, zawsze na wierzchu, **pamięta położenie**, blokada, **chowa się pod kursorem** i przepuszcza kliknięcia (Ctrl – pokaż) |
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

| | Urządzenia | Połączenie | Status |
|:-:|---|---|---|
| 🖱️ | **Logitech** – myszy i klawiatury (G Pro X Superlight 2, G502 X PLUS, MX…) | LIGHTSPEED · Unifying · Bolt · kabel | ✅ Superlight 2, G502 X PLUS |
| 🖱️ | **Razer** – myszy i klawiatury (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow… ~45 modeli) | HyperSpeed · dock · kabel | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🖱️ | **SteelSeries** – Aerox 3 / 5 / 9 Wireless, Rival 3 Wireless | odbiornik 2.4 GHz | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🖱️ | **Corsair** Slipstream – M65 RGB Ultra, M75, Dark Core RGB Pro SE, K65 PLUS Wireless | odbiornik · kabel | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🖱️ | **MCHOSE** – M7 / L7 / A7, A7 V2 Pro / Ultra, G7, A5 Pro Max | odbiornik 2.4 GHz · kabel | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎧 | **Razer** – BlackShark V2 Pro (2023) | odbiornik 2.4 GHz | ✅ |
| 🎧 | **HyperX** – Cloud III S Wireless | odbiornik USB | ✅ |
| 🎧 | **Logitech G** – G733, G PRO X / X 2, G933 / G935, G533… | odbiornik | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎧 | **SteelSeries** – Arctis Nova 7 / 5 / 3, Nova Pro Wireless, Arctis 7+ / 7 / 9 / 1 / Pro, GameBuds | odbiornik · stacja bazowa | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎧 | **Corsair** – Void / HS70 Wireless, Virtuoso RGB Wireless SE / XT | odbiornik · kabel | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎮 | **PlayStation** – DualSense, DualSense Edge, DualShock 4 ¹ | USB · Bluetooth | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎮 | **Xbox** – Series X\|S, One, Elite i zgodne (8BitDo w trybie X) – 4 poziomy (≈) | Xbox Wireless Adapter · USB | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎮 | **8BitDo** – Ultimate 2, Pro 2 / 3, SN30 / SF30 Pro ¹ | odbiornik · USB · Bluetooth | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 🎮 | **Nintendo Switch** – Pro Controller, Joy-Cony i pady w trybie Switch – 5 poziomów (≈) | Bluetooth | [🧪&nbsp;szukamy&nbsp;testera](../../issues/1) |
| 📶 | **Bluetooth** – słuchawki, douszne, myszy, klawiatury, pady (to, czego baterię zna Windows) | Bluetooth | ✅ QCY MeloBuds N70 |

¹ Przez Bluetooth (i 8BitDo w trybie D) poziom widać, gdy pad pracuje w trybie pełnym – włącza go Steam albo gra.
WattWatch sam go nie przełącza, bo wtedy gry na DirectInput przestają widzieć pada.

> [!TIP]
> **🧪 Szukamy testerów.** Modele bez ✅ są zrobione według dokumentacji i sprawdzonych projektów (Solaar, OpenRazer,
> HeadsetControl, sterowniki Linuksa, SDL, HaloBattery), ale nikt ich jeszcze nie potwierdził na prawdziwym sprzęcie.
> Masz takie urządzenie? Wystarczy [krótki raport z testu](../../issues/new?template=device-test.yml) – także gdy wszystko działa.
> Coś nie działa? Menu → *Urządzenia → Moje urządzenie nie działa…* przygotuje zgłoszenie.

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

**WattWatch** shows the battery level of your mouse, keyboard, headset and controller next to the clock and in a small desktop widget.

- 🔌 **No vendor software** – no G HUB, Synapse, iCUE or GG needed (works alongside them too)
- 🔍 **Detects devices by itself** – you see what's switched on; a new reading ~2 s after a device turns on
- 🪶 **Light and private** – ~15 MB of RAM, no telemetry, no accounts, free and open source

**Logitech · Razer · SteelSeries · Corsair · HyperX · MCHOSE · PlayStation · Xbox · 8BitDo · Nintendo Switch · Bluetooth**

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

> [!NOTE]
> **Icon not next to the clock?** Windows 11 hides new icons under the `^` arrow – drag it onto the taskbar
> or use *Taskbar icons → Pin icons next to the clock…* in the menu.

### ✨ What it does

| | |
|---|---|
| 🔋 **Taskbar** | the WattWatch logo, the lowest battery level or a separate icon per device; hover for the device list |
| 🪟 **Widget** | full or minimal, **vertical or horizontal** (percent beside or below the icon), divider lines, **custom frame** (width, color, or by lowest battery), corners, background (incl. smoked glass or **none**) and 60–200% size (also Ctrl + mouse wheel), 0–50% transparency, always on top, **remembers its position**, lock, **hides under the cursor** and lets clicks through (hold Ctrl to show) |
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

| | Devices | Connection | Status |
|:-:|---|---|---|
| 🖱️ | **Logitech** mice & keyboards (G Pro X Superlight 2, G502 X PLUS, MX…) | LIGHTSPEED · Unifying · Bolt · cable | ✅ Superlight 2, G502 X PLUS |
| 🖱️ | **Razer** mice & keyboards (Viper, DeathAdder, Basilisk, Naga, Cobra, BlackWidow… ~45 models) | HyperSpeed · dock · cable | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🖱️ | **SteelSeries** Aerox 3 / 5 / 9 Wireless, Rival 3 Wireless | 2.4 GHz receiver | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🖱️ | **Corsair** Slipstream: M65 RGB Ultra, M75, Dark Core RGB Pro SE, K65 PLUS Wireless | receiver · cable | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🖱️ | **MCHOSE** M7 / L7 / A7, A7 V2 Pro / Ultra, G7, A5 Pro Max | 2.4 GHz receiver · cable | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎧 | **Razer** BlackShark V2 Pro (2023) | 2.4 GHz receiver | ✅ |
| 🎧 | **HyperX** Cloud III S Wireless | USB dongle | ✅ |
| 🎧 | **Logitech G** G733, G PRO X / X 2, G933 / G935, G533… | receiver | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎧 | **SteelSeries** Arctis Nova 7 / 5 / 3, Nova Pro Wireless, Arctis 7+ / 7 / 9 / 1 / Pro, GameBuds | dongle · base station | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎧 | **Corsair** Void / HS70 Wireless, Virtuoso RGB Wireless SE / XT | dongle · cable | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎮 | **PlayStation** DualSense, DualSense Edge, DualShock 4 ¹ | USB · Bluetooth | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎮 | **Xbox** Series X\|S, One, Elite and compatible (8BitDo in X mode) – 4 levels (≈) | Xbox Wireless Adapter · USB | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎮 | **8BitDo** Ultimate 2, Pro 2 / 3, SN30 / SF30 Pro ¹ | receiver · USB · Bluetooth | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 🎮 | **Nintendo Switch** Pro Controller, Joy-Con and pads in Switch mode – 5 levels (≈) | Bluetooth | [🧪&nbsp;tester&nbsp;wanted](../../issues/1) |
| 📶 | **Bluetooth** headsets, earbuds, mice, keyboards, controllers (whatever Windows knows the battery of) | Bluetooth | ✅ QCY MeloBuds N70 |

¹ Over Bluetooth (and 8BitDo in D mode) the level shows while the controller runs in its full mode – Steam or a game
turns it on. WattWatch doesn't switch it itself, because DirectInput games then stop seeing the controller.

> [!TIP]
> **🧪 Testers wanted.** Models without ✅ are implemented from documentation and proven projects (Solaar, OpenRazer,
> HeadsetControl, Linux drivers, SDL, HaloBattery), but nobody has confirmed them on real hardware yet.
> Got one? A [short test report](../../issues/new?template=device-test.yml) is enough – also when everything works.
> Something's wrong? Menu → *Devices → My device isn't supported…* prepares an issue.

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
