# Podpisywanie kodu – SignPath Foundation

Cel: pliki `WattWatch.exe` / `WattWatch-lite.exe` podpisane certyfikatem, żeby Windows nie pokazywał
„Nieznany wydawca” i ostrzeżenia SmartScreen.

[SignPath Foundation](https://signpath.org) daje projektom open source **darmowy certyfikat** i podpisywanie
w chmurze. Podpis jest wystawiony na „SignPath Foundation”, a nie na osobę – dlatego nie trzeba podawać
własnych danych w certyfikacie.

Uwaga o SmartScreen: podpis od razu usuwa „Nieznany wydawca”. Ostrzeżenie SmartScreen znika, gdy certyfikat
ma reputację. Certyfikat SignPath Foundation jest współdzielony przez wiele projektów, więc zwykle ją ma.

## Co jest już gotowe w repozytorium

- `.github/workflows/release.yml` – po wypchnięciu taga `v*` buduje oba pliki, wysyła je do SignPath, czeka na
  podpis i dopiero podpisane pliki trafiają do wydania. **Dopóki nie ma sekretu `SIGNPATH_API_TOKEN`, ten krok
  jest pomijany** i wydanie powstaje jak dotąd (bez podpisu).
- `.signpath/artifact-configuration.xml` – co podpisać w paczce (oba `.exe`).
- Sekcja **Code signing policy** w `README.md` – wymagana przez SignPath Foundation.

## Co musisz zrobić Ty (jednorazowo)

1. **Włącz 2FA na GitHubie** (Settings → Password and authentication) – wymóg SignPath dla wszystkich osób
   z prawem zapisu.
2. **Złóż wniosek**: <https://signpath.org/apply> – podaj repozytorium `https://github.com/Grayekk/wattwatch`,
   licencję MIT, stronę `https://grayekk.github.io/wattwatch/`. Rozpatrzenie trwa zwykle od kilku dni do kilku
   tygodni; SignPath może zadać dodatkowe pytania mailem.
3. Po akceptacji, w <https://app.signpath.io>:
   - utwórz projekt o slugu **`wattwatch`** i połącz go z repozytorium (Trusted Build System: GitHub.com),
   - konfiguracja artefaktu o slugu **`initial`** – wklej zawartość `.signpath/artifact-configuration.xml`,
   - polityka podpisu o slugu **`release-signing`** (certyfikat release, zatwierdzanie: Ty),
   - utwórz użytkownika CI (*Submitter*) i skopiuj jego **API token**.
4. W repozytorium na GitHubie → **Settings → Secrets and variables → Actions**:
   - *Secrets* → `SIGNPATH_API_TOKEN` = token z punktu 3,
   - *Variables* → `SIGNPATH_ORGANIZATION_ID` = ID organizacji z SignPath (Settings → Organization).
5. Następne wydanie (`git tag v… && git push --tags`): workflow wyśle pliki do SignPath. Każde wydanie
   **zatwierdzasz ręcznie** w SignPath (mail z linkiem) – workflow czeka do godziny.

Jeśli w trakcie wdrożenia SignPath poda inne nazwy (slug projektu / polityki), wystarczy je zmienić w
`.github/workflows/release.yml`, w kroku „Podpis (SignPath)”.
