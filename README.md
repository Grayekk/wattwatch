<p align="center"><img src="docs/icon.png" width="96" alt=""></p>

<h1 align="center">Tracker Baterii</h1>

<p align="center">
Procent baterii myszy <b>Logitech G Pro X Superlight 2</b> i słuchawek <b>Razer BlackShark V2 Pro (2023)</b>
na pasku zadań Windows – obok zegara – oraz w małym widgecie na pulpicie.
</p>

<p align="center">
  <img src="docs/menu.png" alt="Menu aplikacji: karty urządzeń z procentem i przełączniki ustawień">
</p>

## Funkcje

- **Dwie ikonki obok zegara** – osobno mysz i słuchawki. Dwa style do wyboru (*Ikony na pasku zadań* w menu):

  <img src="docs/tray-icons.png" width="420" alt="Style ikon: procent z paskiem oraz sylwetka urządzenia wypełniona jak bateria">

  | Wiersz | Styl | |
  |---|---|---|
  | 1 | **Procent** | liczba + pasek poziomu |
  | 2 | **Ikona urządzenia** | sylwetka myszy / słuchawek wypełniona jak bateria – od razu widać, co jest czym; procent w dymku |

  Kolory: zielony / pomarańczowy (≤ 35%) / czerwony (≤ 15% – wtedy czerwony jest cały kontur), zielony = ładowanie,
  szary = urządzenie wyłączone (ostatni znany poziom). Dymek zawsze zaczyna się od „Mysz:” / „Słuchawki:”.
- **Menu w stylu Windows 11** – lewy lub prawy klik na ikonkę: karty obu urządzeń (procent, stan słownie,
  pasek), przełączniki ustawień, motyw jasny/ciemny jak w systemie.
- **Widget na pulpicie** – przeciągalny, opcjonalnie zawsze na wierzchu, z przezroczystością 0–50%
  i dwoma stylami (*Wygląd widgetu* w menu):

  <img src="docs/widget.png" alt="Widget pełny"> &nbsp; <img src="docs/widget-minimal.png" alt="Widget minimalny: ikona myszy 72%, ikona słuchawek 18% (ładowanie)">

- **Odświeżanie** co 30 s, 1, 2, 5, 15, 30, 45 minut albo co godzinę.
- **Powiadomienie o niskiej baterii** (przy 15%) i **autostart z Windows**.
- Działa **bez Logitech G HUB i bez Razer Synapse** (i nie przeszkadza im).
- Lekka: ~13 MB pamięci prywatnej, zero CPU między odczytami, bez instalatora i bez zbierania danych.

## Instalacja

1. Pobierz z zakładki [**Releases**](../../releases/latest):
   - `TrackerBaterii.zip` – samodzielny `.exe`, działa od razu,
   - `TrackerBaterii-lite.exe` – ~300 KB, wymaga [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Wrzuć plik w stałe miejsce (np. `C:\Programy\TrackerBaterii\`) i uruchom.
3. W menu włącz **„Uruchamiaj razem z Windows”**.

> Windows przy pierwszym uruchomieniu może pokazać SmartScreen („Nieznany wydawca”) – plik nie jest
> podpisany certyfikatem. Kliknij **Więcej informacji → Uruchom mimo to**.

### Procenty mają być widoczne obok zegara

Windows 11 chowa nowe ikonki pod strzałką `^`. Przeciągnij je na pasek albo włącz je w
*Ustawienia → Personalizacja → Pasek zadań → Inne ikony na pasku zadań*
(skrót: menu → *Ikony na pasku zadań* → *Przypnij ikony obok zegara…*).

## Obsługiwane urządzenia

| Urządzenie | Połączenie | Protokół |
|---|---|---|
| Logitech G Pro X Superlight 2 | odbiornik LIGHTSPEED (`046D:C54D`) lub kabel | HID++ 2.0, funkcja `0x1004` Unified Battery |
| Inne myszy Logitech z HID++ 2.0 | odbiornik LIGHTSPEED / Unifying / kabel | `0x1004` lub `0x1000` Battery Status |
| Razer BlackShark V2 Pro (2023) | odbiornik 2.4 GHz (`1532:0555`) | protokół „PA” (raporty 64 B, Report ID `0x02`) |

Uśpiona Superlight 2 odpowiada z opóźnieniem 0,6–1,2 s (odbiornik musi ją wybudzić) – aplikacja na to
czeka. Gdy urządzenie jest wyłączone, odbiornik od razu zgłasza błąd, więc nic nie wisi; aplikacja
pokazuje wtedy ostatni poziom na szaro i ponawia odczyt coraz rzadziej (15 s, 30 s, 1 min, …).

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
├─ UI/TrayIconRenderer.cs         – rysowanie ikonek (3 style)
├─ UI/FluentMenu.cs               – menu w stylu Windows 11 (karty, przełączniki, renderer)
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
