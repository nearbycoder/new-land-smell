#!/bin/bash
# Bakes the surface maps: models/surf.sh [maps]   Compiles surf.blood in build/bs-surf, writes PNGs to unity/Assets/Resources/Tex.
R="$(cd "$(dirname "$0")/.." && pwd)"; D="$R/build/bs-surf/src/examples/studies/nlssurf"; T="$R/unity/Assets/Resources/Tex"; P="$(mktemp -d)"; trap 'rm -rf "$P"' EXIT
cp "$R/models/surf.blood" "$D/surf.blood"; (cd "$R/build/bs-surf" && ./scripts/bloodshot build nlssurf) || exit 1
[ $# -gt 0 ] || set -- pahoehoe aa basalt blacksand soil turf litter coralrock bark wood thatch weave noise waves caustics foam crack puff ember splash
printf '%s\n' "$@" | xargs -P 12 -I{} "$R/build/bs-surf/target/nlssurf" "$P" {} || exit 1
for f in "$P"/*.pam; do n="$(basename "$f" .pam)"; ffmpeg -nostdin -v error -y -i "$f" -pix_fmt rgba -update 1 "$P/$n.png" && mv "$P/$n.png" "$T/$n.png"; done
