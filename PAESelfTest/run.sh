#!/usr/bin/env bash
# One self-test run of Playable Area Expansion on a CWAN copy.
# Settings (Steam library, CWAN client, output folder) come from local.env at the repo root.
# Usage: [TK=<ModdingToolkit.dll>] [STEAM=1] PAESelfTest/run.sh <cwan instance name> <copy dir> <instance id> <label>
# TK installs that toolkit for this run only (the copy's own is backed up and put back). Without it the copy's installed
# toolkit is used, which must be one the mod accepts. Exits 1 when the run has no "RESULT PASS" line.
# Whatever happens (a failure, Ctrl+C), the exit trap puts back the copy's plugins, toolkit, GUIConfig.json and saves.
# It also exits 1 when the real Steam saves changed.
# Saves: a pristine snapshot is taken the first time ($WORK/backups/saves-<name>.pristine.tar.gz). Before and after
# each run the current saves are backed up with a timestamp and the pristine snapshot is put back.
set -euo pipefail
NAME=$1; COPY=$2; ID=$3; LABEL=$4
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
GUICFG="$COPY/CWAN/GUIConfig.json"
# Refuse before changing anything.
[ "${STEAM:-0}" = 1 ] && [ -e "$GUICFG" ] && { echo "GUIConfig.json exists; not touching it"; exit 1; }
[ -n "${TK:-}" ] && [ ! -f "$TK" ] && { echo "TK not found: $TK"; exit 1; }
[ -f "$MOD" ] && [ -f "$TEST" ] || { echo "build the mod and PAESelfTest first (Release)"; exit 1; }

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

# Undo, in reverse order, whatever this run changed. Runs on every exit.
ts=$(date +%Y%m%d-%H%M%S)
PLUG="$COPY/BepInEx/plugins"; TKDIR="$PLUG/ModdingToolkit"
plug_bak="$BK/$NAME-plugins-$ts"; tk_bak=""; wrote_gui=0; saves_reset=0; wd=""; finished=0
undo() {
  local rc=$?
  set +e
  [ -n "$wd" ] && kill "$wd" 2>/dev/null
  for p in $(copy_pids); do echo "ending this copy's game ($p)"; kill "$p" 2>/dev/null; done
  for i in $(seq 1 30); do [ -z "$(copy_pids)" ] && break; sleep 1; done   # a dying game can still write saves
  [ "$wrote_gui" = 1 ] && rm -f "$GUICFG"
  for d in PlayableAreaExpansion PAESelfTest; do
    rm -rf "$PLUG/$d"
    [ -d "$plug_bak/$d" ] && cp -a "$plug_bak/$d" "$PLUG/"
  done
  echo "put the copy's own PlayableAreaExpansion and PAESelfTest folders back (or removed ours)"
  [ -n "$tk_bak" ] && rm -rf "$TKDIR" && tar xzf "$tk_bak" -C "$PLUG" && echo "put the copy's own toolkit back"
  [ "$saves_reset" = 1 ] && [ "$finished" = 0 ] && restore_pristine aborted-$LABEL
  if [ "$(real_sums)" != "$REAL_BEFORE" ]; then
    echo "!!! REAL STEAM SAVES CHANGED during this run. Backup from before: real-steam-saves-before-$NAME-$LABEL.bak-$tsr.tar.gz"
    diff <(echo "$REAL_BEFORE") <(real_sums) | head -20
    rc=1
  else
    echo "real Steam saves unchanged"
  fi
  exit $rc
}
copy_pids() { for p in /proc/[0-9]*; do a=$(tr '\0' '\n' 2>/dev/null < "$p/cmdline" | head -1 || true); case "$a" in *"Wobbly Life"*.exe) case "$a" in *UnityCrashHandler*) ;; *) w=$(echo "$COPY" | tr / '\\'); case "$a" in *"$w"*) basename "$p";; esac;; esac;; esac; done; }
trap undo EXIT
trap 'exit 130' INT TERM

if [ ! -f "$BK/saves-$NAME.pristine.tar.gz" ]; then
  tar czf "$BK/saves-$NAME.pristine.tar.gz" -C "$PFX" "$ID"
  echo "pristine snapshot taken: $(tar tzf "$BK/saves-$NAME.pristine.tar.gz" | grep -c -v '/$') files"
else
  restore_pristine before-$LABEL
fi
saves_reset=1

for d in PlayableAreaExpansion PAESelfTest; do
  if [ -d "$PLUG/$d" ]; then mkdir -p "$plug_bak" && cp -a "$PLUG/$d" "$plug_bak/"; fi
  mkdir -p "$PLUG/$d"
done
if [ -n "${TK:-}" ]; then
  tk_bak="$BK/$NAME-ModdingToolkit-before-$LABEL.bak-$ts.tar.gz"
  tar czf "$tk_bak" -C "$PLUG" ModdingToolkit
  cp "$TK" "$TKDIR/ModdingToolkit.dll"
  echo "installed toolkit $(sha256sum "$TK" | cut -c1-10) for this run (the copy's own: $tk_bak)"
fi
cp "$MOD" "$PLUG/PlayableAreaExpansion/"
cp "$TEST" "$PLUG/PAESelfTest/"
echo "installed mod $(sha256sum "$MOD" | cut -c1-10) and self-test $(sha256sum "$TEST" | cut -c1-10)"

# STEAM=1 starts the Steam exe: cwan play takes the first command line from the copy's CWAN/GUIConfig.json.
if [ "${STEAM:-0}" = 1 ]; then
  printf '{"CommandLines": ["./Wobbly Life.exe"]}\n' > "$GUICFG"; wrote_gui=1
fi
# Watchdog: a run that can't produce a result (the mod or self-test didn't load, the save redirect is missing, or no
# RESULT line within 900 s) is ended here, so it doesn't idle at the menu, and the copy's game can't autosave over the
# real Steam saves.
LOG="$COPY/BepInEx/LogOutput.log"; start=$(date +%s)
(
  redirected=0
  for i in $(seq 1 900); do
    sleep 1
    [ -f "$LOG" ] && [ "$(stat -c %Y "$LOG")" -ge "$start" ] || continue
    if [ "$redirected" = 1 ]; then grep -q "selftest\] RESULT" "$LOG" && exit 0; continue; fi
    why=""
    grep -q "Could not load \[Playable Area Expansion\|Skipping \[PAESelfTest\|Skipping type \[ModdingToolkit" "$LOG" && why="the mod or self-test didn't load"
    [ -z "$why" ] && grep -q "ToolkitMods loaded" "$LOG" && { grep -q "saves go to" "$LOG" && { redirected=1; continue; }; why="no save redirect"; }
    [ -z "$why" ] && [ "$i" -ge 150 ] && why="no 'ToolkitMods loaded' after 150 s"
    if [ -n "$why" ]; then echo "watchdog: $why; ending the game"; for p in $(copy_pids); do kill "$p" 2>/dev/null || true; done; exit 0; fi
  done
  echo "watchdog: no RESULT line after 900 s; ending the game"; for p in $(copy_pids); do kill "$p" 2>/dev/null || true; done
) &
wd=$!
mono "${CWAN_CLI:?set CWAN_CLI in local.env}" play "$NAME" > "$OUT/play-$NAME-$LABEL.out" 2>&1 || echo "cwan play exited $?"
kill "$wd" 2>/dev/null || true; wd=""
if [ ! -f "$LOG" ] || [ "$(stat -c %Y "$LOG")" -lt "$start" ]; then echo "no log from this run (the game didn't start?)"; exit 1; fi
cp "$LOG" "$OUT/log-$NAME-$LABEL.log"
restore_pristine after-$LABEL; finished=1
grep -E "Game version|Playable Area Expansion\]|selftest\]|Exception" "$OUT/log-$NAME-$LABEL.log" | grep -v "player at\|' at (\|selftest\] PASS" | cut -c1-700 || true
grep -q "RESULT PASS" "$OUT/log-$NAME-$LABEL.log" || { echo "no RESULT PASS line in this run"; exit 1; }
