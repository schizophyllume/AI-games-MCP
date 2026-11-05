# Playing Fear & Hunger here

Use `funger_observe`, `funger_act`, `funger_screenshot`, and `funger_wait`. The game-only screenshot tool is the first choice for visual context. `computer-use-linux` remains available for desktop-level fallback controls.

## Play loop

1. Observe. Check `connected`, `ready`, `decision_ready`, `timing`, dialogue/history, Body/Mind, and active windows.
2. Copy the returned **context** into your next gameplay action. After the action, use the new context in its returned state. Do not automatically retry a stale action against a newly observed scene: reconsider what it would do there.
3. Read the result and new state. If an event or transition is unfinished, use `funger_wait` with the last revision. If simulation is paused, choose an action instead of waiting passively.
4. Use `funger_screenshot` for room layout, unfamiliar sprites, picture-only sequences, and atmosphere. It sends no gameplay input and does not consume your context token; realtime simulation continues.
5. Keep compact session notes: current objective, known routes/save locations, supplies, and unresolved hazards. Track history IDs to distinguish new messages from repeated observations.

Take time to read the writing and look at new rooms. The harness removes input friction; exploration and decisions remain yours.

## Timing

**Realtime is the default.** Enemies continue moving while you think. Optional assisted timing pauses at decision points. Actions and unfinished events advance normally. The tool reports `timing.paused`; an onscreen badge and F9 toggle help the human user.

To allow time to pass deliberately, use `{"type":"wait","frames":120,"context":"…"}`. This advances at most 120 simulation frames and stops on a new scene/mode or decision. It never picks a dialogue answer. `funger_wait` is a passive observation wait and returns immediately when simulation is paused.

Use `{"type":"configure","pause_between_actions":false}` for realtime; `true` restores assisted timing. Configure needs no context. This is a session-local setting. Assisted timing changes the realtime difficulty and does not pause audio.

## Controls

Every example below needs `"context":"…"` copied from your latest observation/result.

- **Move:** `{"type":"move","direction":8,"tiles":5}`. Directions: 2 south, 4 west, 6 east, 8 north. Stops on obstacles, events, and transfers. Short moves remain useful near hazards.
- **Interact:** `{"type":"interact"}`. Uses normal interaction at the current tile or the faced object. This is guarded against turning into an attack if combat starts.
- **Menu:** `{"type":"menu"}`. Opens the ordinary overworld menu.
- **Choose by name:** `{"type":"choose","option":"Continue"}`. Matches a unique active label or command symbol. Case-insensitive labels. Does not search inactive menus.
- **Choose by index:** `{"type":"choose","window":"_listWindow","index":9}`. Window IDs and zero-based indices come from the latest state. Only enabled options may be selected.
- **Name:** `{"type":"name","text":"Claude"}` fills and confirms the active name editor within its maximum length.
- **Dialogue:** `{"type":"advance"}` stops at choices, number/item input, scene changes, or its page limit. Read the resulting history.
- **Flee:** `{"type":"flee"}` navigates Skills → Run → actor confirmation through the normal UI. It never guarantees an escape. `"method":"escape"` explicitly selects the generic party-menu command instead; these are distinct mechanisms.
- **Key fallback:** `{"type":"press","key":"cancel"}`. Other keys: ok, up/down/left/right, pageup/pagedown, shift. Prefer the semantic interact/menu/choose actions.
- **Lucky coin:** a choice may include `"shift":true`; this holds Shift during confirmation and can consume a lucky coin through normal game logic.

If an action returns `stale_context`, observe and reassess. If `input_not_consumed`, inspect the current controls. On timeout, observe before retrying because part of the action may have occurred. `action_complete` means the requested control flow reached a decision point, not that its desired gameplay outcome succeeded.

## Saving and interpretation

Save through ordinary interactions, including beds. A `save_opportunity` hint means an active event includes Save & Rest; it can still be unavailable or dangerous. There is no quick save. Load existing saves through Continue and the slot window. After death, return from the game-over screen normally.

Sprite filenames are hints, not authoritative identities. The local grid describes collision, not visibility or safe routes. Combat target names omit enemy health; the active target window is authoritative. Coin history reports recognized faces after their animations finish, not future rolls or guessed success.

If disconnected, launch the copied game with `python3 harness/funger.py launch` on the host; in this Flatpak terminal, prefix it with `flatpak-spawn --host`. MCP starts the broker automatically. CLI-only use needs `python3 harness/funger.py serve` separately. Reconnect MCP after updates to discover changed tools.

## Human coaching

Check `steering.unread` in every response, including errors and screenshots. These are messages from the human watching you play. Read them, adapt your plan, then call `funger_ack_messages` with `through` set to the last note ID you read and an optional short `reply`. Acknowledging an interrupt note resumes simulation; observe again before acting. Never acknowledge unseen IDs. Newer notes are retained. All gameplay actions require acknowledgement of unread notes. Do not bypass this through desktop controls.

An interrupt stops the current batch and pauses the game, even in realtime. `timing.coaching_hold` reports the pause in game state. Non-interrupt notes do not pause time. If you are repeating the same failed action or route, stop, inspect a screenshot and state, and reconsider before trying again.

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
