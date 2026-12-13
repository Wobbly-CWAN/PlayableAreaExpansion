#!/usr/bin/env bash
# Runs run.sh on each copy in turn, with a watchdog: if within 120 s the copy's log shows the toolkit or the mod
# failed to load, the save redirect is missing, or no "ToolkitMods loaded" line shows, the game is killed: the run ends
# instead of idling at the menu, and the copy's game can't autosave over the real Steam saves.
# Usage: PAESelfTest/batch.sh <label>
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
[ -f "$repo/local.env" ] || { echo "Copy $repo/local.env.example to $repo/local.env and fill it in." >&2; exit 1; }
. "$repo/local.env"
S=$repo/PAESelfTest/run.sh; LABEL=$1
C=${COPIES:?set COPIES in local.env}
T=${CWAN_TEST_COPY:?set CWAN_TEST_COPY in local.env}
one() {
  local name=$1 dir=$2 id=$3 log="$2/BepInEx/LogOutput.log" start; start=$(date +%s)
  (
    for i in $(seq 1 120); do
      sleep 1
      [ -f "$log" ] && [ "$(stat -c %Y "$log")" -ge "$start" ] || continue
      if grep -q "Could not load \[Playable Area Expansion\|Skipping type \[ModdingToolkit\|Skipping \[PAESelfTest" "$log"; then
        echo "watchdog: load failure in $name, killing the game"; pkill -x "Wobbly Life.exe"; pkill -x "Wobbly Life_EOS"; exit 0
      fi
      if grep -q "ToolkitMods loaded" "$log"; then
        grep -q "saves go to" "$log" && exit 0
        echo "watchdog: no save redirect in $name, killing the game before it saves"; pkill -x "Wobbly Life.exe"; pkill -x "Wobbly Life_EOS"; exit 0
      fi
    done
    echo "watchdog: no 'ToolkitMods loaded' in $name after 120 s, killing the game"; pkill -x "Wobbly Life.exe"; pkill -x "Wobbly Life_EOS"
  ) &
  $S "$name" "$dir" "$id" "$LABEL"
  wait
  echo "=== done $name"
}
# Usage: PAESelfTest/batch.sh <label> [0.9|steam]: the three supported copies, only old-0.9.6.5, or 1.1 and 1.2 on the Steam exe.
if [ "${2:-}" = steam ]; then
  export STEAM=1
  one old-1.1.0.0 $C/old-1.1.0.0 ba1b87f0-ff88-4f0f-a950-d29ce1af6345
  one cwan-test "$T" 3ea84ebb-3cd7-4b1d-9b72-4e3ec91f0d94
  exit 0
fi
if [ "${2:-}" = 0.9 ]; then
  one old-0.9.6.5 $C/old-0.9.6.5 1a95cd2c-ceb0-48c0-a939-5fc20588f38f
  exit 0
fi
one old-1.0.0.3 $C/old-1.0.0.3 ef99c8a5-b403-4ab4-a89f-170accfe5911
one old-1.1.0.0 $C/old-1.1.0.0 ba1b87f0-ff88-4f0f-a950-d29ce1af6345
one cwan-test "$T" 3ea84ebb-3cd7-4b1d-9b72-4e3ec91f0d94
