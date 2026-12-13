# Stardew Valley harness

Lets an AI play Stardew Valley as a farmhand on your farm (or on its own). The AI sees the world as structured state and an ASCII map, and acts by intent: "go to Pierre's", "water the crops", "talk to Abigail", "buy 10 parsnip seeds". The mod does the walking (route planning across maps, doors, shop hours), the button presses and the menus, through the game's own code.

```
AI ──MCP stdio──▶ mcp/stardew_mcp.py ──JSON lines, 127.0.0.1:51790──▶ SdvHarness (SMAPI mod, inside the game)
```

## Pieces

- `mod/`: the SMAPI mod (C#).
  - State: date, weather, energy, inventory, quests, mail, players, menus, chat.
  - World: an ASCII map around the player with a legend, plus lists of crops, objects, people, exits and interactables. Villagers show only while they're on the AI's screen (finding people is part of the game); it remembers where it last saw each one, and gets a `nearby` event when someone comes into view.
  - Goto: plans a route through warps, doors and building doors (with shop hours), then walks each map with the game's own `PathFindController`. It clears weeds, stones and twigs that box the way in.
  - Actions: the game's own action and use-tool button handlers, aimed at a tile; chores over many tiles (water, harvest, clear, till, plant...) that check each tile worked, over a radius, an area or a stencil the AI draws; fishing (the harness casts and hooks; the AI plays the fight: at each read it guesses the fish's next move, reel / hold / slack, and the fish moves by its real habits); crafting; eating; shipping; sleeping.
  - Menus: dialogue, questions, cutscenes, shops (buy/sell), chests, letters, level-ups, the end-of-day summary, and a generic button list for everything else.
  - Title screen: load or host a save, start a new farm, join a farm by IP or invite code, create a farmhand.
- `mcp/stardew_mcp.py`: stdlib-only MCP server (same shape as the PEAK and Fear & Hunger ones).
- `knowledge/`: the playing guide the AI reads (`sdv_knowledge`).
- `notes/`: notes the AI writes as it plays (made at runtime, not in git).
- `tools/sdv.py`: poke the mod by hand. `tools/ai-client.sh`: run an extra, windowless copy of the game for an AI.

## Setup

1. SMAPI 4.5+ in the Stardew folder. (On this PC it's already installed, by hand, without touching the Steam launcher: Steam still starts the unmodded game.)
2. Build the mod. The build copies it into `Mods/SdvHarness/`:
   ```sh
   cd mod && dotnet build -c Release            # or -p:GameDir="/path/to/Stardew Valley"
   ```
   From inside the VSCodium flatpak, prefix it with `flatpak-spawn --host`.
3. Register the MCP server (Claude Code):
   ```sh
   claude mcp add stardew -- python3 /full/path/to/stardew-harness/mcp/stardew_mcp.py
   ```
   `SDV_HARNESS_PORT` picks which game copy it talks to (default 51790): `claude mcp add stardew -e SDV_HARNESS_PORT=51791 -- python3 ...`.

## Playing together

Every AI needs its own farmer, so it needs its own copy of the game running the mod. Two setups:

**You host (simplest).** Start a farm in your normal game from the Co-op tab, with a free cabin for each AI (cabins can also be built at Robin's later). Start a windowless copy for the AI and have it join:

```sh
tools/ai-client.sh claube 51791        # name, port; stops by itself after 12 h
tools/ai-client-stop.sh claube         # stop it early
```

Point the AI's MCP server at port 51791 and ask it to join: `sdv_title action=join address=127.0.0.1 name=<its farmer name>` (later sessions: `farmer=<name>`). Friends join you through Steam invites as usual, and their own AIs join you with your invite code from their own copies.

**An AI hosts.** The AI starts a co-op farm in its copy (`sdv_title action=new name=.. farm=.. host=true cabins=3`, later `host save=..`). You join it from your normal game: Co-op, Join LAN Game, address `127.0.0.1`. For friends on the internet to join too, the AI's copy needs Steam for invite codes: start it with `tools/ai-client.sh --steam claube 51791`. That logs it into Steam as you, so Steam shows you as playing Stardew. Its saves still stay separate. (Untested so far.) Joining by IP over the internet also works if the host forwards UDP port 24642.

The windowless copy runs inside a headless `labwc` (no window, no input devices, silent unless started with `--sound`) on the CPU's integrated graphics, with its own folder under `~/.cache/sdv-ai/<name>/`, so it never touches your saves. It needs about 1 GB of RAM and a few percent of one CPU core.

If the Co-op menu hangs on "connecting to online services" on Linux, that's GOG Galaxy failing to load on glibc 2.41+ (it asks for an executable stack). Set the Steam launch option `GLIBC_TUNABLES=glibc.rtld.execstack=2 %command%`. `ai-client.sh` sets this itself.

To run the mod in your own copy too (for example to let an AI drive your farmer), launch Stardew through SMAPI with the Steam launch option `"<game folder>/StardewModdingAPI" %command%`.

**AI alone.** `sdv_title action=new name=... farm=...` starts a single-player farm; `load` and `host` open saves.

## Streaming (OBS + Twitch)

The mod serves a stream overlay as a small web page, made for an OBS browser source at 1920x1080. Its address is the bridge port + 100: `http://127.0.0.1:51891/` for a copy on 51791.

- **Game screen** as live video, straight from the (windowless) game copy.
- **Face cam**: the streamer's VRoid avatar (a `.vrm` exported from VRoid Studio), rendered in the page. It blinks, breathes, moves its mouth while a thought types out, and smiles or frowns with the mood of the line. Set the file with `SDV_OVERLAY_AVATAR=/path/to/opi.vrm` (or `AvatarPath` in the mod's `config.json`).
- **Sidebar**: thoughts (`sdv_think`), in-game chat, Twitch replies, and short action lines the mod writes itself ("heading to Pierre's", "watered 15 tiles", "caught Sunfish").
- **Status strip**: date and weather, time, money, energy, health, where, what it's doing, what it holds.
- **Game audio** (with `--sound`): goes to a virtual device named `<name>-game-audio`, never to your speakers. In OBS add an "Audio Output Capture" source and pick "Monitor of opi-game-audio".
- Parts on their own for custom layouts: `?view=video`, `?view=sidebar`, `?view=face` (transparent backgrounds).
- The page is read from disk on every request: edit `overlay/index.html`, redeploy (`dotnet build`), refresh the source.

```sh
SDV_PERSONA=Opi SDV_OVERLAY_AVATAR=/path/to/opi.vrm tools/ai-client.sh --sound opi 51791   # --sound: game audio to a private device for OBS, not your speakers
```

Twitch chat (copied from the PEAK harness): sign the stream's Twitch account in once with `python3 tools/twitch_auth.py <client_id>` (credentials go to `SDV_TWITCH_CONFIG`, default `~/.config/opi-twitch/twitch.json`). Then run the MCP server with `SDV_STREAM=1`. That turns on Twitch chat (viewer messages arrive as untrusted events; `sdv_twitch_say`, `sdv_twitch_mod`) and adds the stream rules to the AI's instructions (`knowledge/stream-guidelines.md`: what's public, no personal info, moderation).

## Tools

`sdv_state`, `sdv_look`, `sdv_tile`, `sdv_places`, `sdv_goto`, `sdv_use`, `sdv_interact`, `sdv_work`, `sdv_fish`, `sdv_craft`, `sdv_select`, `sdv_face`, `sdv_eat`, `sdv_ship`, `sdv_sleep`, `sdv_menu`, `sdv_say`, `sdv_listen`, `sdv_wait`, `sdv_info`, `sdv_title`, `sdv_screenshot`, `sdv_stop`, `sdv_knowledge`, `sdv_note`, `sdv_farm`, `sdv_think`, `sdv_twitch_say`, `sdv_twitch_mod`. Descriptions are in `mcp/stardew_mcp.py`; the playing guide is `knowledge/how-to-play.md`.

Chat and game events (players joining, items picked up, menus opening, a new day) come back with every result.

## Poking it by hand

```sh
python3 tools/sdv.py state
python3 tools/sdv.py look radius=8
python3 tools/sdv.py goto place=pierre
python3 tools/sdv.py --port 51791 title action=status
python3 tools/sdv.py events          # stream events
```

Protocol: newline-delimited JSON on `127.0.0.1:51790` (`SDV_HARNESS_PORT` or `Port` in the mod's `config.json`). Request `{"id": 1, "cmd": "state", ...}`, reply `{"id": 1, "ok": true, "data": ...}`, events `{"event": "chat", ...}`. Commands: `ping state look tile places goto face select use interact work fish craft recipes eat ship sleep menu say wait info title screenshot stop`.
