#!/bin/bash
# Models for Unity: tools/bake.sh [-f] [names]   build/models/*.bsm -> unity/Assets/Resources/Models/*.bytes (only what changed; -f or a name bakes anyway)
#                   tools/bake.sh --check [names]  reads the results back
exec nice -n 5 "$(dirname "$0")/bake/run.sh" bake "$@"
