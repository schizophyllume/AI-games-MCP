#!/bin/sh
# Stop a copy started with ai-client.sh (or all of them with no name).
name=${1:-}
BASE=${SDV_AI_HOME:-$HOME/.cache/sdv-ai}
pattern="labwc -C $BASE/${name}"
pkill -f "$pattern" 2>/dev/null
sleep 2
# The game is labwc's child; make sure nothing outlived it.
for pid in $(pgrep -f "StardewModdingAPI --no-terminal"); do
  if tr '\0' '\n' < /proc/$pid/environ 2>/dev/null | grep -qE "^(HOME|XDG_CONFIG_HOME)=$BASE/${name}"; then kill "$pid"; fi
done
pgrep -fa "labwc -C $BASE" || echo "no AI copies running"
