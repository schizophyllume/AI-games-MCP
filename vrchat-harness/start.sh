#!/bin/sh
# Start the VRChat harness MCP server with this folder's venv. All arguments go to harness/vrc.py
# (run `./start.sh --help` for the list). Example:
#   ./start.sh --voice-model voices/en_US-ryan-medium.onnx --profile 1 --osc-port 9010 \
#              --osc-dir "$HOME/.local/share/Steam/steamapps/compatdata/438100/pfx/drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat/OSC" \
#              --whisper-server ~/whisper.cpp/build/bin/whisper-server --whisper-model ~/whisper.cpp/models/ggml-large-v3-turbo-q8_0.bin
set -eu
cd "$(dirname "$0")"
[ -x .venv/bin/python ] || { python3 -m venv .venv && .venv/bin/pip install -q -r requirements.txt; }
exec .venv/bin/python harness/vrc.py "$@"
