# Fear & Hunger companion harness

A local RPG Maker MV bridge that gives an AI readable observations, guarded actions, and game-only screenshots. Version 0.3 adds human coaching and native input movement with guard collision/pursuit regression coverage.

**Realtime is now the default.** Enemies keep moving while the agent thinks. Batched walking uses native directional input, preserving normal collision and contact triggers. F9 enables optional assisted timing, which pauses simulation at decisions and changes the realtime challenge.

## Start playing

The bridge is installed in **the copied game in this workspace**, and `.mcp.json` registers `funger` alongside `computer-use-linux`.

1. Restart/reconnect Claude Code’s MCP servers to discover the updated tools. The MCP process starts the local broker automatically if needed.
2. Launch the copied game. In this machine’s Flatpak workspace terminal:

   ```sh
   flatpak-spawn --host /usr/bin/python3 "$PWD/harness/funger.py" launch
   ```

   From a normal host terminal, use `python3 harness/funger.py launch`. This convenience launcher uses Steam Proton Experimental and the existing Fear & Hunger compatibility prefix. It launches this copy’s `Game.exe`.
3. Ask Claude to observe and play. [CLAUDE.md](CLAUDE.md) contains the agent’s playing instructions.

A running game must restart after a bridge update. Only one instrumented game instance should connect to the broker.

## MCP tools

| Tool | Purpose |
|---|---|
| `funger_ack_messages` | Acknowledge coaching notes and optionally reply; releases a coaching pause. |
| `funger_observe` | Read current state, available controls, and a context token. |
| `funger_act` | Perform one guarded action and return its result and updated state. |
| `funger_screenshot` | Return an image of only the game canvas without gameplay input; realtime continues. |
| `funger_wait` | Wait for an observation revision to change; return immediately if assisted timing is paused. |

Every gameplay action must include **`context` from the latest observation or action result**. The broker and game both reject outdated contexts. Queued keys also check the scene and controls at the moment the game consumes them. A successful screenshot does not invalidate the token. Gameplay attempts do; use the context in the returned state for the next action.

Use `interact` for an object in the overworld. It cannot become a battle attack if an encounter starts. Use `menu` to open the map menu. These semantic actions are preferable to the generic `press` fallback.

## Actions

All examples below need `"context":"<current token>"` unless noted otherwise.

| Action fields | Behavior |
|---|---|
| `{"type":"move","direction":8,"tiles":5}` | Move north up to five tiles. Directions: **2 south, 4 west, 6 east, 8 north**. Stops at obstacles, events, and transfers. |
| `{"type":"interact"}` | Examine/interact at the current tile or with the object being faced, through normal input logic. |
| `{"type":"menu"}` | Open the normal overworld menu. |
| `{"type":"choose","option":"Continue"}` | Match a unique active option by label or command symbol. Case-insensitive labels. |
| `{"type":"choose","window":"_listWindow","index":9}` | Select an enabled option by exact window ID and zero-based index. |
| `{"type":"name","text":"Claude"}` | Fill and confirm the active name editor, respecting its length limit. |
| `{"type":"advance"}` | Advance dialogue, stopping at choices, number/item input, a scene change, or 20 pauses. |
| `{"type":"flee"}` | Select the game’s **Run** skill through its skill category and target windows. Does not guarantee success. |
| `{"type":"flee","method":"escape"}` | Explicitly request the generic party-menu escape command instead. No automatic fallback between the two. |
| `{"type":"press","key":"cancel"}` | One guarded key pulse. On the overworld, cancel maps to the menu key. |
| `{"type":"wait","frames":120}` | Advance up to 120 simulation frames, stopping on a new scene/mode or decision. Range 1–600. Does not choose dialogue answers. |
| `{"type":"configure","pause_between_actions":false}` | Switch to realtime. Use `true` to restore assisted timing. No context required. |

`choose` also accepts `"shift":true`, holding Shift during confirmation for interactions such as lucky coins; ordinary item consumption still applies. Generic keys are `ok`, `cancel`, `up`, `down`, `left`, `right`, `pageup`, `pagedown`, and `shift`.

`expected_revision` is an optional stricter guard in addition to the required context token. Unlike context, revision can change for health, history, nearby movement, or timing status even when the available controls remain the same.

## Reading results

- `ready`: the scene has started and is not transitioning or fading.
- `decision_ready`: the game is at a usable decision, with active windows fully open or the player able to move.
- `timing.mode`: `assisted` or `realtime`.
- `timing.paused`: whether simulation is currently held for the next action.
- `context`: the token to copy into the next gameplay action.
- `result.reason`: completion, interruption, unavailable control, or stale-context explanation.

`action_complete` means the requested control flow has reached a decision point; inspect the state and history to determine the gameplay outcome. It does **not** mean a flee attempt succeeded, a target was defeated, or a save was written. `moved` counts completed tile movements. `input_consumed` describes synthetic key pulses; direct menu selections do not need a pulse.

Movement can return early during an event or transfer. If `decision_ready` is false, use `funger_wait` to observe the next state. If `timing.paused` is true, passive waiting will not advance the game: take an action or use `act` with `type: wait` to let simulation time pass. After a timeout, observe before retrying; partial effects may already have happened. The CLI exits with status 2 for a rejected/failed game action and still prints its JSON result.

The F9 timing toggle is session-local, as is the configure action. Restarting the installed bridge returns to realtime timing.

## Observations

The bridge reads party Body/Mind, statuses, inventory, current dialogue and help text, enabled menu choices, battle actor and appeared living body-part targets. It includes map ID/displayed name, coordinates, facing, nearby onscreen event sprites, and a seven-by-seven engine passability grid.

A rolling history retains 30 dialogue/battle messages, generic escape outcomes, and recognized coin-flip faces **after their animations finish**. It is not a persistent journal; the agent should keep compact session notes.

Nearby active events with an explicit `Save & Rest` choice receive a conditional save-opportunity hint. Save normally through game interactions; there is no arbitrary quick save. Load existing saves through Continue and an available slot, including after returning from the game-over screen.

## CLI

For CLI-only use, start a broker in another terminal:

```sh
python3 harness/funger.py serve
```

Then:

```sh
python3 harness/funger.py observe
python3 harness/funger.py act '{"type":"menu","context":"PASTE_CURRENT_CONTEXT"}'
python3 harness/funger.py screenshot --output .funger/view.png
python3 harness/funger.py wait --after 12 --timeout 20
python3 harness/funger.py act '{"type":"configure","pause_between_actions":false}'
```

For a script, preserve the latest response and copy its token explicitly:

```python
from harness.funger import call

state = call('/observe', {})['state']
result = call('/act', {
    'type': 'move', 'direction': 8, 'tiles': 5,
    'context': state['context'],
})
state = result['state']
```

## Practical limits

- Assisted timing changes the realtime challenge. It pauses simulation at decisions, not audio playback, and lets unfinished events/animations continue. Screenshot metadata includes timing state; the physical-window badge is not part of the canvas image.
- Nearby sprite filtering uses screen bounds, opacity, and sprite presence; it does not establish line of sight. Engine passability can reveal locally obscured collision. Unidentified objects still need visual interpretation.
- Save hints cover explicit `Save & Rest` choices, not every possible saving mechanism. Availability and danger remain conditional.
- Coin reporting recognizes `Coin Flip_Heads`, `Coin Flip_Tails`, and two-coin variants. It reports faces, not guessed success. Other animations still need screenshots.
- Custom menus may need guarded keys. The Run macro assumes this copy’s Run skill and normal actor/skill/target windows; unsupported flows return an error rather than silently choosing another escape mechanism.
- Bed/coin flows and a complete playthrough have not been verified live. The tests are regression coverage, not a claim that every game/plugin interaction is supported.

## Installation, removal, and transport

```sh
python3 harness/funger.py install --game './Fear & Hunger'
python3 harness/funger.py uninstall
```

Installation copies two scripts into `www/js/funger-harness/` and adds a marked block to `www/index.html`. Reinstall updates the bridge without rotating its token. The original HTML is backed up in `.funger/index.original.html`. Uninstall removes the block and those two scripts, preserving unrelated HTML edits. Remove the `funger` entry from `.mcp.json` if its tools are no longer wanted.

The broker binds only to `127.0.0.1:18451` and requires a generated local bearer token. The harness itself sends no game data to an external service; the MCP client receives tool results. Game assets, saves, credentials, and captures are excluded from source control.

## Validation

```sh
python3 -m unittest discover -s tests -v
node tests/bridge.test.cjs
node tests/native-movement.test.cjs
```

Regression tests cover action/context validation, single delivery, competing/disconnected instances, pause-aware waits, scene-race rejection, multi-tile movement with transient movement locks, menu aliases, option selection, name entry, dialogue choices, coin reveal timing, and the Run UI sequence.

See [PLAYTEST.md](PLAYTEST.md) for the original failures and subsequent live verification.

## Steering the agent

Open the coach page from this workspace’s Flatpak terminal:

```sh
flatpak-spawn --host /usr/bin/python3 "$PWD/harness/funger.py" coach
```

In a normal host terminal, use `python3 harness/funger.py coach`. Keep the terminal open if it started the broker. Reconnect the agent’s MCP server and restart the copied game after installing this update.

Write a note and click **Send message**. The checked interrupt option stops the current batch and pauses the simulation on the next successful game poll (normally about 200 ms). An already-started tile step can finish after resuming. Uncheck it to send a note without pausing. Notes persist in `.funger/messages.json`, and the page shows acknowledgement and any agent reply.

Every game tool response includes `steering.unread`. Further gameplay actions are rejected until the agent reads the notes and calls `funger_ack_messages` with `{"through":1,"reply":"I will try the other door."}` using the actual note ID. Newer notes remain unread. Screenshots and observations remain available during a coaching pause. This works for any agent using this MCP server; it cannot interrupt model reasoning or enforce acknowledgement when an agent bypasses the harness using desktop controls.

CLI alternatives, with the broker running:

```sh
python3 harness/funger.py tell "Stop repeating that route; check the left door."
python3 harness/funger.py tell --no-interrupt "Remember to look for a bed."
python3 harness/funger.py messages
```

The native tests load the copied RPG Maker source and entrance guard page, exercising wall/guard collision, both directions of contact, pursuit, keyboard parity, and coaching interruption. They use synthetic terrain and do not execute battles or alter saves. Full live encounter verification remains outstanding.

## Persistent learning and asking the human

All players (Claude, Sol, Astra, and others) share `.funger/learning.json`, independent of game saves and model sessions. Use the tools through the broker; do not edit the live file directly.

Before playing or retrying after death, call `funger_journal` with `{"operation":"search"}` for recent lessons, then search relevant terms such as `{"query":"wolves"}`. Search matches all query words. Record actionable discoveries with `{"operation":"write","author":"Sol","source":"observed","text":"What happened, what I tried, and what to change next time."}`. Mark untested explanations as `hypothesis`. Correct earlier notes by writing a new entry with `supersedes` set to the old ID. Superseded entries remain visible and labeled; memory is evidence and can be wrong. Avoid assuming a route is identical across randomized runs. Record deaths before loading again. Never claim an attack hit or a coin outcome succeeded unless the game showed that.

When stuck, uncertain about a dangerous mechanic, or repeating a failed plan, use `funger_ask_human` with `{"question":"Brief situation, what I tried, and a specific question. A hint is welcome."}`. The human has extensive game experience. The question appears on `/coach` and pauses the game; the tool returns an ID immediately. Read `steering.questions` or call the tool with `{"id":1}` to check for an answer. Wait for a reply without gameplay inputs or rapid polling. Silence is not an answer. After reading and adapting to the answer, use `{"id":1,"acknowledge":true}`; then observe again before acting. Ordinary note acknowledgement does not resolve a question. Human answers are automatically journaled with source `human`. Unanswered questions and unread answers survive broker restarts.

The coach page shows questions with answer boxes and a shared journal viewer. Answer drafts survive page polling. CLI equivalents:

```sh
python3 harness/funger.py journal '{"query":"wolves"}'
python3 harness/funger.py ask 'How should I avoid the entrance wolves?'
python3 harness/funger.py questions
python3 harness/funger.py answer 1 'Your advice here'
python3 harness/funger.py resolve 1
```

After updating from 0.3, restart the broker terminal (`Ctrl+C`, then `python3 harness/funger.py coach` or `serve`) and reconnect the MCP client to discover the two new tools. Refresh the coach page. The running game does not need restarting for these broker-only features.
