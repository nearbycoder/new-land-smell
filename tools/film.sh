#!/bin/bash
# Films the real game and cuts the trailer, the loops of the site and the press kit.   tools/film.sh takes|cut|all [player]      ONLY="t4 t9" tools/film.sh takes
# Each take is a line of game commands (Scripts/Dev.cs) in one run of the Linux player with a fixed frame time, so a slow machine films at full speed. Frames: build/film/<take>/0000.jpg ...
set -uo pipefail; cd "$(dirname "$0")/.." || exit 1; O="$PWD/build/film"; mkdir -p "$O" site/media press; B="${2:-$PWD/build/out/linux/NewLandSmell.x86_64}"; FONT="unity/Assets/Resources/Fonts/Display.ttf"
run() {   # name, commands
  [ -z "${ONLY:-}" ] || [[ " $ONLY " == *" $1 "* ]] || return 0
  W=1920 H=1080 PULSE_SERVER=unix:/nonexistent timeout 900 nice -n 19 tools/nested.sh "$B" -force-vulkan -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -nosave -fresh -seed 7 -fps 30 -tier 3 -out "$O" -do "$2" -logFile - > "$O/$1.log" 2>&1; grep -aE "^FILM|^SHOT|^DEV|Exception" "$O/$1.log"
}
takes() {
  E="until band; release"
  run first "hud 0; time .27; cam 0 14 95; wait 1; film t1 3.2; act 1 0; hud 0; time .28; cam 10 24 60; wait 1; film t2 8 &; wait .3; hold 1 4 -3; $E; wait 7; until calm; hold 1 5 -4; $E; wait 5; hold 1 -4 -4; $E; until calm; time .30; cam 25 14 30 0 1 0; wait 1; film t4 3"
  run logo "hud 1; time .27; wait 2.5; film t13 5; hud 0; wait .2; film t13b 5"
  run two "act 2 .8; hud 0; rain 0; time .42; cam -15 26 78; wait 1; film t5 9 &; wait .2; hold 1 -26 -12; $E; wait 2; aim 26 -14; wait 6; until calm; time .66; cam 25 13 40 -8 3 -8; wait .5; film t7 6 &; hold 1 -10 -12; $E; wait 5"
  run inside "act 2 .5; give 1e7; inside; wait 2; film t11 7 &; room 1; wait 2.4; room 2; wait 2.4; room 4; wait 3"
  run three "act 3 .7; hud 0; rain 0; time .70; cam 0 20 110; wait 1; film t9 6 &; $(for i in $(seq 0 175); do printf 'cam %s 19 105; ' "$(LC_ALL=C awk "BEGIN{print $i*.16-14}")"; done) wait .2"
  run four "act 4 .7; hud 0; time .78; cam -20 15 92; wait 1; temper 2; film t10 7 &; hold 1 10 -10; $E; wait 6"
  run five "act 5 .15; hud 0; cam 0 12 60; wait 2; film t12 6 &; hold 1 0 -6; $E; wait 5"
  run grow "act 2 .25; hud 0; rain 0; time .4; cam -10 26 74; wait .5; film t6 5 &; speed 40; hold 1 12 -8; wait .6; release; wait .4; hold 1 -12 -6; wait .6; release; wait .4; hold 1 4 -14; wait .6; release; wait 3"
}
[ "${1:-all}" = cut ] || takes
