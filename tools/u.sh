#!/bin/bash
# Your own copy of the project, brought up to date with unity/, and one static method run in it with the real graphics card and no window.
#   tools/u.sh <owner> <Class.Method> [arguments]        for example   tools/u.sh land Shot.Take -out build/shots/land.png -t 2,8 -method NLS.LandShot.Cheat
#   tools/u.sh <owner> -                                  only import and compile, and list what is wrong
# The copy is /dev/shm/nls-<owner>, and it starts from the imported project /dev/shm/nls-main (waits for /dev/shm/nls-main/READY). Your edits belong in unity/ (the copy is overwritten from there). Put test-only code in unity/Assets/Editor/Test<Owner>.cs or, to keep it out of the project,
# in build/u-<owner>-extra/ : those files are copied to Assets/Editor/Extra. Two editors at most run at once for the whole team; the script waits for a place. See the head of Editor/Shot.cs for Shot.Take.
set -uo pipefail
R="$(cd "$(dirname "$0")/.." && pwd)"; [ $# -ge 2 ] || { sed -n 2,7p "$0"; exit 2; }
W="${1//[^a-z0-9-]/}"; M="$2"; shift 2; RAM="${NLS_RAM:-/dev/shm}"; D="$RAM/nls-$W"; LOGS="$RAM/nls-logs"; mkdir -p "$LOGS"          # in memory: the disk of this machine stalls when several projects import at once
[ "${KIT_LOCK_HELD:-}" = nls-editor ] || { export KIT_LOCK_NAME=nls-editor KIT_SLOTS="${KIT_SLOTS:-2}" KIT_LOCK_WHO="u-$W $M"; exec "$R/tools/lock.sh" "$0" "$W" "$M" "$@"; }
exec 8>"$R/build/.u-$W.lock"; flock -w 900 8 || { echo "u-$W: somebody else is using this copy"; exit 75; }
if [ ! -f "$D/Library/ArtifactDB" ]; then
  mkdir -p "$D"; for i in $(seq 180); do [ -f "$RAM/nls-main/READY" ] && break; [ "$i" = 1 ] && echo "u-$W: waiting for the first import of the main project"; sleep 5; done
  S="$RAM/nls-main/Library"; [ -d "$S" ] && { echo "u-$W: making the copy"; mkdir -p "$D/Library"; rsync -a --exclude '*-lock' --exclude /MSBuild --exclude /Bee --exclude /LibraryInitializing "$S/" "$D/Library/"; }
fi
rsync -a --delete --exclude /Library --exclude /Temp --exclude /Logs --exclude /UserSettings --exclude /obj --exclude '*.csproj' --exclude '*.slnx' --exclude /NuGet.config --exclude /global.json --exclude /Assets/Editor/Extra "$R/unity/" "$D/"
rm -rf "$D/Assets/Editor/Extra"; [ -d "$R/build/u-$W-extra" ] && { mkdir -p "$D/Assets/Editor/Extra"; cp -a "$R/build/u-$W-extra/." "$D/Assets/Editor/Extra/"; }
# U_ONLY="Land.cs Nls.cs": keep only these files of Assets/Scripts (plus Refs and Tiers), for pictures of one part while others do not compile yet.
if [ -n "${U_ONLY:-}" ]; then find "$D/Assets/Scripts" -name '*.cs' | while read -r f; do n="$(basename "$f")"; case " $U_ONLY Refs.cs Tiers.cs " in *" $n "*) ;; *) rm -f "$f" "$f.meta";; esac; done; fi
export NLS_ROOT="$R"; A=(); [ "$M" = - ] || A=(-call "$M")
# A file somebody is half way through writing must not stop you: names listed in U_SKIP (space separated, relative to Assets) are left out of the copy.
for f in ${U_SKIP:-}; do rm -rf "$D/Assets/$f" "$D/Assets/$f.meta"; done
NOQUIT=1 PROJ="$D" LOG="$LOGS/u-$W.log" timeout "${U_TIMEOUT:-900}" "$R/tools/unity.sh" U.Run "${A[@]}" "$@" 8>&-; C=$?
[ $C = 0 ] && echo "u-$W: $M done" || echo "u-$W: $M FAILED (exit $C). Whole log: $LOGS/u-$W.log"; exit $C
