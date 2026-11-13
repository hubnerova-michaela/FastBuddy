#!/usr/bin/env bash
# Sestaví podepsaný instalační soubor (APK) pro Android k ruční instalaci (bez Google Play).
#
# Podpisový klíč leží mimo repozitář v ~/.fastbuddy/ (android-release.keystore + android-keystore-pass).
# Klíč je potřeba zálohovat: aktualizace aplikace musí být podepsané stejným klíčem,
# jinak ji Android nedovolí nainstalovat přes starou verzi.
#
# Použití: scripts/build-android-apk.sh    → artifacts/FastBuddy-<verze>.apk
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEY_DIR="${FASTBUDDY_KEY_DIR:-$HOME/.fastbuddy}"
KEYSTORE="$KEY_DIR/android-release.keystore"
PASS_FILE="$KEY_DIR/android-keystore-pass"

if [[ ! -f "$KEYSTORE" || ! -f "$PASS_FILE" ]]; then
	echo "Chybí podpisový klíč v $KEY_DIR (android-release.keystore, android-keystore-pass)." >&2
	exit 1
fi

OUT="$ROOT/artifacts/android"
rm -rf "$OUT"
# Heslo se předává přes proměnnou prostředí (nezobrazí se ve výpisu ani v příkazové řádce).
export FASTBUDDY_KEYSTORE_PASS="$(cat "$PASS_FILE")"

dotnet publish "$ROOT/src/FastBuddy.App" \
	-f net10.0-android -c Release \
	-p:FastBuddyTargetFramework=net10.0-android \
	-p:AndroidPackageFormat=apk \
	-p:AndroidKeyStore=true \
	-p:AndroidSigningKeyStore="$KEYSTORE" \
	-p:AndroidSigningKeyAlias=fastbuddy \
	-p:AndroidSigningStorePass=env:FASTBUDDY_KEYSTORE_PASS \
	-p:AndroidSigningKeyPass=env:FASTBUDDY_KEYSTORE_PASS \
	-o "$OUT" -nologo -v q "$@"

APK="$(ls "$OUT"/*-Signed.apk | head -1)"
# Kontrola podpisu – nepodepsaný soubor by telefon odmítl.
APKSIGNER="$(ls -d "${ANDROID_HOME:-$HOME/Library/Android/sdk}"/build-tools/*/lib/apksigner.jar | sort -V | tail -1)"
java -jar "$APKSIGNER" verify "$APK" >/dev/null 2>&1 || { echo "APK není podepsané." >&2; exit 1; }
VERSION="$(grep -m1 -o '<ApplicationDisplayVersion>[^<]*' "$ROOT/src/FastBuddy.App/FastBuddy.App.csproj" | cut -d'>' -f2)"
FINAL="$ROOT/artifacts/FastBuddy-$VERSION.apk"
cp "$APK" "$FINAL"
echo "Hotovo: $FINAL"
