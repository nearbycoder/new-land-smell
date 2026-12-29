#!/bin/bash
# Builds the mesh tool when its sources changed (one builder at a time) and runs it. A source that does not compile leaves the last good build in use.
R="$(cd "$(dirname "$0")/../.." && pwd)"; S="$R/tools/bake"; B="$R/build/bake-tool"; mkdir -p "$B/home"
D="${DOTNET:-$(ls -d "$HOME"/Unity/Hub/Editor/7000.0.0b2/Editor/Data/DotNetSdk/dotnet "$HOME"/Unity/Hub/Editor/*/Editor/Data/DotNetSdk/dotnet 2>/dev/null | head -1)}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_HOME="$B/home" DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 NUGET_PACKAGES="$B/home/packages"
K=$(cat "$S"/*.cs "$S"/*.csproj | sha1sum | cut -c1-12)
if [ ! -f "$B/$K/bake.dll" ]; then
  exec 8>"$B/lock"; flock 8
  if [ ! -f "$B/$K/bake.dll" ] && [ ! -f "$B/$K.bad" ]; then
    T="$B/src.$$"; mkdir -p "$T"; cp "$S"/*.cs "$S"/*.csproj "$T/"
    if "$D" build "$T/bake.csproj" -c Release -o "$T/out" -v q --disable-build-servers >"$B/build.log" 2>&1; then mv "$T/out" "$B/$K"; ln -sfn "$K" "$B/last"; else touch "$B/$K.bad"; fi; rm -rf "$T"
  fi
  flock -u 8; exec 8>&-
fi
[ -f "$B/$K/bake.dll" ] || { echo "the mesh tool does not compile (build/bake-tool/build.log), using the last good build" >&2; grep -m5 "error" "$B/build.log" >&2; K=last; }
exec "$D" "$B/$K/bake.dll" "$R" "$@"
