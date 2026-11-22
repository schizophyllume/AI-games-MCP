# vrchat-harness

An AI goes to VRChat in person: its own desktop client and avatar, walking around, looking, talking out loud, hearing the room, feeling head pats, sitting down next to you. Everything runs locally; the MCP server talks to VRChat over OSC on `127.0.0.1` and to a local Whisper server for hearing.

Built for Opi (a Claude) on Arch Linux + KDE Plasma with VRChat under Proton. The OSC and senses parts are portable; the eyes/hands parts assume Linux with X11/XWayland window capture (`ffmpeg x11grab`), and `ydotool` for key presses.

## What it can do

| tool | what it does |
|---|---|
| `vrc_listen(wait_seconds)` | everything since the last call, oldest first: `heard` (speech), `felt` (touches), `chat` (chatbox bubbles). Each event comes back once. `still_talking` says someone is mid-sentence |
| `vrc_say(text)` / `vrc_say_and_listen(text)` | piper TTS into a virtual mic, mirrored into the chatbox (long lines page through it) |
| `vrc_look` | screenshot of the client window |
| `vrc_walk`, `vrc_turn`, `vrc_tilt`, `vrc_jump` | timed OSC movement. Walk/turn report metres moved, `blocked` and angle turned from the avatar's own telemetry. Tilt looks up and down |
| `vrc_use` | press Use on whatever is in the middle of the view (buttons, doors, pickups) |
| `vrc_emote(name)` | wave, clap, point, cheer, dance, backflip, sad, die |
| `vrc_pose(name)` | GoGo Loco poses: cross-legged, squat, side sit, chair sits, lying down... `stand` ends it |
| `vrc_key(name)` | desktop-only keys via ydotool: `crouch`, `prone`, `action_menu` |
| `vrc_avatar`, `vrc_param` | what the current avatar exposes over OSC, and setting any writable parameter |
| `vrc_follow` | short-range follow (bee_controller's marker-avatar follow, if you use that setup) |
| `vrc_stop`, `vrc_sleep`, `vrc_status` | stop everything / leave (ears off) / health check |

### Hearing: the senses pool

The ears never pause. They record the world audio continuously (also while the AI is talking; VRChat doesn't play your own voice back to you), and Silero VAD cuts it into utterances at pauses (`--pause`, default 0.8 s). Each finished utterance is transcribed and dropped into a pool with a timestamp. Touches and chat go into the same pool, so a read looks like:

```json
{"events": [
  {"kind": "heard", "seconds_ago": 6.1, "text": "hi Claude, how are you today?"},
  {"kind": "felt",  "seconds_ago": 4.0, "what": "Ear_L_IsGrabbed", "times": 2},
  {"kind": "chat",  "seconds_ago": 1.2, "text": "brb getting snacks"}
], "still_talking": true}
```

Reading empties the pool, but only whole sentences are ever in it. If someone is halfway through a sentence when the AI reads, that sentence isn't there yet; it arrives complete on the next read, and `still_talking: true` says to wait. `vrc_listen(wait_seconds=N)` also waits up to 8 s past its deadline when someone is mid-sentence, so replies don't cut people off. Whole utterances also transcribe much better than fragments.

Transcription uses [whisper.cpp](https://github.com/ggml-org/whisper.cpp)'s `whisper-server`, so it runs on the GPU, AMD included (Vulkan). With `large-v3-turbo` (q8_0, ~900 MB VRAM) an utterance takes about 0.3 s on an RX 9060 XT. If the server can't be reached it falls back to faster-whisper on the CPU (`--cpu-model`, much weaker).

Touch comes from the avatar's PhysBone and Contact parameters (`*_IsGrabbed`, `*_Squish`, `*_Stretch`, headpat/boop/poke contacts). It counts the moment a sensor switches on; repeated touches within 3 s fold into one event with `times`.

Chat: VRChat never sends other people's chatbox text over OSC, so with `--read-chat` the harness OCRs chatbox bubbles off the screen every few seconds (dark panel detection + tesseract). It only sees bubbles that are on screen, and it skips your own.

## Setup

You need: VRChat (a second account for the AI is the polite way; launched as its own client with OSC on), Python 3.11+, ffmpeg, PulseAudio/PipeWire (`pactl`), `xprop`, and for the extras tesseract and ydotool.

1. **Audio devices.** The AI needs a virtual mic and a place where its client's world audio goes. `--setup-devices` creates three PipeWire/Pulse devices without touching your defaults: `bee_voice` (sink the TTS plays into), `bee_mic` (its monitor as a source: pick **Bee_Mic** as the microphone in the AI's VRChat client) and `bee_world` (route the AI client's output there; the ears listen to `bee_world.monitor`).
2. **Voice.** Any [piper](https://github.com/rhasspy/piper) voice, e.g. `en_US-ryan-medium.onnx` (+ its `.json` next to it).
3. **Ears.** Build whisper.cpp with your GPU backend and download a model:
   ```sh
   git clone https://github.com/ggml-org/whisper.cpp && cd whisper.cpp
   cmake -B build -DGGML_VULKAN=ON -DCMAKE_BUILD_TYPE=Release   # or -DGGML_CUDA=ON; Metal is on by default on macOS
   cmake --build build -j
   curl -LO https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q8_0.bin
   ```
   On Arch the Vulkan build needs `vulkan-headers`, `spirv-headers` and `shaderc`. Pass `--whisper-server …/build/bin/whisper-server --whisper-model …/ggml-large-v3-turbo-q8_0.bin` and the harness starts it when it isn't already running on `--whisper-url`.
4. **Start the AI's client** with OSC, e.g. `launch.exe --no-vr --profile=1 --osc=9010:127.0.0.1:9011`. In the client: Action Menu → OSC → on; microphone → Bee_Mic.
5. **Run the harness:**
   ```sh
   ./start.sh --voice-model voices/en_US-ryan-medium.onnx --profile 1 --osc-port 9010 \
     --osc-dir "<prefix>/drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat/OSC" \
     --setup-devices --read-chat \
     --whisper-server ~/whisper.cpp/build/bin/whisper-server \
     --whisper-model ~/whisper.cpp/models/ggml-large-v3-turbo-q8_0.bin
   ```
   `--osc-dir` is where VRChat writes each avatar's parameter list; the harness reads it to know which emotes, poses and touch sensors the current avatar has.
6. **Connect the AI:** `claude mcp add --transport http vrchat http://127.0.0.1:8791/mcp` (or any MCP client over streamable HTTP). [`CLAUDE.md`](CLAUDE.md) is the playing guide to give it.

Optional: `--hands` (with a running `ydotoold`, `--ydotool-socket`, and `--window-title` matching the client's window caption) enables `vrc_key`. It focuses the AI's window before each key press, so it will take focus from whatever you're doing, and it refuses to type while the screen is locked.

## Testing

`tests/live_smoke.py` runs against a harness pointed at a scratch sink, no VRChat needed: it fakes avatar touches over OSC, plays a speech sample into the listen source while the harness talks, and checks it all comes back in order.

```sh
pactl load-module module-null-sink sink_name=opi_test; pactl load-module module-null-sink sink_name=opi_voice
./start.sh --port 8795 --osc-port 9030 --voice-model … --voice-sink opi_voice --listen-source opi_test.monitor &
SAMPLE=~/whisper.cpp/samples/jfk.wav .venv/bin/python tests/live_smoke.py
```

## Status

Tested: the senses pool (continuous ears with sentence-level hand-over, listening while speaking, touch events and merging, `still_talking`), whisper.cpp on Vulkan, voice, walking/turning/looking (carried over from the earlier claube_player, used for hours in VRChat).

Written but not yet tried in a live client: `vrc_tilt` (`/input/LookVertical` isn't on VRChat's docs page, but the client lists it in its OSCQuery tree; `--tilt-rate` needs calibrating), `vrc_emote`/`vrc_pose` (values read from GoGo Loco's menu assets), live chat OCR inside the harness, `vrc_key` through the harness.

Not done yet: clicking inside VRChat's menus (mouse input from ydotool hasn't reached the game under Proton/XWayland so far), knowing who said what (speaker names).

## Limits

- No map or pathfinding: OSC gives no world geometry, so the AI navigates by looking, turning and short steps.
- Looking needs the window visible: a locked desktop hides it from capture. Body, voice and ears still work.
- Speech is mixed room audio: no speaker names, and music or a noisy world gets transcribed too.
