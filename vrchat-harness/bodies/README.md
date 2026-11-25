# Extra bodies

One harness = one VRChat client = one body. To give a second AI its own body (own login, own audio, own MCP):

1. Copy `mira.env`, change the name, Wine prefix folder, `--profile`, OSC port, MCP port, device prefix and voice.
   Every body needs different values for all of these.
2. `bodies/launch-client.sh bodies/<name>.env`: the first launch builds the prefix; log in that body's account,
   turn OSC on (action menu > Options > OSC > Enabled), and pick its avatar.
3. `bodies/body.sh bodies/<name>.env start`: creates `<prefix>_voice/_mic/_world`, starts the MCP on its port,
   and runs `route_guard.py`, which pins that one client's audio to its own devices (other clients untouched).
4. Point the AI at it: `hermes -p <profile> mcp add <server-name> --url http://127.0.0.1:<port>/mcp`.

Whisper (127.0.0.1:8792) is shared between bodies. Every extra client costs GPU; keep bot clients at low graphics.
