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
  run two "act 2 .8; hud 0; rain 0; time .42; cam -15 26 78; wait 1; film t5 9 &; wait .2; hold 1 -26 -12; $E; wait 2; aim 26 -14; wait 6; until calm; nums 0; time .66; cam 25 13 40 -8 3 -8; wait .5; film t7 6 &; hold 1 -10 -12; $E; wait 5"
  run inside "act 2 .5; give 1e7; inside; wait 2; film t11 7 &; room 1; wait 2.4; room 2; wait 2.4; room 4; wait 3"
  run three "act 3 .7; hud 0; nums 0; rain 0; time .70; cam 0 20 110; wait 1; film t9 6 &; $(for i in $(seq 0 175); do printf 'cam %s 19 105; ' "$(LC_ALL=C awk "BEGIN{print $i*.16-14}")"; done) wait .2"
  run four "act 4 .7; hud 0; nums 0; time .78; cam -20 15 92; wait 1; temper 2; film t10 7 &; hold 1 10 -10; $E; wait 6"
  run five "act 5 .15; hud 0; cam 0 12 60; wait 2; film t12 6 &; hold 1 0 -6; $E; wait 5"
  run cover "act 2 .8; hud 0; nums 0; rain 0; time .36; cam -18 17 84; wait 1; hold 1 -14 -10; $E; wait 1.6; shot cover_a.png; wait 1.2; shot cover_b.png; until calm; time .30; wait 2; shot cover_c.png; act 3 .8; hud 0; rain 0; time .33; cam 0 17 112; wait 2; shot cover_d.png; quit"
  run grow "act 2 .25; hud 0; nums 0; rain 0; time .4; cam -10 26 74; wait .5; film t6 5 &; speed 40; hold 1 12 -8; wait .6; release; wait .4; hold 1 -12 -6; wait .6; release; wait .4; hold 1 4 -14; wait .6; release; wait 3"
}
[[ "${1:-all}" =~ ^(cut|sound)$ ]] || takes
[ "${1:-all}" = takes ] && exit
# ---- the cut: take, first frame, seconds, words
C="$O/cut"; [ "${1:-all}" = sound ] || rm -rf "$C"; mkdir -p "$C"; A=unity/Assets/Resources/Audio; X=(-c:v libx264 -preset slow -pix_fmt yuv420p -r 30)
cutlist() { cat <<'L'
t1|0|2.8|You are a volcano.
t2|0|1.8|It is your first day.
t2|54|3.2|
t4|10|1.7|Somebody is pleased.
t5|30|4.0|Point. It goes there.
t6|10|3.2|
t7|50|3.4|They always get out in time.
card|0|2.0|
t9|10|3.6|
t10|40|3.2|
t11|60|3.0|Do some work on yourself.
t12|30|2.6|
t13|20|3.5|
L
}
magick -size 1920x1080 xc:'#24626b' \( -size 1180x360 xc:'#f9efd9' -fill '#2b211c' -font unity/Assets/Fonts/TextBold.ttf -pointsize 58 -gravity center -annotate +0+40 'Very warm. Floor was lava.\nWould evacuate again.' -fill '#b83a26' -font "$FONT" -pointsize 50 -gravity north -annotate +0+34 'Tavi, five stars' \) -gravity center -composite "$C/card.png"
[ "${1:-all}" = sound ] || { i=0; : > "$C/list.txt"; while IFS='|' read -r take from sec words; do i=$((i+1)); s=$(printf '%s/%02d.mp4' "$C" $i); T=""; [ -z "$words" ] || { printf '%s' "$words" > "$C/$i.txt"; X0="(w-tw)/2"; [ "$take" = t11 ] && X0=90; T=",drawtext=fontfile=$FONT:textfile=$C/$i.txt:fontsize=84:fontcolor=0xfff7e6:shadowcolor=0x1c0c08cc:shadowx=0:shadowy=4:x=$X0:y=h*.80:alpha='min(1,t*5)*min(1,($sec-t)*5)'"; }
  if [ "$take" = card ]; then ffmpeg -nostdin -v error -y -loop 1 -framerate 30 -t "$sec" -i "$C/card.png" -vf "format=yuv420p" "${X[@]}" -crf 14 "$s"; else ffmpeg -nostdin -v error -y -framerate 30 -start_number "$from" -i "$O/$take/%04d.jpg" -t "$sec" -vf "scale=1920:1080,format=yuv420p$T" "${X[@]}" -crf 14 "$s"; fi; echo "file '$s'" >> "$C/list.txt"; done < <(cutlist); }
ffmpeg -nostdin -v error -y -f concat -safe 0 -i "$C/list.txt" -c copy "$C/silent.mp4"; D=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$C/silent.mp4"); echo "trailer $D s"
S="$A/Sfx"; M="$A/Music"; d() { echo "adelay=$1:all=1,volume=$2"; }
ffmpeg -nostdin -v error -y -i "$M/title_base.ogg" -i "$M/act2_base.ogg" -i "$M/act2_melody.ogg" -i "$M/act2_rhythm.ogg" -i "$M/act2_sparkle.ogg" -i "$S/waves_near.ogg" -i "$S/erupt_m_1.ogg" -i "$S/gull_1.ogg" -i "$S/erupt_l_1.ogg" -i "$S/luggage_1.ogg" -i "$S/stamp_1.ogg" -i "$S/thunder_1.ogg" -i "$S/erupt_h_1.ogg" -i "$S/inside_open_1.ogg" -i "$S/hiccup_1.ogg" -i "$M/act5_base.ogg" -i "$S/cheer_1.ogg" -filter_complex "
[0]atrim=0:4.6,afade=t=out:st=4:d=0.6,volume=.8[a0];[1]atrim=0:24.6,$(d 4700 .8)[a1];[2]atrim=0:24.6,$(d 4700 .9)[a2];[3]atrim=0:24.6,$(d 4700 .8)[a3];[4]atrim=0:24.6,$(d 4700 .7)[a4];[5]atrim=0:5,volume=.5[a5];[6]$(d 4600 1.0)[a6];[7]$(d 8000 .8)[a7];[8]$(d 10800 .8)[a8];[9]$(d 17500 .8)[a9];[10]$(d 20200 1)[a10];[11]$(d 26000 .9)[a11];[12]$(d 27300 .9)[a12];[13]$(d 28900 .9)[a13];[14]$(d 36300 1)[a14];[15]atrim=0:6,$(d 31800 .8)[a15];[16]$(d 18600 .5)[a16];
[a0][a1][a2][a3][a4][a5][a6][a7][a8][a9][a10][a11][a12][a13][a14][a15][a16]amix=inputs=17:normalize=0:duration=longest,atrim=0:$D,afade=t=out:st=$(LC_ALL=C awk "BEGIN{print $D-.5}"):d=0.5,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000[o]" -map '[o]' -c:a aac -b:a 160k "$C/sound.m4a"
ffmpeg -nostdin -v error -y -i "$C/silent.mp4" -i "$C/sound.m4a" -map 0:v -map 1:a -c:v libx264 -preset slow -crf 25 -maxrate 4500k -bufsize 9M -pix_fmt yuv420p -c:a copy -movflags +faststart site/media/trailer.mp4
[ "${1:-all}" = sound ] && { ls -la site/media/trailer.mp4; exit; }
# ---- loops of the site and the press kit
loop() { ffmpeg -nostdin -v error -y -framerate 30 -start_number "$2" -i "$O/$1/%04d.jpg" -t "$3" -vf "$4,format=yuv420p" -an -c:v libx264 -preset slow -crf "$5" -movflags +faststart "$6"; }
still() { magick "$O/$1/$(printf %04d "$2").jpg" -resize "$3^" -gravity center -extent "$3" -quality "${5:-84}" "$4"; }
loop t2 0 2 "crop=1440:1080,scale=960:720" 25 site/media/hold.mp4; loop t2 50 5 "crop=1440:1080,scale=960:720" 26 site/media/letgo.mp4; loop t5 40 6 "crop=1440:1080,scale=960:720" 26 site/media/steer.mp4
still t2 30 960x720 site/media/hold.webp; still t2 75 960x720 site/media/letgo.webp; still t5 110 960x720 site/media/steer.webp
loop t9 0 6 "scale=1920:1080" 26 site/media/hero.mp4; still t9 0 1920x1080 site/media/hero.webp; still t10 90 1920x1080 site/media/trailer.webp
still t4 10 1280x720 site/media/act1.webp; still t5 200 1280x720 site/media/act2.webp; still t9 90 1280x720 site/media/act3.webp; still t10 90 1280x720 site/media/act4.webp; still t12 120 1280x720 site/media/act5.webp
loop t5 30 8 "scale=1280:720" 26 press/loop.mp4; still t5 60 1920x1080 press/shot-1.jpg 90; still t9 90 1920x1080 press/shot-2.jpg 90; still t10 90 1920x1080 press/shot-3.jpg 90; still t11 90 1920x1080 press/shot-4.jpg 90
for f in trailer hero hold letgo steer; do [ -s site/media/$f.mp4 ] || { echo "NOT MADE: $f.mp4"; BAD=1; }; done; node site/media.mjs; ls -la site/media/*.mp4 press | awk '{print $5,$9}'; exit ${BAD:-0}
