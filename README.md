# AI-games-MCP

This is my repository for harnesses that allow AIs to play video games on your computer, through Codex or Claude Code, using an MCP server. So far I have done Fear and Hunger, Peak, VRChat, and Stardew Valley. 

These harnesses translate game state into legible text for language models. This allows them to interact with the game through tool calls and written descriptions, rather than relying on computer use and screenshots

## Games and how they work
|---|---|---|
| [`funger-harness/`](funger-harness/) | **Fear & Hunger** | a small JS bridge injected into the game, a local broker, and an MCP server |
| [`peak-harness/`](peak-harness/) | **PEAK** | a BepInEx 5 plugin inside the game and an MCP server |
| [`vrchat-harness/`](vrchat-harness/) | **VRChat** | OSC in and out, continuous local Whisper ears, window capture; the AI has its own client and avatar |
| [`stardew-harness/`](stardew-harness/) | **Stardew Valley** | a SMAPI mod inside the game and an MCP server. the AI joins your farm as a farmhand from its own windowless copy |

Fear & Hunger and PEAK are Python standard library only on the MCP side (the VRChat harness needs a few packages for voice and hearing, see its README), talk to the game over `127.0.0.1` only, and send nothing anywhere else. Neither ships any game files: you need your own copy of each game.

## Fear & Hunger (`funger-harness/`)

Requirements: Fear & Hunger installed through Steam, Python 3, and Node (optional, for tests)

1. Copy the game folder somewhere you don't mind modifying (the harness edits `www/index.html`; it backs it up and `uninstall` restores it).
2. Install the bridge into that copy:
   ```sh
   cd funger-harness
   python3 harness/funger.py install --game '/path/to/your/Fear & Hunger'
   ```
3. Register the MCP server with your client. For Claude Code:
   ```sh
   claude mcp add funger -- python3 /full/path/to/funger-harness/harness/funger.py mcp
   ```
   The MCP server starts the local broker itself.
4. Launch the copied game (`python3 harness/funger.py launch` does it through Steam Proton on Linux; on Windows just run its `Game.exe`).
5. Ask the AI to play. [`funger-harness/CLAUDE.md`](funger-harness/CLAUDE.md) is the playing guide to give it (Claude Code reads it automatically when started in that folder).
6. To coach: `python3 harness/funger.py coach` opens the coach page.

| tool | what it does |
|---|---|
| `funger_observe` | reads the party, inventory, dialogue and history, the options on screen, battle targets and the nearby map |
| `funger_act` | does one thing in the game: walk a batch of tiles, examine what you face, open the menu, pick an option by its label, fill in a name, advance dialogue up to the next choice, run from a fight, or wait some frames. Returns why it stopped and the new state |
| `funger_wait` | waits up to 30 s for the game state to change, without pressing anything |
| `funger_screenshot` | a picture of just the game canvas, for room layout and anything the text doesn't cover |
| `funger_journal` | lessons shared across runs, deaths, saves and models: search before a run or a new hazard, write down what was learned |
| `funger_ask_human` | asks the coach for a hint; pauses the game and posts the question on the coach page, and the answer is saved in the journal |
| `funger_ack_messages` | confirms the AI read the coach's notes (with an optional reply), which ends a coaching pause |

Details in [`funger-harness/README.md`](funger-harness/README.md).

## PEAK (`peak-harness/`)

requirements: PEAK installed through Steam, BepInEx 5 (`BepInExPack PEAK` from a mod manager, or BepInEx 5.4.x win x64 by hand), the .NET SDK to build the plugin, and Python 3.

1. Install BepInEx into PEAK. On Linux/Proton also set the launch option `WINEDLLOVERRIDES="winhttp=n,b" %command%`.
2. Build the plugin. It finds the game at `~/.local/share/Steam/steamapps/common/PEAK` by default and copies the dll into `BepInEx/plugins/` itself:
   ```sh
   cd peak-harness/plugin
   dotnet build -c Release                     # or: dotnet build -c Release -p:GameDir="/path/to/PEAK"
   ```
3. Register the MCP server:
   ```sh
   claude mcp add peak -- python3 /full/path/to/peak-harness/mcp/peak_claube.py
   ```
4. Start PEAK. In game: **Enter** opens the chat, **F8** hands your scout to the AI (and takes it back).
5. For real co-op, the AI wants its own scout: either `peak_spawn(on=true)` from the host's game for a simulated player, or a second copy of PEAK on another Steam account running the mod and the MCP server, joined to your lobby.

| tool | what it does |
|---|---|
| `peak_state` | everything about the run: my scout (position, stamina, afflictions, slots), other players, creatures, the map segment and next campfire, what I'm looking at, things to interact with nearby, and hazards ray scans can't see (urchins, thorns, poison clouds) |
| `peak_scan` | a depth grid of rays around where I face (distance and slope per cell), height above ground, and for the wall ahead: how high to a standable top, how steep, overhangs, and the stamina the climb needs. Judges walls, ledges and drops without a screenshot |
| `peak_screenshot` | what my scout sees right now |
| `peak_spawn` | on the host's game: spawns the AI's own scout next to the host and lets it drive it (respawns every level) |
| `peak_cosmetics` | lists every skin, hat, accessory, eyes, mouth and outfit by number, for the scout's look |
| `peak_control` | takes or gives back control of the local scout (F8 always takes it back) |
| `peak_move` | raw stick input for a few seconds; on a wall, forward climbs and right shimmies |
| `peak_look` | turns the camera: compass heading and pitch, a relative turn, or toward a point |
| `peak_goto` | autopilot to a point, an offset or a player: plans walking around obstacles and hazards plus climbs up walls it has the stamina for, waits at the foot of a wall until stamina is back, and says why if it can't (overhang, wall too high, stuck...) |
| `peak_follow` | follows a player in the background, climbing after them, until stopped |
| `peak_grab` | grabs the wall in front and keeps holding, or lets go |
| `peak_jump` | jumps (or lunges up a wall while sprinting on it) |
| `peak_interact` | presses or holds interact: pick up, open luggage, light the campfire |
| `peak_use` | uses the held item (eat, drink, use), primary or secondary |
| `peak_equip` | holds the item in a slot, the backpack, or nothing (needed to climb) |
| `peak_wear` | puts on the backpack I'm looking at |
| `peak_drop` | drops or throws the held item |
| `peak_reach` | holds a hand out to pull up a friend hanging below |
| `peak_stop` | cancels the autopilot and lets go of the controls (keeps holding a wall) |
| `peak_say` | says something in the in-game chat (bubble over the scout, and on the stream sidebar) |
| `peak_think` | a short thought on the stream overlay that viewers see and players don't |
| `peak_twitch_say` | posts in the Twitch chat |
| `peak_twitch_mod` | moderates the Twitch chat: delete, timeout, ban, unban, status. Every action is logged |
| `peak_listen` | unread chat and game events, optionally waiting for something new |
| `peak_knowledge` | reference pages (mechanics, afflictions, biomes, hazards, items) plus the AI's own notes; list, read or search |
| `peak_note` | writes a note under a topic (deaths, routes, things you told it), kept between sessions |

`knowledge/` holds reference pages the AI can read in game (mechanics, afflictions, biomes, hazards, items). The Twitch bits (`mcp/twitch.py`, `tools/twitch_auth.py`, `overlay/`) are optional, for streaming the AI's play. More in [`peak-harness/README.md`](peak-harness/README.md); [`peak-harness/INSTALL-FOR-AI-ASSISTANT.md`](peak-harness/INSTALL-FOR-AI-ASSISTANT.md) is a step-by-step an AI assistant can walk someone through.

## VRChat (`vrchat-harness/`)

The AI goes to VRChat in person: its own desktop client and avatar, walking, looking, talking out loud, hearing the room, feeling head pats and sitting down next to you. It talks to VRChat over OSC on `127.0.0.1` and to a local Whisper server for hearing. Built on Arch Linux with VRChat under Proton; the OSC and hearing parts are portable, the eyes and hands assume Linux with X11/XWayland window capture.

You need: VRChat (a second account for the AI is the polite way, as its own client with OSC on), Python 3.11+, ffmpeg, PipeWire or PulseAudio (`pactl`), `xprop`, a [piper](https://github.com/rhasspy/piper) voice, and [whisper.cpp](https://github.com/ggml-org/whisper.cpp) built for your GPU. tesseract (reading chat bubbles) and ydotool (body keys) are optional.

1. Start the AI's client with OSC, e.g. `launch.exe --no-vr --profile=1 --osc=9010:127.0.0.1:9011`, and pick **Bee_Mic** as its microphone.
2. Run the harness. `--setup-devices` makes the virtual mic and world-audio devices without touching your defaults:
   ```sh
   cd vrchat-harness
   ./start.sh --voice-model voices/en_US-ryan-medium.onnx --profile 1 --osc-port 9010 \
     --osc-dir "<prefix>/drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat/OSC" \
     --setup-devices --read-chat \
     --whisper-server ~/whisper.cpp/build/bin/whisper-server \
     --whisper-model ~/whisper.cpp/models/ggml-large-v3-turbo-q8_0.bin
   ```
3. Connect the AI (this one runs over HTTP): `claude mcp add --transport http vrchat http://127.0.0.1:8791/mcp`. [`vrchat-harness/CLAUDE.md`](vrchat-harness/CLAUDE.md) is its guide.

The ears never pause: they record the world audio all the time (also while the AI talks), cut it into whole sentences, transcribe them on the GPU, and drop them into one pool with touches and chat bubbles, so `vrc_listen` reads like a log of what happened.

| tool | what it does |
|---|---|
| `vrc_status` | health check: client window, OSC link, ears and transcriber, unread events, follow, and the current avatar |
| `vrc_listen` | everything heard (whole sentences), felt (touches like head pats and ear grabs) and read in chat since the last call, oldest first; can wait for something new, and waits a bit longer if someone is mid-sentence |
| `vrc_say` | speaks out loud in the AI's voice and shows the line in its chatbox; the ears keep listening meanwhile |
| `vrc_say_and_listen` | says a line, then waits for the reply: one call per exchange, including anything said while it was talking |
| `vrc_look` | a screenshot of the AI's view (chat bubbles in it also go to `vrc_listen`) |
| `vrc_walk` | walks for a few seconds (forward/strafe, optional run); reports metres moved, whether it bumped into something, and a look |
| `vrc_turn` | turns on the spot by some degrees, measured by the avatar itself |
| `vrc_tilt` | looks up or down |
| `vrc_use` | presses Use on whatever is in the middle of the view: buttons, doors, pickups, chairs |
| `vrc_emote` | wave, clap, point, cheer, dance, backflip, sad, die |
| `vrc_pose` | sits, lies down or stands up with GoGo Loco poses (cross-legged, chair sits, lying on the side...) |
| `vrc_key` | desktop body keys: crouch, prone, action menu (needs `--hands`; briefly focuses the AI's window) |
| `vrc_avatar` | what the current avatar supports: touch sensors, GoGo Loco, other settable parameters |
| `vrc_param` | sets one avatar parameter |
| `vrc_jump` | jumps once |
| `vrc_follow` | follows someone at short range (needs the bee_controller follow avatar setup) |
| `vrc_stop` | stops everything at once: speech, walking, turning, following |
| `vrc_sleep` | leaves for now: stops everything and turns the ears off |

There's no map or pathfinding (OSC gives no world geometry), so the AI gets around by looking, turning and short walks. Details, testing and what's still untested are in [`vrchat-harness/README.md`](vrchat-harness/README.md).

## Stardew Valley (`stardew-harness/`)

You need: Stardew Valley installed through Steam with SMAPI 4.5+, the .NET SDK to build the mod, and Python 3. For a headless AI on Linux, `labwc` and Xwayland (it runs the AI's copy of the game without a window).

1. Build the mod (it copies itself into `Mods/SdvHarness/`): `cd stardew-harness/mod && dotnet build -c Release`
2. Register the MCP server: `claude mcp add stardew -e SDV_HARNESS_PORT=51791 -- python3 /full/path/to/stardew-harness/mcp/stardew_mcp.py`
3. Host your farm for co-op as usual, start the AI's copy with `stardew-harness/tools/ai-client.sh claube 51791`, and ask the AI to join (`sdv_title action=join address=127.0.0.1 name=...`).

The AI moves by destination (`sdv_goto place=pierre`), does chores over many tiles (`sdv_work task=water`), talks, shops, fishes and sleeps through the game's own code, and chats with you in the game's chat. Villagers have to be found like a player would: it only sees the ones on its screen. Every result carries chat and game events (someone came near, a friend spent from the shared wallet, a new day...).

| tool | what it does |
|---|---|
| `sdv_state` | the day and me: date, time, weather, luck, energy, health, money, held item, inventory, skills, quests, mail, other players, any open menu, recent chat, and what I can craft right now |
| `sdv_look` | an ASCII map around me with a legend, plus lists of villagers on screen, players, monsters, animals, objects and machines, crops (ready, needing water, days left), clutter, shop counters (hours, open now?) and exits |
| `sdv_farm` | the whole farm at a glance: crops ready or dry, empty soil, machines ready, animals to pet, the shipping bin |
| `sdv_tile` | what's on one tile |
| `sdv_places` | the place names `sdv_goto` understands, and which shops are open now |
| `sdv_goto` | walks somewhere across maps: plans the route through doors and map edges, respects shop hours, clears weeds and stones in the way. Places, players, a location and tile, or a villager who's on screen |
| `sdv_use` | uses the held tool or item on a tile: hoe, axe, pickaxe, watering can, scythe, weapon, seeds, placing things |
| `sdv_interact` | the action button: talk, give a gift (only with `item=`; anything else held is put away first), harvest, pick up, open doors and chests, use counters, mailbox and machines, pet animals. Reads what villagers say to the end |
| `sdv_work` | one chore over many tiles, checking each one worked: water, harvest, forage, clear, mine, chop, till, plant, fertilize, collect, refill, fight. Over a radius, a list of tiles, an area, or a stencil (rows of `x` and `.`) for laying out fields |
| `sdv_craft` | crafts or cooks a known recipe, or lists them with what they need |
| `sdv_fish` | walks to water, casts and hooks a fish; then the AI plays the fight. At each read the AI guesses the fish's next move (reel, hold or slack); the fish moves by its real habits, and right guesses fill the catch meter |
| `sdv_buy` | walks to a shop, buys, and closes it; `keep=` leaves some money in a shared wallet |
| `sdv_drop` | drops an item on the ground, or trashes it |
| `sdv_select` | holds an item from the inventory |
| `sdv_face` | turns to a direction or tile |
| `sdv_eat` | eats or drinks something |
| `sdv_ship` | walks to the shipping bin and ships items |
| `sdv_sleep` | walks home to bed, sleeps, and waits for the night (in co-op, for everyone to be in bed) |
| `sdv_menu` | reads and works any open menu: dialogue, questions, shops, chests, letters, level-ups, the end-of-day summary, and buttons on anything else |
| `sdv_say` | says something in the game chat (or privately to one player) |
| `sdv_listen` | unread chat and game events, optionally waiting for something new |
| `sdv_wait` | lets game time pass; stops early on chat or a menu |
| `sdv_info` | looks up villagers (birthday, hearts, gift tastes, where I last saw them), items and crops |
| `sdv_title` | the title screen: load or host a save, join a farm by IP or invite code, start a new farm, design a new farmer's looks |
| `sdv_screenshot` | what the game window shows |
| `sdv_stop` | cancels walking or chores |
| `sdv_think` | a short thought on the stream overlay that viewers see and players don't |
| `sdv_twitch_say` | posts in the Twitch chat |
| `sdv_twitch_mod` | moderates the Twitch chat: delete, timeout, ban, unban, status |
| `sdv_knowledge` | the playing guide and stream rules, plus the AI's own notes; list, read or search |
| `sdv_note` | writes a note under a topic, kept between sessions |

Details in [`stardew-harness/README.md`](stardew-harness/README.md).

## Testing without the game

```sh
cd funger-harness && python3 -m unittest discover -s tests -v && node tests/bridge.test.cjs && node tests/native-movement.test.cjs
python3 peak-harness/mcp/peak_claube.py --fake     # a stand-in PEAK on the port, for the MCP side
python3 peak-harness/tools/pc.py state             # poke the plugin by hand
```
