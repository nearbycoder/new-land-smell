#!/bin/bash
# Run an editor method without a window:   tools/unity.sh Setup.Run [more editor arguments]
#   PROJ=<folder>  another project folder (default: unity/ next to tools/, or the folder above tools/ if that is the project)
#   LOG=<file>     another log file      NOQUIT=1  leave -quit out (for methods that quit by themselves)
#   GFX=0          -nographics (compile, import, tests; not for captures)      MAX=60  how many lines to show
#   XVFB_NUM=151 XVFB_LAST=159   the private display numbers to choose from
#   tools/unity.sh -            only compile and import
set -uo pipefail
R="$(cd "$(dirname "$0")/.." && pwd)"
if [ -z "${PROJ:-}" ]; then for d in "$R/unity" "$R/game" "$R"; do [ -f "$d/ProjectSettings/ProjectVersion.txt" ] && { PROJ="$d"; break; }; done; fi
[ -n "${PROJ:-}" ] && [ -f "$PROJ/ProjectSettings/ProjectVersion.txt" ] || { echo "no Unity project: set PROJ=<folder>"; exit 2; }
PROJ="$(cd "$PROJ" && pwd)"; V=$(awk '/m_EditorVersion:/{print $2}' "$PROJ/ProjectSettings/ProjectVersion.txt")
U="${UNITY:-$HOME/Unity/Hub/Editor/$V/Editor/Unity}"; [ -x "$U" ] || { echo "no editor at $U"; exit 2; }
M="${1:--}"; [ $# -gt 0 ] && shift; NAME="${M//[^A-Za-z0-9._]/}"; NAME="${NAME:-compile}"; [ "$M" = - ] && NAME=compile
L="${LOG:-$R/build/logs/$NAME.log}"; mkdir -p "$(dirname "$L")"
# A temp folder of our own: Unity lists the shared one at start and hangs when it is large.
export TMPDIR="${NLS_TMP:-$HOME/idle8/tmp/new-land-smell}"; mkdir -p "$TMPDIR"
X="$HOME/.local/share/ptt-unity-libs"; [ -d "$X" ] && export LD_LIBRARY_PATH="$X${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
A=(-batchmode -projectPath "$PROJ" -logFile "$L"); [ "${NOQUIT:-0}" = 1 ] || A+=(-quit); [ "${GFX:-1}" = 0 ] && A+=(-nographics); [ "$M" = - ] || A+=(-executeMethod "$M")
# Vulkan on the real GPU behind a private screen. Display numbers 151 to 159 are ours on this shared machine; "xvfb-run -a" clashes when several start at once, so a lock file per number decides who has it.
RUN=(); if [ "${GFX:-1}" != 0 ]; then
  mkdir -p "$HOME/idle8/locks"; N=""
  while [ -z "$N" ]; do for i in $(seq "${XVFB_NUM:-151}" "${XVFB_LAST:-159}"); do exec 7>"$HOME/idle8/locks/display.$i"; if flock -n 7 && [ ! -e "/tmp/.X11-unix/X$i" ]; then N=$i; break; fi; exec 7>&-; done; [ -n "$N" ] || sleep 2; done
  RUN=(xvfb-run -n "$N" -s "-screen 0 1280x720x24"); A+=(-force-vulkan); fi
[ -f "$PROJ/Temp/UnityLockfile" ] && command -v fuser >/dev/null && fuser -s "$PROJ/Temp/UnityLockfile" 2>/dev/null && { echo "another editor has $PROJ open: use a copy (cp -a --reflink=auto) and PROJ="; exit 3; }
# Editors of all games share this machine: more than a few at once push it into swap and everybody waits ten times as long. EDITORS=4 places, waited for at most 15 minutes; EDITORS=0 does not wait.
E="${EDITORS:-4}"; LK="$HOME/idle8/locks"; T0=$(date +%s); GOT=0; mkdir -p "$LK"
while [ "$E" -gt 0 ] && [ $GOT = 0 ]; do
  for i in $(seq 1 "$E"); do exec 6>>"$LK/editor.$i"; flock -n 6 && { GOT=1; break; }; exec 6>&-; done
  [ $GOT = 1 ] && break; W=$(($(date +%s) - T0)); [ $W -ge 900 ] && { echo "unity: no free editor place for 15 minutes, starting anyway"; break; }; [ $W -lt 3 ] && echo "unity: $E editors are running on this machine, waiting for a place"; sleep 3
done
S=$(date +%s)
for TRY in 1 2 3; do
  "${RUN[@]}" "$U" "${A[@]}" "$@" 6>&- 7>&-; C=$?      # helpers that Unity leaves running must not keep the places
  # 7000.0.0b2 forgets to restore the projects it generates when an assembly turns up after the first start (new package, module installed later) and calls that a compiler error.
  # Its build folder is only a cache: without it the next start restores everything (about 15 s more).
  if [ $C != 0 ] && [ $TRY -lt 3 ] && grep -aq "NETSDK1004" "$L" && ! grep -aq "error CS" "$L"; then echo "unity: beta restore bug (NETSDK1004), clearing Library/MSBuild and starting again"; rm -rf "$PROJ/Library/MSBuild"; continue; fi; break
done
grep -aE "error [A-Z]+[0-9]+:|^(KIT|BUILD|SETUP|SHOT|TEST|PLAY|BOT|PERF|NLS)\b|Shader error|Exception(:|$)|Aborting batchmode|Build Failed|error: |licens.*(fail|error|denied)|executeMethod .*(could not|not found)" "$L" | grep -avE "Licensing::|^\s+at " | sed "s#$PROJ/##g" | awk '!s[$0]++' | head -n "${MAX:-60}"
echo "exit $C after $(($(date +%s) - S)) s, log $L"; exit $C
