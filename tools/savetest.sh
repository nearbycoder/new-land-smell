#!/bin/bash
# Saves in the real Linux player: written, read again, damaged, cut, lost, and from a newer version.   tools/savetest.sh [player]
cd "$(dirname "$0")/.." || exit 1; B="${1:-$PWD/build/out/linux/NewLandSmell.x86_64}"; T=$(mktemp -d); D="${XDG_CONFIG_HOME:-$HOME/.config}/unity3d/Nearbycoder/New Land Smell"
play() { W=640 H=360 PULSE_SERVER=unix:/nonexistent timeout 120 tools/nested.sh "$B" -force-vulkan -screen-fullscreen 0 -screen-width 640 -screen-height 360 -tier 0 -slot "$1" ${4:-} -do "$2" -logFile - 2>&1 | grep -aE "^STATS|^STORE|^DEV|Exception" > "$T/$1.$3"; }
val() { grep -a ^STATS "$T/$1.$2" | tail -1 | grep -oE "\"$3\":[^,}]*" | head -1 | cut -d: -f2; }
one() {   # slot, how to hurt it
  rm -rf "$D/$1"; play "$1" "give 5000; wait 1; save; wait .3; give 7777; wait .5; save; wait .3; stats; wait .2" a "-act 1 -fresh"
  case "$2" in none) ;; both) for x in sav bak; do printf 'rubbish' > "$D/$1/island.$x"; done;; newer) python3 - "$D/$1/island.sav" <<'P'
import sys,struct,zlib
p=sys.argv[1]; b=bytearray(open(p,'rb').read()); struct.pack_into('<i',b,8,struct.unpack_from('<i',b,8)[0]+1); struct.pack_into('<I',b,4,zlib.crc32(bytes(b[8:]))); open(p,'wb').write(b)
P
    ;; flip) python3 -c "import sys;p=sys.argv[1];b=bytearray(open(p,'rb').read());b[len(b)//2]^=90;open(p,'wb').write(b)" "$D/$1/island.sav";; cut) truncate -s 1000 "$D/$1/island.sav";; esac
  play "$1" "wait .5; stats; wait .2" b
  a=$(val "$1" a offerings) b=$(val "$1" b offerings) r=$(val "$1" b recovered) e=$(val "$1" b errors); case "$2" in none) want=$(python3 -c "print(abs($a-$b)<$a*.2+50 and '$r'=='false')");; both) want=$(python3 -c "print($b<100 and '$r'=='true')");; *) want=$(python3 -c "print(abs($a-$b)<$a*.05 and '$r'=='true')"); grep -q "^STORE used bak" "$T/$1.b" || want=False;; esac   # leaving saves once more, so the backup is the save made just before it
  [ "$want" = True ] && [ "$e" = 0 ] && echo "ok   $2: had $a, came back with $b, recovered $r, errors $e" || { echo "FAIL $2: had $a, came back with $b, recovered $r, errors $e"; cat "$T/$1.b" | cut -c1-300; }
}
one t-none none & one t-flip flip & one t-cut cut & one t-both both & one t-newer newer & wait; rm -rf "$T" "$D"/t-{none,flip,cut,both,newer}
