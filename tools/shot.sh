#!/bin/bash
# A picture of the real game from the picture server:   tools/shot.sh <out.png> [switches of Editor/Shot.cs and Scripts/Dev.cs]
#   tools/shot.sh build/shots/a3.png -act 3 -t 4,9 -w 1600 -h 900 [-noui] [-tier 2] [-do "hold 1 9 -4; wait 2; release"] [-method NLS.Something.Cheat]
# Your saved edits in unity/ count: the server refreshes the project first. Check them with tools/check.sh before you ask, because a file that does not compile stops everybody.
[ -s "$(dirname "$0")/../build/NOTICE.txt" ] && cat "$(dirname "$0")/../build/NOTICE.txt"
R="$(cd "$(dirname "$0")/.." && pwd)"; Q="$R/build/req"; "$R/tools/server.sh" status >/dev/null || { echo "no picture server: tools/server.sh start"; exit 3; }
O="$1"; shift; case "$O" in /*) ;; *) O="$R/$O";; esac; mkdir -p "$(dirname "$O")"; N="$(date +%s%N)-$$"; { printf '%s\n' -out "$O"; for a in "$@"; do printf '%s\n' "$a"; done; } > "$Q/$N.tmp"; mv "$Q/$N.tmp" "$Q/$N.req"
for i in $(seq $(( ${WAIT:-300} * 5 ))); do [ -f "$Q/$N.done" ] && { C=$(head -1 "$Q/$N.done"); tail -n +2 "$Q/$N.done"; rm -f "$Q/$N.done"; exit "$C"; }; sleep .2; done; rm -f "$Q/$N.req"; echo "no answer in ${WAIT:-300} s: $(tail -1 "$R/build/logs/server.log" | cut -c1-200)"; exit 9
