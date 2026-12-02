#!/bin/bash
# Run the harness MCP for one body described by an env file (see mira.env).
#   bodies/body.sh bodies/mira.env start|stop|restart|status|log
# Uses a shared whisper-server on 127.0.0.1:8792 (Opi's opi-whisper unit); starts it if it's down.
set -eu
here=$(cd "$(dirname "$0")" && pwd); H=$(dirname "$here")
. "$1"; cmd=${2:-status}
unit="vrc-body-$BODY_NAME"
export XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus
W=${WHISPER_DIR:-/home/skizy/Documents/nerdProjects/opi-ears/whisper.cpp}
XA=$(ls /run/user/1000/xauth_* 2>/dev/null | head -1)
OSCD="$BODY_HOME/pfx/drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat/OSC"
start() {
  systemctl --user is-active -q opi-whisper || systemd-run --user --unit=opi-whisper --collect \
    $W/build/bin/whisper-server -m $W/models/ggml-large-v3-turbo-q8_0.bin --host 127.0.0.1 --port 8792 -t 4 -nt --suppress-nst >/dev/null
  [ -n "${BODY_TTS_VOICE:-}" ] && { systemctl --user is-active -q opi-kokoro || systemd-run --user --unit=opi-kokoro --collect \
    ${KOKORO_PYTHON:-/home/skizy/Documents/nerdProjects/opi-ears/kokoro-env/bin/python} "$here/kokoro_server.py" >/dev/null; }
  systemctl --user is-active -q "$unit" && { echo "$unit already running"; return; }
  systemd-run --user --unit="$unit" --collect --working-directory="$H" \
    --setenv=DISPLAY=:0 --setenv=XAUTHORITY="$XA" --setenv=XDG_RUNTIME_DIR=/run/user/1000 \
    --setenv=WAYLAND_DISPLAY=wayland-1 --setenv=DBUS_SESSION_BUS_ADDRESS="$DBUS_SESSION_BUS_ADDRESS" \
    "$H/.venv/bin/python" harness/vrc.py --port "$BODY_MCP_PORT" --osc-port "$BODY_OSC" --profile "$BODY_PROFILE" \
      --osc-dir "$OSCD" --voice-model "$BODY_VOICE" --hotwords "$BODY_HOTWORDS" \
      --device-prefix "$BODY_DEVICES" --setup-devices \
      --route-guard "$here/route_guard.py" \
      --route-guard-args "--wine-prefix $BODY_HOME/pfx --profile $BODY_PROFILE --device-prefix $BODY_DEVICES" \
      --whisper-url http://127.0.0.1:8792 \
      ${BODY_TTS_VOICE:+--tts-url http://127.0.0.1:8794/tts --tts-voice $BODY_TTS_VOICE} \
      --read-chat --tessdata /home/skizy/.hermes/profiles/opi/tools/tessdata \
      --hands --window-title "$BODY_TITLE" --ydotool-socket /run/user/1000/.ydotool_socket >/dev/null
  sleep 3; status
}
status() {
  echo "$unit: $(systemctl --user is-active "$unit")  (MCP http://127.0.0.1:$BODY_MCP_PORT/mcp)"
  journalctl --user -u "$unit" -n 3 --no-pager -o cat
}
case "$cmd" in
  start) start;;
  stop) systemctl --user stop "$unit"; echo stopped;;
  restart) systemctl --user stop "$unit" || true; sleep 1; start;;
  status) status;;
  log) journalctl --user -u "$unit" -n 40 --no-pager -o cat;;
  *) echo "usage: $0 <body.env> start|stop|restart|status|log";;
esac
