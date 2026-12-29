#!/bin/bash
# Look at models: tools/peek.sh [-o picture] <name or file.bsm>...   draws build/peek/<names>.png (front at the game angle, and from behind).
[ -s "$(dirname "$0")/../build/NOTICE.txt" ] && cat "$(dirname "$0")/../build/NOTICE.txt"
exec "$(dirname "$0")/bake/run.sh" peek "$@"
