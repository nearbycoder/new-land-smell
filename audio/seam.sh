#!/bin/bash
# Lays two passes of every looped piece over each other exactly as the game does, from the encoded files, and draws the 12 s round the seam: audio/seam.sh <folder for results>
R="$(cd "$(dirname "$0")/.." && pwd)"; S="$1"; mkdir -p "$S"
for x in "title 20 72" "act1 24 84" "act2 32 104" "act3 24 92" "act4 24 88" "act5 20 60" "sleep 20 66" "credits 40 96"; do set -- $x; l=$(awk "BEGIN{printf \"%.6f\", $2*240/$3}"); sm=$(awk "BEGIN{printf \"%d\", $l*44100+.5}"); in=(); f=""; k=0
for o in "$R"/unity/Assets/Resources/Audio/Music/$1_*.ogg; do in+=(-i "$o"); f+="[$k:a]"; k=$((k+1)); done
ffmpeg -v error -y "${in[@]}" -filter_complex "${f}amix=inputs=$k:normalize=0,asplit[a][b];[b]adelay=${sm}S:all=1[c];[a][c]amix=inputs=2:normalize=0:duration=longest[m]" -map "[m]" -c:a pcm_f32le "$S/two_$1.wav"
ffmpeg -v error -y -ss "$(awk "BEGIN{print $l-6}")" -t 12 -i "$S/two_$1.wav" -c:a pcm_f32le "$S/seam_$1.wav"; echo "$1 loop $l s: $(ffmpeg -hide_banner -i "$S/two_$1.wav" -af ebur128=peak=true -f null - 2>&1 | grep -E '^ +(I|LRA|Peak):' | tr -s ' ' | tr '\n' ' ')"; done
C=4 W=440 H=220 "$R/audio/look.sh" "$S/seams.png" "$S"/seam_*.wav
