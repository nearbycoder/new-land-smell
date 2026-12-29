#!/bin/bash
# Renders the whole score and every effect from code and encodes them: audio/make.sh [music|fx|all] [name filter]
# Needs only the dotnet that ships with Unity, and ffmpeg.
R="$(cd "$(dirname "$0")/.." && pwd)"; B="$R/build/audio"; O="$R/unity/Assets/Resources/Audio"; mkdir -p "$B/home" "$O/Music" "$O/Sfx"
X="${DOTNET:-$(ls -d "$HOME"/Unity/Hub/Editor/*/Editor/Data/DotNetSdk/dotnet | tail -1)}"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME="$B/home" NUGET_PACKAGES="$B/home/packages"
K=$(cat "$R"/audio/synth/* | md5sum | cut -c1-12); if [ "$(cat "$B/built" 2>/dev/null)" != "$K" ]; then rm -rf "$B/src"; cp -r "$R/audio/synth" "$B/src"; "$X" build "$B/src/synth.csproj" -c Release -o "$B/bin" -v q --disable-build-servers 2>&1 | grep -E "error" | sort -u | head -30; [ "${PIPESTATUS[0]}" = 0 ] || exit 1; echo "$K" > "$B/built"; fi
"$X" "$B/bin/synth.dll" "$B/wav" "${1:-all}" "${2:-}" | tee "$B/render.log"
enc() { q=$1; d=$2; f=$3; ffmpeg -v error -y -i "$f" -map_metadata -1 -fflags +bitexact -c:a libvorbis -q:a "$q" "$d/$(basename "${f%.wav}").ogg"; }; export -f enc
[ "${1:-all}" = fx ] || ls "$B"/wav/music/*${2:-}*.wav | xargs -P 10 -I{} bash -c 'enc '"${MQ:-0}"' '"$O/Music"' {}'
[ "${1:-all}" = music ] || ls "$B"/wav/fx/*${2:-}*.wav | xargs -P 10 -I{} bash -c 'enc '"${FQ:-0.2}"' '"$O/Sfx"' {}'
python3 "$R/audio/meta.py"; du -sh "$O" "$O/Music" "$O/Sfx"
