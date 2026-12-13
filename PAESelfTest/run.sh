#!/usr/bin/env bash
# One self-test run of Playable Area Expansion on a CWAN copy.
# Settings (Steam library, CWAN client, output folder) come from local.env at the repo root.
# Usage: PAESelfTest/run.sh <cwan instance name> <copy dir> <instance id> <label> [game exe name]
# Saves: a pristine snapshot is taken the first time ($WORK/backups/saves-<name>.pristine.tar.gz). Before and after
# each run the current saves are backed up with a timestamp and the pristine snapshot is put back.
set -euo pipefail
NAME=$1; COPY=$2; ID=$3; LABEL=$4; EXE=${5:-Wobbly Life.exe}
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
[ -f "$repo/local.env" ] || { echo "Copy $repo/local.env.example to $repo/local.env and fill it in." >&2; exit 1; }
. "$repo/local.env"
BK=$WORK/backups
OUT=$WORK/pae-selftest
mkdir -p "$BK" "$OUT"
PFX="$STEAM_LIBRARY/steamapps/compatdata/1211020/pfx/drive_c/users/steamuser/AppData/LocalLow/RubberBandGames/Wobbly Life/CWAN"
MOD=$repo/PlayableAreaExpansion/bin/Release/net472/PlayableAreaExpansion.dll
TEST=$repo/PAESelfTest/bin/Release/net472/PAESelfTest.dll

if pgrep -x "Wobbly Life.exe" >/dev/null || pgrep -x "Wobbly Life_EOS" >/dev/null; then echo "a game is running; not starting"; exit 1; fi

# The real Steam saves (outside CWAN/). If the toolkit fails to load there's no save redirect, and the copy's game
# build would autosave over them; that happened once (2026-12-13). Back them up and compare after the run.
REAL="$(dirname "$PFX")/Save"
real_sums() { (cd "$REAL" && find . -type f ! -path './*_Backups/*' -print0 | sort -z | xargs -0 sha256sum); }
tsr=$(date +%Y%m%d-%H%M%S)
tar czf "$BK/real-steam-saves-before-$NAME-$LABEL.bak-$tsr.tar.gz" -C "$(dirname "$REAL")" Save
REAL_BEFORE=$(real_sums)

restore_pristine() {
  local ts; ts=$(date +%Y%m%d-%H%M%S)
  tar czf "$BK/saves-$NAME-$1.bak-$ts.tar.gz" -C "$PFX" "$ID"
  local T; T=$(mktemp -d /dev/shm/pae-restore.XXXX)
  tar xzf "$BK/saves-$NAME.pristine.tar.gz" -C "$T"
  local want; want=$(tar tzf "$BK/saves-$NAME.pristine.tar.gz" | grep -c -v '/$')
  [ "$(find "$T/$ID" -type f | wc -l)" = "$want" ] || { echo "pristine snapshot incomplete"; exit 1; }
  mv "$PFX/$ID" "$T/$ID.replaced" && mv "$T/$ID" "$PFX/$ID" && rm -rf "$T"
  echo "saves ($1): backed up to saves-$NAME-$1.bak-$ts, pristine restored ($want files)"
}

if [ ! -f "$BK/saves-$NAME.pristine.tar.gz" ]; then
  tar czf "$BK/saves-$NAME.pristine.tar.gz" -C "$PFX" "$ID"
  echo "pristine snapshot taken: $(tar tzf "$BK/saves-$NAME.pristine.tar.gz" | grep -c -v '/$') files"
else
  restore_pristine before-$LABEL
fi

ts=$(date +%Y%m%d-%H%M%S)
for d in PlayableAreaExpansion PAESelfTest; do
  if [ -d "$COPY/BepInEx/plugins/$d" ]; then mkdir -p "$BK/$NAME-plugins-$ts" && cp -a "$COPY/BepInEx/plugins/$d" "$BK/$NAME-plugins-$ts/"; fi
  mkdir -p "$COPY/BepInEx/plugins/$d"
done
cp "$MOD" "$COPY/BepInEx/plugins/PlayableAreaExpansion/"
cp "$TEST" "$COPY/BepInEx/plugins/PAESelfTest/"
echo "installed mod $(sha256sum "$MOD" | cut -c1-10) and self-test $(sha256sum "$TEST" | cut -c1-10)"

# STEAM=1 starts the Steam exe: cwan play takes the first command line from the copy's CWAN/GUIConfig.json.
GUICFG="$COPY/CWAN/GUIConfig.json"
if [ "${STEAM:-0}" = 1 ]; then
  [ -e "$GUICFG" ] && { echo "GUIConfig.json exists; not touching it"; exit 1; }
  printf '{"CommandLines": ["./Wobbly Life.exe"]}\n' > "$GUICFG"
fi
mono "${CWAN_CLI:?set CWAN_CLI in local.env}" play "$NAME" > "$OUT/play-$NAME-$LABEL.out" 2>&1 || echo "cwan play exited $?"
[ "${STEAM:-0}" = 1 ] && rm -f "$GUICFG"
cp "$COPY/BepInEx/LogOutput.log" "$OUT/log-$NAME-$LABEL.log"
restore_pristine after-$LABEL
if [ "$(real_sums)" != "$REAL_BEFORE" ]; then
  echo "!!! REAL STEAM SAVES CHANGED during this run. Backup from before: real-steam-saves-before-$NAME-$LABEL.bak-$tsr.tar.gz"
  diff <(echo "$REAL_BEFORE") <(real_sums) | head -20
else
  echo "real Steam saves unchanged"
fi
grep -E "Game version|Playable Area Expansion\]|selftest\]|Exception" "$OUT/log-$NAME-$LABEL.log" | grep -v "player at\|' at (\|selftest\] PASS" | cut -c1-700
