#!/bin/bash
# The on and off pictures of docs/GRAPHICS.md, taken by the real player (no editor needed):   tools/graphics.sh [player]    or ONLY="07 08" tools/graphics.sh
# One line for each: number name act | commands before the world stops | yaw elevation distance x y z hour
cd "$(dirname "$0")/.." || exit 1; B="${1:-build/out/linux/NewLandSmell.x86_64}"; [ -x "$B" ] || B=build/out/dev/NewLandSmell.x86_64; T="$PWD/build/shots/graphics"; mkdir -p "$T" docs/graphics; S="${SIZE:-1920x1080}"
LIST='
01 noise       2 | | 12 30 48 0 2 0 .42
02 normals     2 | | 12 22 20 4 2 -14 .36
03 roughness   2 | | 12 20 22 4 1 -14 .30
04 occlusion   2 | | 12 26 24 -8 2 -10 .42
05 shadows     2 | | 12 34 22 -8 2 -10 .36
06 scattering  2 | | 192 14 20 -8 3 -8 .30
07 reflection  2 | | 12 7 75 0 3 0 .42
08 caustics    2 | | 12 40 34 6 0 -24 .46
09 rim         2 | | 192 14 24 -8 3 -8 .70
10 fog         4 | | 12 9 95 0 4 0 .70
11 bloom       2 | hold 1 3 -8; until band; release; wait 1.3 | 12 20 46 0 5 0 .92
12 aces        2 | hold 1 3 -8; until band; release; wait 1.3 | 12 20 60 0 5 0 .70
'
for act in 2 4; do   # one start for each act
  D=""; while IFS='|' read -r who cmds cam; do set -- $who; [ "${3:-}" = "$act" ] || continue; [ -z "${ONLY:-}" ] || [[ " $ONLY " == *" $1 "* ]] || continue; set -- $who $cam; k=$((10#$1-1))
    D="$D speed 1; rain 0;${cmds:+$cmds;} time ${10}; cam $4 $5 $6 $7 $8 $9; speed 0; rain 0; wait 1.5; shot $1_on; lab $k off; wait .8; shot $1_off; lab $k on;"; done <<< "$LIST"
  [ -n "$D" ] || continue
  H=${S#*x} W=${S%x*} timeout 900 tools/nested.sh "$PWD/${B#$PWD/}" -force-vulkan -screen-fullscreen 0 -screen-width ${S%x*} -screen-height ${S#*x} -nosave -fresh -hud 0 -fps 30 -tier "${TIER:-3}" -act $act -out "$T" -do "wait 3; $D" -logFile - > "$T/log$act.txt" 2>&1; grep -aE "^DEV done|Exception|NLS .*error" "$T/log$act.txt" | head -5
done
echo "$LIST" | while read -r n name _; do [ -n "$n" ] || continue; for s in on off; do f="$T/${n}_$s.png"; [ -f "$f" ] && magick "$f" -resize 1600x -quality 86 "docs/graphics/$n-$name-$s.jpg"; done; done
