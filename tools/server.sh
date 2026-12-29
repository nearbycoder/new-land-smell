#!/bin/bash
# The picture server: one editor on the main project that stays open and answers tools/shot.sh in seconds.    tools/server.sh start|stop|status
R="$(cd "$(dirname "$0")/.." && pwd)"; Q="$R/build/req"; L="$R/build/logs/server.log"; P="$Q/pid"; mkdir -p "$Q" "$R/build/logs"
alive() { [ -f "$P" ] && kill -0 "$(cat "$P")" 2>/dev/null; }
case "${1:-status}" in
  start) alive && { echo "server runs already"; exit 0; }; rm -f "$Q"/*.done "$R/unity/Temp/UnityLockfile"
    UNITY_BURST_DISABLE_COMPILATION=1 NLS_ROOT="$R" NLS_SERVER=1 NLS_REQ="$Q" NOQUIT=1 LOG="$L" EDITORS="${EDITORS:-4}" setsid nohup "$R/tools/unity.sh" ShotServer.Run > "$R/build/logs/server.out" 2>&1 & echo $! > "$P"; echo "server starting";;
  stop) alive && kill -- -"$(cat "$P")" 2>/dev/null; rm -f "$P"; echo stopped;;
  *) alive && echo "server runs, $(ls "$Q"/*.req 2>/dev/null | wc -l) waiting" || { echo "server is not running"; exit 1; };;
esac
