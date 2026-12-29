#!/bin/bash
# The picture server: one editor on the main project that stays open and answers tools/shot.sh in seconds.    tools/server.sh start|stop|restart|status
R="$(cd "$(dirname "$0")/.." && pwd)"; Q="$R/build/req"; L="$R/build/logs/server.log"; P="$Q/pid"; mkdir -p "$Q" "$R/build/logs"
alive() { [ -f "$P" ] && kill -0 "$(cat "$P")" 2>/dev/null; }
case "${1:-status}" in
  start) alive && { echo "server runs already"; exit 0; }; rm -f "$Q"/*.done "$R/unity/Temp/UnityLockfile"
    PULSE_SERVER=unix:/nonexistent AUDIODRIVER=none UNITY_BURST_DISABLE_COMPILATION=1 NLS_ROOT="$R" NLS_SERVER=1 NLS_REQ="$Q" NOQUIT=1 LOG="$L" EDITORS="${EDITORS:-4}" setsid nohup "$R/tools/unity.sh" ShotServer.Run > "$R/build/logs/server.out" 2>&1 & echo $! > "$P"; echo "server starting";;
  stop) # gently first: the editor writes its library when it quits. Never delete Library/DataStore: it holds everything that was imported.
    for sig in TERM KILL; do p=$(pgrep -f "Editor/Unity -batchmode -projectPath $R/unity "); [ -n "$p" ] || break; kill -$sig $p 2>/dev/null; for i in $(seq 12); do pgrep -f "Editor/Unity -batchmode -projectPath $R/unity " >/dev/null || break; sleep 1; done; done
    alive && kill -- -"$(cat "$P")" 2>/dev/null; for q in $(pgrep -f "Unity.DataStore|UnityPackageManager|BuildService.Host|roll-forward|UnityShaderCompiler|AssetImportWorker|xvfb-run|Xvfb"); do [ "$(readlink /proc/$q/cwd)" = "$R/unity" ] || grep -aq "$R/unity" /proc/$q/cmdline 2>/dev/null && kill "$q" 2>/dev/null; done
    sleep 1; rm -f "$P" "$R"/unity/Temp/UnityLockfile; echo stopped;;
  restart) "$0" stop; "$0" start;;
  *) alive && echo "server runs, $(ls "$Q"/*.req 2>/dev/null | wc -l) waiting" || { echo "server is not running"; exit 1; };;
esac
