#!/bin/sh
# Run an extra copy of Stardew Valley for an AI, with no window on your desktop.
#
#   tools/ai-client.sh [--steam] [--sound] <name> [port] [hours]
#
# The copy runs inside a headless labwc compositor (needs labwc and Xwayland), muted, with its own saves and
# config under ~/.cache/sdv-ai/<name>/. By default it also gets its own HOME, so it never touches Steam: it joins
# a farm by IP (sdv_title join address=127.0.0.1 for a farm hosted on this PC) or hosts one people join by IP.
#
# It's silent unless you add --sound. With --sound its music and sounds go to a virtual audio device of its own,
# "sdv-<name>" ("<name>-game-audio"), never to your speakers: capture that device's monitor in OBS for a stream.
#
# --steam keeps your real HOME so the copy logs into Steam as you (it shows you as playing Stardew and can hand out
# invite codes, so friends on the internet can join a farm the AI hosts). Its saves still stay separate.
#
# The mod listens on the given port (default 51791); point the MCP server at it with SDV_HARNESS_PORT.
# It stops after [hours] (default 12). tools/ai-client-stop.sh <name> stops it early.
set -eu
steam=0; sound=0
while [ "${1:-}" = "--steam" ] || [ "${1:-}" = "--sound" ]; do
  [ "$1" = "--steam" ] && steam=1
  [ "$1" = "--sound" ] && sound=1
  shift
done
name=${1:?usage: ai-client.sh <name> [port] [hours]}
port=${2:-51791}
hours=${3:-12}
GAME=${SDV_GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Stardew Valley}
MODS=${SDV_MODS_DIR:-$GAME/Mods}   # another mods folder, e.g. to test a new build while other copies keep running
BASE=${SDV_AI_HOME:-$HOME/.cache/sdv-ai}/$name
# .NET reports no config folder at all unless it already exists.
mkdir -p "$BASE/home/.config" "$BASE/home/.local/share" "$BASE/labwc"
cd "$GAME"
export WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 WLR_HEADLESS_OUTPUTS=1
if [ "$steam" = 1 ]; then
  # Real HOME (Steam finds its login there), separate saves; Stardew's own app id, not the folder's steam_appid.txt.
  export XDG_CONFIG_HOME="$BASE/home/.config" SteamAppId=413150 SteamGameId=413150
else
  export HOME="$BASE/home" XDG_CONFIG_HOME="$BASE/home/.config" XDG_DATA_HOME="$BASE/home/.local/share"
fi
# The GOG Galaxy layer (co-op sign-in, invite codes) asks for an executable stack, which glibc 2.41+ refuses to load
# (the Co-op menu then hangs on "connecting to online services"); this glibc switch allows it for the game only.
export GLIBC_TUNABLES="glibc.rtld.execstack=2${GLIBC_TUNABLES:+:$GLIBC_TUNABLES}"
export LD_LIBRARY_PATH="$GAME${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export SDV_HARNESS_PORT=$port SDV_AI_COPY=1
if [ "$sound" = 0 ]; then
  # The game plays sound through its own OpenAL Soft (straight to PipeWire), so SDL and Pulse settings alone don't mute it.
  export ALSOFT_DRIVERS=null SDL_AUDIODRIVER=dummy PULSE_SERVER=unix:/nonexistent
else
  # A private null sink for this copy; OpenAL goes through Pulse so PULSE_SINK can point it there.
  sink="sdv-$name"
  pactl list short sinks | grep -q "	$sink	" || pactl load-module module-null-sink sink_name="$sink" sink_properties=device.description="$name-game-audio" >/dev/null
  export ALSOFT_DRIVERS=pulse PULSE_SINK="$sink" SDL_AUDIODRIVER=dummy
  echo "game audio goes to the virtual device '$name-game-audio' (OBS: Audio Output Capture -> Monitor of $name-game-audio)"
fi
# Nobody watches this copy: draw 10 frames a second instead of 60 (the game itself still runs at full speed).
export SDV_HARNESS_FPS=${SDV_HARNESS_FPS:-10}
# SDV_HARNESS_DEBUG=1 (test only) passes through if set.
unset DISPLAY
secs=$((hours * 3600))
echo "starting '$name' (port $port, stops in ${hours}h); log: $BASE/run.log"
# SMAPI reads commands from stdin; /dev/null makes that loop spin a whole CPU core, so give it an idle pipe that never ends.
rm -f "$BASE/stdin"; mkfifo "$BASE/stdin"
# labwc starts the game and exits when the game does; the timeout stops both.
exec timeout --kill-after=15 "$secs" labwc -C "$BASE/labwc" -s "sh -c 'exec 3<>\"$BASE/stdin\"; SDL_VIDEODRIVER=x11 timeout $secs ./StardewModdingAPI --no-terminal --mods-path \"$MODS\" <&3; labwc --exit'" > "$BASE/run.log" 2>&1
