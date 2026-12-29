#!/bin/bash
# The on and off pictures of docs/GRAPHICS.md, taken from the real game by the picture server:   tools/graphics.sh    or ONLY="07 08" tools/graphics.sh
# One line for each: number name act | commands before | second at which the world stops | yaw elevation distance x y z hour
cd "$(dirname "$0")/.." || exit 1; T="build/shots/graphics"; mkdir -p "$T" docs/graphics
LIST='
01 noise       2 | wait 1 | 3 | 12 30 60 0 2 0 .36
02 normals     2 | wait 1 | 3 | 12 24 26 0 2 -6 .30
03 roughness   2 | wait 1 | 3 | 12 24 26 0 2 -6 .30
04 occlusion   2 | wait 1 | 3 | 12 30 40 0 2 -4 .36
05 shadows     2 | wait 1 | 3 | 12 30 30 0 2 -4 .33
06 scattering  2 | wait 1 | 3 | 12 16 26 0 3 -4 .28
07 reflection  2 | wait 1 | 3 | 12 9 80 0 2 0 .70
08 caustics    3 | wait 1 | 3 | 12 34 40 8 -1 -14 .40
09 rim         2 | wait 1 | 3 | 12 16 26 0 3 -4 .70
10 fog         4 | wait 1 | 3 | 12 12 90 0 3 0 .70
11 bloom       1 | hold 1 3 -4; wait 1.8; release | 5 | 12 24 50 0 3 0 .90
12 aces        2 | hold 1 3 -4; wait 1.8; release | 5 | 12 24 60 0 3 0 .70
'
echo "$LIST" | while IFS='|' read -r who cmds at cam; do
  set -- $who; [ -n "$3" ] || continue; n=$1 name=$2 act=$3; [ -z "${ONLY:-}" ] || [[ " $ONLY " == *" $n "* ]] || continue
  a=$(echo $at); read -r on off < <(LC_ALL=C awk -v a="$a" "BEGIN{printf \"%04.1f %04.1f\\n\", a+.4, a+.9}")
  tools/shot.sh "$T/$n.png" -act "$act" -noui -tier "${TIER:-3}" -do "$cmds" -each NLS.Lab.Pairs -from "$a" -pairs "$((10#$n-1)) $(echo $cam)" -t "$on,$off" < /dev/null | grep -v "^SHOT ok"
  for s in on off; do f="$T/${n}_${!s}.png"; [ -f "$f" ] && magick "$f" -quality 88 "docs/graphics/$n-$name-$s.jpg"; done
done
