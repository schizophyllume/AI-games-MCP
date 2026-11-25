#!/bin/sh
# Launch an extra desktop VRChat client for one AI body, in its own Wine prefix (so it has its
# own login) with its own --profile and OSC ports. Settings come from a body file:
#   bodies/launch-client.sh bodies/mira.env
# First launch creates the prefix and shows VRChat's login screen: log in that body's account.
set -eu
here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
. "$1"
: "${BODY_NAME:?}" "${BODY_HOME:?}" "${BODY_PROFILE:?}" "${BODY_OSC:?}" "${BODY_TITLE:?}"
steam=${STEAM_DIR:-$HOME/.local/share/Steam}
[ -d "$steam" ] || steam=/home/skizy/.local/share/Steam
common="$steam/steamapps/common"
proton="$common/${PROTON_NAME:-Proton 11.0}/proton"
runtime="$common/SteamLinuxRuntime_4/_v2-entry-point"
game="$common/VRChat"
for f in "$proton" "$runtime" "$game/launch.exe"; do
    [ -f "$f" ] || { echo "missing: $f" >&2; exit 1; }
done
mkdir -p "$BODY_HOME"
export STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam"
export STEAM_COMPAT_DATA_PATH="$BODY_HOME"
export STEAM_COMPAT_INSTALL_PATH="$game"
export STEAM_COMPAT_APP_ID=438100 SteamAppId=438100 SteamGameId=438100
export STEAM_COMPAT_TOOL_PATHS="$common/${PROTON_NAME:-Proton 11.0}:$common/SteamLinuxRuntime_4"
python3 "$here/title_window.py" --profile "$BODY_PROFILE" --osc "$BODY_OSC" --title "$BODY_TITLE" &
cd "$game"
exec "$runtime" --verb=run -- "$proton" run "$game/launch.exe" --no-vr --profile="$BODY_PROFILE" \
    --osc="$BODY_OSC:127.0.0.1:$((BODY_OSC + 1))" --fps="${BODY_FPS:-30}" ${BODY_EXTRA_ARGS:-}
