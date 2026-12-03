# winget – `winget install Grayekk.WattWatch`

Manifest pierwszej wersji jest gotowy i przechodzi `winget validate`:
`winget/manifests/g/Grayekk/WattWatch/1.7.0/` (paczka `WattWatch.zip` → przenośny `WattWatch.exe`,
polecenie `wattwatch`, SHA-256 policzone z pliku wydania v1.7.0).

## Pierwsze zgłoszenie (jednorazowo, ręcznie)

Nowy pakiet trafia do winget przez pull request do [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs):

1. Zrób fork `microsoft/winget-pkgs` na swoim koncie.
2. Skopiuj folder `winget/manifests/g/Grayekk/WattWatch/1.7.0` do tej samej ścieżki w forku
   (`manifests/g/Grayekk/WattWatch/1.7.0`), zrób commit i otwórz PR do `microsoft/winget-pkgs`.
   Albo jednym poleceniem: `wingetcreate submit winget/manifests/g/Grayekk/WattWatch/1.7.0 -t <token>`.
3. Bot winget-pkgs sprawdzi manifest i zainstaluje paczkę w maszynie wirtualnej; potem PR zatwierdza moderator
   (zwykle 1–7 dni). Pierwszy PR wymaga podpisania Microsoft CLA (komentarz bota w PR).

Lokalny test przed zgłoszeniem (wymaga jednorazowo, jako administrator, `winget settings --enable LocalManifestFiles`):

```
winget install --manifest winget\manifests\g\Grayekk\WattWatch\1.7.0
```

## Kolejne wersje – automatycznie

Zadanie `winget` w `.github/workflows/release.yml` po każdym tagu `v*` otwiera PR z nową wersją
([winget-releaser](https://github.com/vedantmgoyal9/winget-releaser)). Potrzebuje:

- pakietu już przyjętego do winget (po kroku wyżej),
- forka `winget-pkgs` na koncie `Grayekk`,
- sekretu repozytorium **`WINGET_TOKEN`** – klasyczny Personal Access Token z zakresem `public_repo`.

Bez sekretu zadanie jest pomijane i wydanie powstaje jak dotąd.

## Uwagi

- Gdy wydania będą podpisane przez SignPath, nowy plik ma inny SHA-256 – manifest zawsze bierze hash z pliku
  wydania, więc nic nie trzeba zmieniać ręcznie.
- Wbudowana aktualizacja WattWatch podmienia plik `.exe` na miejscu; winget pokaże wtedy starszą wersję, dopóki
  użytkownik nie zrobi `winget upgrade` – to nieszkodliwe.
