#!/bin/bash
# Plays the built Linux game on a private screen that nobody sees and collects its pictures.
#   tools/look.sh <name> [game switches]      for example   tools/look.sh act2 -act 2 -do "wait 3; shot noon; quit"      tools/look.sh first -fresh -shot start@3,first@20
# Pictures and player.log go to build/shots/<name>. Switches are at the head of Scripts/Dev.cs. W=1920 H=1080 size, GAME=<file> another build (default: the newest of build/out/dev and build/out/linux), LIMIT=300 seconds.
set -uo pipefail
R="$(cd "$(dirname "$0")/.." && pwd)"; [ $# -ge 1 ] || { sed -n 2,4p "$0"; exit 2; }; N="$1"; shift; O="$R/build/shots/$N"; mkdir -p "$O"
G="${GAME:-$(ls -t "$R"/build/out/{dev,linux}/*.x86_64 2>/dev/null | head -1)}"; [ -x "$G" ] || { echo "no Linux build yet: tools/build.sh dev"; exit 2; }
W="${W:-1920}"; H="${H:-1080}"; X="$HOME/.local/share/ptt-unity-libs"; [ -d "$X" ] && export LD_LIBRARY_PATH="$X${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
mkdir -p "$HOME/idle8/locks"; D=""; while [ -z "$D" ]; do for i in $(seq 155 159) $(seq 151 154); do exec 7>"$HOME/idle8/locks/display.$i"; if flock -n 7 && [ ! -e "/tmp/.X11-unix/X$i" ]; then D=$i; break; fi; exec 7>&-; done; [ -n "$D" ] || sleep 2; done
# A sound card that throws everything away: the mixer runs at the right speed and nobody hears it. The real save folder is never touched.
printf 'pcm.!default { type null }\nctl.!default { type null }\n' > "$O/.silent.conf"; mkdir -p "$O/home"
env -u WAYLAND_DISPLAY XDG_CONFIG_HOME="$O/home" PULSE_SERVER=unix:/nonexistent PIPEWIRE_REMOTE=nonexistent ALSA_CONFIG_PATH="$O/.silent.conf" timeout -k 10 "${LIMIT:-300}" xvfb-run -n "$D" -s "-screen 0 ${W}x${H}x24" "$G" -force-vulkan -screen-fullscreen 0 -screen-width "$W" -screen-height "$H" -logFile "$O/player.log" -out "$O" "$@" 7>&-; C=$?
rm -f "$O/.silent.conf"; grep -aE "Exception|error|DEV |PILOT|NLS |shader" "$O/player.log" | grep -avE "^\s+at " | awk '!s[$0]++' | cut -c1-300 | head -40; ls "$O"/*.png 2>/dev/null; echo "exit $C, log $O/player.log"; exit $C
