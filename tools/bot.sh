#!/bin/bash
# The balance bot: tools/bot.sh [careful|sloppy|idle|all] [seed] [--verbose] [--minutes N]    plays the real rules from new game to credits and fails if the game would be dull or broken.
# Compiles straight with Roslyn (no project files, no restore), so it is quick and works offline.
[ -s "$(dirname "$0")/../build/NOTICE.txt" ] && cat "$(dirname "$0")/../build/NOTICE.txt"
R="$(cd "$(dirname "$0")/.." && pwd)"; D="$HOME/Unity/Hub/Editor/7000.0.0b2/Editor/Data/DotNetSdk"; X="$D/dotnet"; export DOTNET_CLI_HOME="/dev/shm/nls-bot/home" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_TieredPGO=1; mkdir -p "$DOTNET_CLI_HOME"
one() { echo "$1"; }; CSC=$(one "$D"/sdk/*/Roslyn/bincore/csc.dll); RT=$(one "$D"/packs/Microsoft.NETCore.App.Ref/*/ref/*/System.Runtime.dll); V=$(basename "$(one "$D"/shared/Microsoft.NETCore.App/*)")
O="${BOT_OUT:-/dev/shm/nls-bot/bin}"; mkdir -p "$O"; r=(); for f in "$(dirname "$RT")"/*.dll; do r+=("-r:$f"); done
if [ "${NOBUILD:-0}" != 1 ]; then "$X" "$CSC" -nologo -o+ -define:NLS_BOT -unsafe -langversion:latest -nowarn:CS0649,CS0169,CS0414,CS8632 -main:NLS.Bots.Program "${r[@]}" -out:"$O/nlsbot.dll" "$R/bot/Bot.cs" "$R"/unity/Assets/Core/*.cs > "$O/csc.log" 2>&1; C=$?; grep error "$O/csc.log" | sed "s#$R/##g" | sort -u | head -20; [ $C = 0 ] || exit 2; fi
printf '{"runtimeOptions":{"framework":{"name":"Microsoft.NETCore.App","version":"%s"},"configProperties":{"System.Globalization.Invariant":true,"System.GC.Concurrent":false,"System.Runtime.TieredPGO":true}}}' "$V" > "$O/nlsbot.runtimeconfig.json"
exec "$X" "$O/nlsbot.dll" "$@"
