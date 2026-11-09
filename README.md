# FastBuddy

Sledování přerušovaného půstu pro dva kamarády (.NET MAUI, iOS + Android).

## Struktura

```
src/FastBuddy.Core   doména bez závislostí: modely, FastService (CRUD + validace),
                     StatsCalculator (série, průměr), rozhraní pro sync/auth/přátele
src/FastBuddy.Data   SQLite (sqlite-net-pcl): AppDatabase, SqliteFastRepository, LocalUser
src/FastBuddy.App    MAUI UI: MVVM (CommunityToolkit.Mvvm), Shell se 3 záložkami + editace
tests/FastBuddy.Tests xUnit testy domény a SQLite repozitáře (běží na macOS bez emulátoru)
```

Tok dat: `View → ViewModel → FastService → IFastRepository (SQLite)`.
Každý zápis jde přes `FastService`, který nastaví `UpdatedAt` + `SyncState = Pending`,
vyvolá `Changed` (UI se obnoví) a zavolá `ISyncService.RequestSync()`.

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

## Připraveno pro Supabase (offline-first)

Co už je hotové:

- **GUID generované na klientovi**: záznam vznikne offline a nahraje se bez kolizí.
- **`UpdatedAt` (UTC) + `SyncState`** na každém záznamu, `GetPendingSyncAsync()` vrací, co odeslat.
- **Měkké mazání** (`IsDeleted`): smazání se propíše na server jako tombstone.
- **`UpsertFromRemoteAsync`**: last-write-wins podle `UpdatedAt`; `MarkSyncedAsync` ignoruje
  záznam, který se během uploadu lokálně změnil.
- **`ICurrentUser`**: teď `LocalUser` (`local:<guid>` v tabulce `meta`), později Supabase Auth.
- **Tabulka `meta`**: klíč–hodnota pro sync checkpointy (`last_pull_at`).
- **Kontrakty** `ISyncService`, `IFriendsService`, `FriendStatus`, `Cheer` v `Core/Sync`.

Plán dalšího kroku:

1. Supabase tabulky `profiles`, `fasts` (stejné sloupce, snake_case), `friendships`,
   `invite_codes`, `cheers` + RLS (vlastní řádky; přátelé čtou `friend_status`).
2. `SupabaseAuthUser : ICurrentUser`; při prvním přihlášení přepsat `OwnerId` lokálních
   záznamů z `local:…` na `auth.uid()` a označit je jako `Pending`.
3. `SupabaseSyncService : ISyncService`: push Pending → pull `updated_at > last_pull_at` →
   `UpsertFromRemoteAsync`; spouštět při startu, při návratu do popředí, po změně
   (debounce) a při obnovení připojení (`Connectivity`).
4. `SupabaseFriendsService`: kódy pozvánek, Realtime odběr stavu kamaráda, reakce.
5. Registrace v `MauiProgram` místo `NoOpSyncService`; ViewModely se nemění.
