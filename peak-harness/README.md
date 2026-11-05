# Claube PEAK

Claube climbs PEAK as a co-op scout. Private lobbies only.

```
Claude ──MCP stdio──▶ mcp/peak_claube.py ──JSON lines, 127.0.0.1:51777──▶ ClaubePeak.dll (BepInEx, inside PEAK)
```

## Pieces

- `plugin/`: BepInEx 5 plugin.
  - Reads game state.
  - Drives the local scout by overwriting `CharacterInput` after `Sample()`, the same way the game's own `BotToCharacterTranslator` does.
  - Includes a goto/climb autopilot and an in-game text chat.
- `mcp/peak_claube.py`: stdlib-only MCP server (same shape as funger). It is registered in `~/.claude.json` as `claube-peak`.
- `knowledge/`: reference pages about PEAK (mechanics, afflictions, biomes, hazards, items from a live dump, how-i-play).
- `notes/`: notes the AI files by topic as it plays (journal, tips, deaths, routes...). Made at runtime, not included here.

## Setup

1. BepInEx 5.4.23.5 (win x64) is unpacked into the PEAK folder.
2. Steam → PEAK → Properties → Launch Options:
   `WINEDLLOVERRIDES="winhttp=n,b" %command%`
   Proton needs this to load BepInEx's `winhttp.dll`.
3. Build and deploy the plugin. The build copies the dll to `BepInEx/plugins/ClaubePeak/` automatically:
   `cd plugin && dotnet build -c Release`
   From inside the VSCodium flatpak, prefix the command with `flatpak-spawn --host`.

Config ends up in `BepInEx/config/marigold.peak.cfg`. It holds the port, the AI's chat name, and the toggle key.

## In game

- **Enter** opens the chat, Enter sends, Esc cancels. Game controls pause while you type.
- **F8** gives the local scout to Claube, or takes it back. While Claube is driving, a line in the top-left says so.
- Chat lines go to everyone in the lobby who runs the mod. Claube's lines are orange.

## Co-op

For co-op, Claube needs its own scout. Run a second copy of PEAK on another Steam account, with this mod and the MCP server on that machine, and join your lobby. That copy is the one Claube controls. Your copy only needs the mod for the chat.

## Protocol (for poking at it by hand)

```
printf '{"id":1,"cmd":"state"}\n' | nc -q1 127.0.0.1 51777
```

Commands: `ping state scan screenshot control say input look grab jump interact use drop equip goto stop`.
Events pushed to clients: `chat`, `control`.

`python3 mcp/peak_claube.py --fake` runs a stand-in game on the port, for testing the MCP side without PEAK.
