#!/bin/bash
# Build players from Linux.   tools/build.sh <web|windows|mac|linux|android|dev|desktop|all> [--quick] [--here] [--no-setup]
#   web       IL2CPP, takes a heavy slot. Twice: DXT for computers and ASTC for phones, one page that picks. --quick: DXT only, little optimising
#   android   IL2CPP, takes a heavy slot. Signed with the release key of this game (tools/android.sh)
#   windows, mac, linux   CoreCLR, no slot needed.  desktop = these three in one editor start.  dev = unpacked Linux development player for tests, fastest
#   all       web in one editor, desktop and then android in another
# Results: build/out/<target>. Every group builds in its own copy of the project (build/twin/<web|desktop|android>, cheap with btrfs), so your editor can stay open. --here builds in the project itself.
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"; T="$ROOT/tools"; if [ -z "${PROJ:-}" ]; then for d in "$ROOT/unity" "$ROOT/game" "$ROOT"; do [ -f "$d/ProjectSettings/ProjectVersion.txt" ] && { PROJ="$d"; break; }; done; fi; export KIT_OUT="${KIT_OUT:-$ROOT/build/out}"
Q=(); HERE=0; SET=1; W=""; ARGS=("$@"); for a in "$@"; do case "$a" in --quick|-quick) Q=(-quick);; --here) HERE=1;; --no-setup) SET=0;; -*) echo "unknown option $a"; exit 2;; *) W="$a";; esac; done
[ -n "$W" ] || { sed -n 2,9p "$0"; exit 2; }; mkdir -p "$KIT_OUT" "$ROOT/build/logs" "$ROOT/build/twin"
twin() {        # a copy of the project for one group of targets, brought up to date
  [ $HERE = 1 ] && { echo "$PROJ"; return; }; local d="$ROOT/build/twin/$1"
  # The package cache is most of the files and never changes: it is copied once. Everything else of Library makes the first import of the copy short.
  if [ ! -f "$d/Library/ArtifactDB" ]; then mkdir -p "$d"; [ -f "$PROJ/Library/ArtifactDB" ] && { rm -rf "$d/Library.new" "$d/Library"; cp -a --reflink=auto "$PROJ/Library" "$d/Library.new" 2>/dev/null; rm -rf "$d"/Library.new/{MSBuild,Bee,ArtifactDB-lock,SourceAssetDB-lock,LibraryInitializing}; mv "$d/Library.new" "$d/Library"; }; fi
  rsync -a --delete --exclude /Library --exclude /Temp --exclude /Logs --exclude /UserSettings --exclude /obj --exclude /build --exclude /.git --exclude '*.csproj' --exclude '*.slnx' --exclude /NuGet.config --exclude /global.json "$PROJ/" "$d/" >&2; echo "$d"
}
songs() {       # web: the songs leave the first download and lie beside the game as small files, fetched when their act begins (Scripts/Sound.cs)
  local r="$1/Assets/Resources/Audio/Music" o="$1/Assets/StreamingAssets/Music" f n; mkdir -p "$o" "$ROOT/build/songs"
  for f in "$r"/*.ogg; do n="$(basename "$f" .ogg)"; case "$n" in sting_*) continue;; esac; [ "$ROOT/build/songs/$n.mp3" -nt "$PROJ/Assets/Resources/Audio/Music/$n.ogg" ] || ffmpeg -nostdin -v error -y -i "$f" -c:a libmp3lame -b:a 96k -map_metadata -1 "$ROOT/build/songs/$n.mp3"; cp "$ROOT/build/songs/$n.mp3" "$o/"; rm -f "$f" "$f.meta"; done
}
go() {          # group, method, build target, more arguments
  local p c; exec 8>"$ROOT/build/twin/.$1.lock"; flock 8; p="$(twin "$1")"; [ "$1" != web ] || [ $HERE = 1 ] || songs "$p"
  # The order matters: Setup first makes sure that pipelines, quality levels and included shaders exist, in the same editor start.
  local m="Build.$2"; [ $SET = 1 ] && m="Build.With"
  KIT_BUILD="$2" PROJ="$p" LOG="$ROOT/build/logs/$2.log" "$T/unity.sh" "$m" -buildTarget "$3" "${Q[@]}" 8>&-; c=$?; exec 8>&-
  # URP shaders cached without a SubShader give a black game with a build that says it is fine
  local z; z=$(grep -ac "All SubShaders were stripped" "$ROOT/build/logs/$2.log" || true); [ "${z:-0}" = 0 ] || { echo "$z shaders lost all their SubShaders: the game would be black. Re-import the shaders of build/twin/$1 and build again"; [ $c != 0 ] || c=7; }; return $c
}
heavy() { [ "${KIT_LOCK_HELD:-}" = heavy ] && return 1; "$T/lock.sh" "$0" "$1" "${Q[@]}" $([ $HERE = 1 ] && echo --here) $([ $SET = 0 ] && echo --no-setup); exit $?; }
turn() {        # our own place in the queue can go to another of our own jobs: echo web > build/.turn
  local n; [ -s "$ROOT/build/.turn" ] || return 0; n=$(cat "$ROOT/build/.turn"); [ "$n" != "$1" ] || return 0; rm -f "$ROOT/build/.turn"; echo "this turn goes to $n"; exec "$0" "$n"
}
size() { du -sh --apparent-size "$1" 2>/dev/null | awk '{print "size " $1 "  " $2}'; }
case "$W" in
  dev) go desktop Dev Linux64 && size "$KIT_OUT/dev";;
  linux) go desktop Linux Linux64 && size "$KIT_OUT/linux";;
  windows) go desktop Windows Win64 && size "$KIT_OUT/windows";;
  mac) go desktop Mac OSXUniversal && { "$T/macsign.sh" "$KIT_OUT"/mac/*.app || echo "mac: not signed, run tools/macsign.sh"; size "$KIT_OUT/mac"; };;
  desktop) "$0" linux "${ARGS[@]:1}" && "$0" windows "${ARGS[@]:1}" && "$0" mac "${ARGS[@]:1}";;
  web) heavy web; turn web
       go web Web WebGL && size "$KIT_OUT/web";;
  android) heavy android; turn android; SLUG=$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["slug"])' "$PROJ/kit.json"); eval "$("$T/android.sh" key "$SLUG")" || exit 1; go android Android Android && "$T/android.sh" scrub "$KIT_OUT/android/$SLUG.apk" "$SLUG" && "$T/android.sh" check "$KIT_OUT/android/$SLUG.apk";;
  all) R=("${ARGS[@]}"); for i in "${!R[@]}"; do [ "${R[$i]}" = all ] && unset "R[$i]"; done
       "$0" web "${R[@]}" > "$ROOT/build/logs/all-web.txt" 2>&1 & A=$!; X=0; "$0" linux "${R[@]}" || X=1; "$0" windows "${R[@]}" || X=1; "$0" mac "${R[@]}" || X=1; "$0" android "${R[@]}" || X=1; wait $A || X=1; cat "$ROOT/build/logs/all-web.txt"; exit $X;;
  *) echo "unknown target $W"; exit 2;;
esac
