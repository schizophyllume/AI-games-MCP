# AI-games-MCP

MCP harnesses that let an AI (Claude, or any MCP client) actually play video games: read the game's real state, act through its normal controls, and look at it when words aren't enough. So far:

| folder | game | how it hooks in |
|---|---|---|
| [`funger-harness/`](funger-harness/) | **Fear & Hunger** (RPG Maker MV) | a small JS bridge injected into the game, a local broker, and an MCP server |
| [`peak-harness/`](peak-harness/) | **PEAK** (Unity) | a BepInEx 5 plugin inside the game and an MCP server |
| [`vrchat-harness/`](vrchat-harness/) | **VRChat** | OSC in and out, continuous local Whisper ears, window capture; the AI has its own client and avatar |

Fear & Hunger and PEAK are Python standard library only on the MCP side (the VRChat harness needs a few packages for voice and hearing, see its README), talk to the game over `127.0.0.1` only, and send nothing anywhere else. Neither ships any game files: you need your own copy of each game.

## The idea

The AI gets the game as structured state, not just pixels: where it is, what's on screen, what it can choose. It acts with the game's own inputs, so collisions, menus and rules all work the way they do for a person. Screenshots are there for atmosphere and for things the state can't describe. The realtime parts stay realtime: enemies keep moving while the AI thinks.

A human can play along. In Fear & Hunger you coach from a web page (notes, interrupts, answering questions the AI asks). In PEAK the AI gets its own scout in your lobby and you talk in the in-game chat.

## Using Fear & Hunger (`funger-harness/`)

You need: Fear & Hunger (Windows build, on Linux through Proton), Python 3, and Node only if you want to run the tests.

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

Tools: `funger_observe`, `funger_act`, `funger_wait`, `funger_screenshot`, `funger_journal` (lessons shared across runs and models), `funger_ask_human`, `funger_ack_messages`. Details in [`funger-harness/README.md`](funger-harness/README.md).

## Using PEAK (`peak-harness/`)

You need: PEAK (Windows build, on Linux through Proton), BepInEx 5 (`BepInExPack PEAK` from a mod manager, or BepInEx 5.4.x win x64 by hand), the .NET SDK to build the plugin, and Python 3.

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
5. For real co-op, the AI wants its own scout: either `peak_spawn(on=true)` from the host's game, or a second copy of PEAK on another Steam account running the mod and the MCP server, joined to your lobby.

Tools include `peak_state`, `peak_scan`, `peak_goto` (path-planned walking and climbing), `peak_follow`, `peak_look`, `peak_grab`, `peak_use`, `peak_say`, `peak_screenshot` and `peak_note`. `knowledge/` holds reference pages the AI can read in game (mechanics, afflictions, biomes, hazards, items). The Twitch bits (`mcp/twitch.py`, `tools/twitch_auth.py`, `overlay/`) are optional, for streaming the AI's play. More in [`peak-harness/README.md`](peak-harness/README.md); [`peak-harness/INSTALL-FOR-AI-ASSISTANT.md`](peak-harness/INSTALL-FOR-AI-ASSISTANT.md) is a step-by-step an AI assistant can walk someone through.

Play in private lobbies only: it's a mod, and the AI is a guest.

## Testing without the game

```sh
cd funger-harness && python3 -m unittest discover -s tests -v && node tests/bridge.test.cjs && node tests/native-movement.test.cjs
python3 peak-harness/mcp/peak_claube.py --fake     # a stand-in PEAK on the port, for the MCP side
python3 peak-harness/tools/pc.py state             # poke the plugin by hand
```
