# FastBuddy

Aplikace pro přerušovaný půst s kamarádem (.NET MAUI, iOS + Android). Funguje i bez
připojení a bez účtu. S účtem se půsty zálohují na server a můžeš vidět, jak se daří
kamarádovi, a poslat mu povzbuzení.

Podrobný popis s ukázkami kódu a snímky obrazovek je na [wiki](https://github.com/hubnerova-michaela/FastBuddy/wiki).

## Co aplikace umí

- **Půst:** plány 16:8, 18:6, 24 h a vlastní délka (1 h – 7 dní). Začátek i se zpětným
  časem, ukončení, úprava, smazání, poznámka. Časovač s kruhem průběhu a aktuální
  **fází půstu** (8 fází s popisem a tipy, samostatný přehled fází).
- **Historie a statistiky:** aktuální a nejdelší série dní, průměrný a nejdelší půst,
  úspěšnost, celkový čas, graf posledních 7 dní.
- **Upozornění (lokální):** dosažení cíle, změna fáze, volitelná denní připomínka
  zahájit půst ve zvolený čas.
- **Účet (nepovinný):** e-mail + 6místný kód, bez hesla. Zálohuje půsty a zpřístupní přátele.
- **Přátelé:** propojení jednorázovým kódem pozvánky, živý stav přítele (drží půst,
  kolik z cíle, série dní), povzbuzení emoji 💪 🔥 👏 ❤️ 🎉.
- **Nastavení:** účet, jazyk (podle telefonu / čeština / angličtina), vzhled
  (podle telefonu / světlý / tmavý), upozornění.

Pět záložek: Časovač, Historie, Statistiky, Přátelé, Nastavení. Při prvním spuštění
(a po odhlášení) se ukáže uvítací obrazovka: přihlásit se, založit účet, nebo pokračovat bez účtu.

## Struktura

```
src/FastBuddy.Core    doména bez závislostí na MAUI/SQLite: modely, FastService, StatsCalculator,
                      fáze půstu, NotificationPlanner, SyncEngine, kontrakty pro přátele
src/FastBuddy.Data    SQLite (sqlite-net-pcl): AppDatabase (+ tabulka meta), SqliteFastRepository, LocalUser
src/FastBuddy.App     MAUI UI: Shell s 5 záložkami, MVVM (CommunityToolkit.Mvvm),
                      Supabase služby v Services/{Account,Sync,Friends}
tests/FastBuddy.Tests xUnit testy Core a Data (běží bez emulátoru)
supabase/             migrace databáze, konfigurace přihlašování, šablona e-mailu s kódem
scripts/              build-android-apk.sh – podepsané APK k ruční instalaci
```

### Tok dat

`View → ViewModel → FastService → IFastRepository (SQLite)`

Každá změna půstu jde přes `FastService`: zvaliduje ji, nastaví `UpdatedAt` a
`SyncState = Pending`, vyvolá `Changed` (UI se obnoví) a požádá o synchronizaci.
Lokální SQLite je jediný zdroj dat pro UI, server je záloha a most k přátelům.

### Synchronizace (offline-first)

`SyncEngine` (Core) dělá čtyři kroky:

1. **push** – odešle záznamy ve stavu `Pending`; `MarkSyncedAsync` ignoruje záznam,
   který se během nahrávání znovu změnil,
2. **pull** – stáhne záznamy se `server_updated_at` novějším než checkpoint
   (`sync_checkpoint:<userId>` v tabulce `meta`), přednost má novější `UpdatedAt`,
3. **úklid** – fyzicky smaže (`DELETE`) půsty označené jako smazané, o kterých už server ví,
4. **status** – zapíše veřejný stav (drží půst, začátek, cíl, série) do tabulky `statuses`.

Spouští se po změně (s debounce), po přihlášení, při startu a návratu aplikace do popředí
a po obnovení připojení. ID záznamů generuje klient (GUID).

### CRUD nad místní databází

| Operace | V aplikaci | SQLite |
|---|---|---|
| Create | zahájení půstu (i zpětně) | `INSERT` (`InsertAsync`) |
| Read | časovač, historie, statistiky, detail | `SELECT` (`GetActiveAsync`, `GetHistoryAsync`, `GetAsync`) |
| Update | ukončení, úprava plánu, časů a poznámky | `UPDATE` (`UpdateAsync`) |
| Delete | smazání z historie nebo z úpravy | `DELETE` (`PurgeAsync`, `PurgeSyncedTombstonesAsync`) |

**Mazání:** bez účtu se půst, který nikdy nebyl na serveru (`IsOnServer = 0`), smaže z databáze
hned. Jinak se nejdřív jen označí (`IsDeleted`), aby se smazání dostalo na server, a řádek
z telefonu odstraní synchronizace v kroku úklidu – jinak by ho další stažení vrátilo.

### Účet a identita

`ICurrentUser` je Supabase uživatel, nebo bez účtu `local:<guid>`. Po přihlášení se
místní půsty převedou na účet. Při odhlášení se běžící půst po potvrzení ukončí, vše se
nahraje na server a data účtu se z telefonu smažou, aby ho mohl použít někdo jiný.
Když se nahrání nepovede: *Zkusit znovu* / *Odhlásit a přijít o neuložené změny* / *Zrušit*.

### Přátelé a povzbuzení

Propojení jen přes databázové funkce `create_invite_code` / `accept_invite_code` /
`remove_friend`. Kód má 6 znaků bez zaměnitelných (0/O/1/I), platí 7 dní a jde použít jednou.
Stav přátel a povzbuzení chodí přes Supabase Realtime, dokud je aplikace otevřená.
Ukládá se jen emoji, text se zobrazí v jazyce příjemce.

## Supabase

- Schéma v `supabase/migrations/`: tabulky `profiles`, `friendships`, `fasts`, `statuses`,
  `invite_codes`, `cheers`. Na všech je RLS: každý vidí jen své půsty, přátelé jen
  veřejný stav a jméno, nikdy poznámky ani historii.
- Trigger `fasts_before_write` hlídá last-write-wins na serveru a nastavuje `server_updated_at`.
- Přihlášení e-mailem a 6místným kódem; šablona e-mailu je `supabase/templates/otp.html`.
- V aplikaci je jen veřejný (publishable) klíč, přístup k datům hlídá RLS.

## Prostředí (jednorázově)

Do `~/.zprofile`:

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
export ANDROID_HOME="$HOME/Library/Android/sdk"
export JAVA_HOME="$HOME/Library/Developer/Java/microsoft-jdk-17"
export PATH="$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$ANDROID_HOME/cmdline-tools/latest/bin:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
```

Xcode (vyžaduje sudo):

```bash
sudo xcode-select -s /Applications/Xcode.app/Contents/Developer
sudo xcodebuild -license accept
```

`global.json` připíná workload set **10.0.402** (iOS SDK pro Xcode 27.0).
Po aktualizaci Xcode na 27.1 smaž `workloadVersion` z `global.json` a spusť `dotnet workload update`.

## Spuštění

```bash
dotnet test tests/FastBuddy.Tests
dotnet build src/FastBuddy.App -t:Run -f net10.0-ios
dotnet build src/FastBuddy.App -t:Run -f net10.0-android
```

(Android emulátor: `emulator -avd Pixel_8`.) V Rideru stačí otevřít `FastBuddy.slnx`.

Výstupy buildu (`bin/`, `obj/`) jsou v `~/Library/Caches/FastBuddy/`, ne v repozitáři:
`~/Documents` se synchronizuje s iCloudem a ten přidává souborům atributy, kvůli kterým
`codesign` odmítne podepsat iOS aplikaci. Nastavení je v `Directory.Build.props`.

## Instalace bez obchodu

- **Android:** `scripts/build-android-apk.sh` vytvoří podepsané `artifacts/FastBuddy-<verze>.apk`.
  Podpisový klíč je mimo repozitář v `~/.fastbuddy/` a je potřeba ho zálohovat –
  aktualizace musí být podepsané stejným klíčem. V telefonu: otevřít soubor → povolit
  instalaci z neznámého zdroje → u Play Protect *Přesto nainstalovat*.
- **iPhone:** z Xcode s bezplatným Apple ID (aplikace vyprší po 7 dnech, pak ji stačí
  nahrát znovu).
- Před vydáním nové verze zvýšit `ApplicationDisplayVersion` a `ApplicationVersion`
  v `src/FastBuddy.App/FastBuddy.App.csproj`.

## CI

GitHub Actions (`.github/workflows/ci.yml`): testy a Android Release build při každém push,
iOS build jen ručně (*Run workflow*), protože běží na macOS.

## Lokalizace (čeština / angličtina)

- Texty jsou v `.resx`: `src/FastBuddy.App/Resources/Localization/AppResources.resx` (UI) a
  `src/FastBuddy.Core/Resources/CoreStrings.resx` (fáze půstu, chybové hlášky).
  Soubor bez přípony jazyka = **angličtina** (výchozí pro všechny ostatní jazyky), `*.cs.resx` = **čeština**.
- Typovaná třída (`AppResources.Klic`, `CoreStrings.Klic`) se generuje při buildu, překlep v klíči je chyba kompilace.
  V XAML: `Text="{x:Static res:AppResources.Klic}"`, v C#: `AppResources.Klic` / `string.Format(AppResources.Klic, …)`.
- **Nový text:** přidej klíč do obou souborů (v Rideru: pravý klik na `.resx` → *Open in Localization Manager*).
  Test `Resx_files_have_matching_czech_translations` ohlídá chybějící překlad i nesedící `{0}`.
- České texty jsou genderově neutrální (bez „přihlášená/přihlášený“, „přidal/a“).
- Jazyk: výchozí podle telefonu (cs/sk → čeština, jinak angličtina), lze přepnout v *Nastavení*;
  volba se ukládá do `Preferences`. Po změně se znovu vytvoří Shell (stránky jsou proto transient).
- Data a tvary slov (1 den / 2 dny / 5 dní) jsou také v resources (`Format_*`, `Plural_*`).
