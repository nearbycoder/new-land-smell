#!/bin/bash
# Compile check without the editor: tools/check.sh   (Core, then Scripts and Editor against the engine's DLLs)
[ -s "$(dirname "$0")/../build/NOTICE.txt" ] && cat "$(dirname "$0")/../build/NOTICE.txt"
R="$(cd "$(dirname "$0")/.." && pwd)"; D="$HOME/Unity/Hub/Editor/7000.0.0b2/Editor/Data"; X="$D/DotNetSdk/dotnet"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME="$R/build/dotnet-home"
CSC=$(find "$D/DotNetSdk/sdk" -name csc.dll | head -1); O="$(mktemp -d "$R/build/chk.XXXX")"; trap 'rm -rf "$O"' EXIT
NS="$D/NetStandard/ref/2.1.0/netstandard.dll"; [ -f "$NS" ] || NS=$(find "$D" -path "*ref*" -name netstandard.dll | head -1)
RT=$(find "$D/DotNetSdk/packs/Microsoft.NETCore.App.Ref" -name System.Runtime.dll | head -1)
refs=(); if [ -n "$RT" ]; then for f in "$(dirname "$RT")"/*.dll; do refs+=("-r:$f"); done; else refs+=("-r:$NS"); fi
"$X" "$CSC" -nologo -t:library -unsafe -langversion:latest -nowarn:CS0649,CS0169,CS0414 "${refs[@]}" -out:"$O/NLS.Core.dll" "$R"/unity/Assets/Core/*.cs 2>&1 | grep -E "error|warning CS0(1|2)" | sed "s#$R/##" | sort -u | head -60
[ -f "$O/NLS.Core.dll" ] || { echo "Core does not compile"; [ "${1:-}" = all ] || exit 1; }
echo "Core ok"; LIB="${NLS_LIB:-$HOME/idle8/smoke/Library/ScriptAssemblies}"; [ -d "$R/unity/Library/ScriptAssemblies" ] && [ -f "$R/unity/Library/ScriptAssemblies/Unity.InputSystem.dll" ] && LIB="$R/unity/Library/ScriptAssemblies"
u=(); for f in "$D"/Managed/UnityEngine/*.dll "$LIB"/Unity.*.dll "$LIB"/UnityEngine.*.dll; do [ -f "$f" ] && u+=("-r:$f"); done
"$X" "$CSC" -nologo -t:library -unsafe -langversion:latest -nowarn:CS0649,CS0169,CS0414,CS1701,CS1702,CS0618 -define:UNITY_EDITOR,ENABLE_INPUT_SYSTEM,UNITY_7000 "${refs[@]}" "${u[@]}" -r:"$O/NLS.Core.dll" -out:"$O/Game.dll" $(find "$R/unity/Assets/Scripts" "$R/unity/Assets/Editor" -name "*.cs") 2>&1 | grep -E "error" | sed "s#$R/##" | sort -u | head -80
[ -f "$O/Game.dll" ] && echo "Scripts ok"
# The same as a browser build sees it: other branches of the code, no editor
"$X" "$CSC" -nologo -t:library -unsafe -langversion:latest -nowarn:CS0649,CS0169,CS0414,CS1701,CS1702,CS0618 -define:UNITY_WEBGL,ENABLE_INPUT_SYSTEM,UNITY_7000 "${refs[@]}" "${u[@]}" -r:"$O/NLS.Core.dll" -out:"$O/Web.dll" $(find "$R/unity/Assets/Scripts" -name "*.cs") 2>&1 | grep -E "error" | sed "s#$R/##" | sort -u | head -40
[ -f "$O/Web.dll" ] && echo "Scripts for the web ok"
