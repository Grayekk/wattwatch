<p align="center"><img src="docs/icon.png" width="96" alt=""></p>

<h1 align="center">Tracker Baterii</h1>

<p align="center">
Procent baterii myszy <b>Logitech G Pro X Superlight 2</b> i słuchawek <b>Razer BlackShark V2 Pro (2023)</b>
na pasku zadań Windows – obok zegara – oraz w małym widgecie na pulpicie.
</p>

<p align="center"><img src="docs/tray-icons.png" width="520" alt="Ikony w zasobniku: 29%, 100%, 8%, ładowanie 50%, uśpione"></p>
<p align="center"><img src="docs/widget.png" alt="Widget na pulpicie"></p>

## Funkcje

- **Dwie ikonki w zasobniku** z liczbą procent i paskiem poziomu – osobno dla myszy i słuchawek.
  - kolor paska: zielony / pomarańczowy (≤ 35%) / czerwony (≤ 15%), zielona cyfra = ładowanie,
  - szara cyfra = urządzenie śpi (pokazuje ostatni znany poziom),
  - dopasowanie do jasnego/ciemnego paska zadań i skalowania DPI.
- **Widget na pulpicie** – przeciągalny, zaokrąglony, może być zawsze na wierzchu. Włączasz go
  lewym kliknięciem na ikonkę albo z menu.
- **Powiadomienie o niskiej baterii** (domyślnie przy 15%).
- **Autostart z Windows** – jedno kliknięcie w menu.
- Działa **bez Logitech G HUB i bez Razer Synapse** (ale nie przeszkadza im, jeśli są uruchomione).
- Jeden mały plik `.exe`, bez instalatora, bez zbierania danych.

## Instalacja

1. Pobierz `TrackerBaterii.exe` z zakładki [**Releases**](../../releases/latest):
   - `TrackerBaterii.exe` – samodzielny (~50 MB), działa od razu,
   - `TrackerBaterii-lite.exe` – ~300 KB, wymaga [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Wrzuć plik w dowolne miejsce (np. `C:\Programy\TrackerBaterii\`) i uruchom.
3. W menu (prawy klik na ikonkę) zaznacz **„Uruchamiaj razem z Windows”**.

> Windows przy pierwszym uruchomieniu może pokazać okno SmartScreen („Nieznany wydawca”) – plik nie jest
> podpisany certyfikatem. Kliknij **Więcej informacji → Uruchom mimo to**.

### Procenty mają być widoczne obok zegara

Windows 11 chowa nowe ikonki pod strzałką `^`. Żeby były zawsze widoczne:

- przeciągnij obie ikonki ze strzałki `^` na pasek, **albo**
- *Ustawienia → Personalizacja → Pasek zadań → Inne ikony na pasku zadań* → włącz **Tracker Baterii**
  (w menu aplikacji jest skrót „Przypnij ikony do paska zadań…”).

## Obsługiwane urządzenia

| Urządzenie | Połączenie | Protokół |
|---|---|---|
| Logitech G Pro X Superlight 2 | odbiornik LIGHTSPEED (`046D:C54D`) lub kabel | HID++ 2.0, funkcja `0x1004` Unified Battery |
| Inne myszy Logitech z HID++ 2.0 | odbiornik LIGHTSPEED / Unifying / kabel | `0x1004` lub `0x1000` Battery Status |
| Razer BlackShark V2 Pro (2023) | odbiornik 2.4 GHz (`1532:0555`) | protokół „PA” (raporty 64 B, Report ID `0x02`) |

Superlight 2 po chwili bez ruchu usypia i wtedy nie odpowiada – aplikacja pokazuje wtedy ostatni znany
poziom na szaro i ponawia odczyt co 15 s, aż mysz się obudzi.

## Menu

Prawy klik na ikonkę (lub na widget):

- aktualny stan obu urządzeń,
- *Odśwież teraz*,
- *Widget na pulpicie*, *Widget zawsze na wierzchu*,
- *Ikony na pasku zadań* – można ukryć jedną z ikonek,
- *Odświeżanie* – co 30 s / 1 min / 2 min / 5 min,
- *Powiadomienia o niskiej baterii*, *Uruchamiaj razem z Windows*,
- *Otwórz folder z logami* – `%APPDATA%\TrackerBaterii` (tam też `settings.json`).

## Budowanie ze źródeł

Wymagany [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/Grayekk/tracker-baterii
cd tracker-baterii
dotnet run --project src/TrackerBaterii

# samodzielny plik .exe
dotnet publish src/TrackerBaterii -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
```

Wydania budują się automatycznie przez GitHub Actions po wypchnięciu taga `v*` (np. `git tag v1.0.1 && git push --tags`).

### Struktura

```
src/TrackerBaterii/
├─ Hid/HidDevice.cs               – dostęp do HID przez Win32 (SetupAPI + hid.dll), bez zależności
├─ Devices/LogitechProvider.cs    – HID++ 2.0 (Logitech)
├─ Devices/RazerHeadsetProvider.cs – protokół PA (Razer BlackShark V2 Pro 2023)
├─ UI/TrayIconRenderer.cs         – rysowanie ikonek z procentami
├─ UI/WidgetForm.cs               – widget na pulpicie
└─ TrayApp.cs                     – zasobnik, menu, odświeżanie, powiadomienia
```

Dodanie kolejnego urządzenia = nowa klasa implementująca `IBatteryProvider` i dopisanie jej w `TrayApp`.

## Podziękowania

- Format ramek Razer „PA” pochodzi z prac społeczności [OpenRazer](https://github.com/openrazer/openrazer) (PR #2862).
- Protokół HID++ opisany m.in. przez projekt [Solaar](https://github.com/pwr-Solaar/Solaar).

Projekt nie jest powiązany z Logitech ani Razer. Nazwy produktów należą do ich właścicieli.

## Licencja

[MIT](LICENSE)
