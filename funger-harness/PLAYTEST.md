# First actual play session

Continued Claude's save in slot 10. Started outside at 100 Body / 100 Mind, with three torches, a soul stone, two lucky coins, and Zoophobia.

Moved north toward the entrance. Wolves caught up during observation/screenshot delays. The party-menu escape first failed, then succeeded twice, but encounters resumed shortly afterward. Found a separate enabled **Run** skill under Skills; selected it and Claude as its target. Subsequently reached map 29, **Level 1 - Entrance**, at 6 Body, bleeding and with an infected arm.

Searched toward the eastern boxes. Body fell to 1; it remained at 1 over several additional steps. A further encounter began and Claude was defeated. No saves were created or overwritten.

## Harness issues exposed by play

- Batched movement routinely stops after one tile with `event_or_dialogue`, while `moving` is true, `event_running` is false, and `can_move` is temporarily false. Investigate movement/plugin timing; distinguish normal in-flight steps from real interruptions without bypassing event restrictions.
- The party-menu escape shortcut does not cover the distinct **Run** skill. Its observed effect should be understood before choosing a default flee strategy.
- A raw `ok` press intended for overworld interaction can instead act in battle if an encounter starts between observation and input consumption. Add scene/mode preconditions checked at consumption, not just dispatch. Prefer a dedicated guarded `interact` action.
- `press(cancel)` did not open the overworld menu. RPG Maker's `menu`/`escape` input aliases need explicit handling.
- Scene readiness may change between accepting and returning an action. Return an explicit stable/transition indication and guide the caller accordingly.
- The world runs during model/tool latency. Long screenshot investigations allowed pursuers to catch up. Consider an explicitly documented optional pause-while-deliberating mode; do not silently alter the game's timing rules.

These findings come from gameplay observations. No hidden event branches, enemy HP, or future rolls were consulted during this run.


## Version 0.2 follow-up

Implemented the following responses to the original failures:

- Gameplay actions require a context token from the latest observation. Tokens are checked by the broker, by the bridge at dispatch, and again when synthetic input is consumed. Dedicated interact/menu actions avoid ambiguous key intent.
- Movement now waits for the current step to complete before treating a temporary canMove lock as an interruption. Real events, scene changes, transfers, and persistent control locks still stop movement.
- Flee defaults to navigating the normal Run skill flow. Generic party-menu escape is an explicit alternative, with no silent fallback.
- Assisted timing is enabled and visibly labeled. Simulation pauses at decisions; an explicit wait action advances time. F9/configure restores realtime. Opening windows are allowed to finish before pausing.
- Added game-canvas screenshots returned directly as MCP images, plus option selection by label/symbol.

Live verification after these changes:

- Continue and Save 10 selected by label and loaded normally.
- One northward movement command completed ten tiles, from (15,22) to (15,12), with 100 Body and 100 Mind.
- State revision remained unchanged during an idle pause check.
- The dedicated menu action opened Scene_Menu; cancel returned to the overworld.
- Game-only screenshots captured the fully opened title menu. The first screenshot revealed an early-window pause; that bug was corrected and the rendered menu rechecked.
- Explicit simulation waits allowed a wolf encounter to start. The Run macro selected the correct skill and actor and produced the game's Run/escape text with Body still at 100. This verifies the control flow, not guaranteed escape success; the settled state was again a combat decision.
- Automated tests simulate scene and same-scene dialogue races and confirm that an intended interaction does not become an attack/choice in the new context.

Save files were not created or overwritten during these checks. Bed/coin interactions and full playthrough coverage remain unverified live.


## 2026-09-09: entrance guards and human coaching (v0.3)

User reported walking through entrance guards and absent pursuit. Inspected Map001/Map029 guard pages: live pages use normal priority, collision, event-touch triggers, and the chase plugin; later pages can be walkable remains. The reported exact runtime state was unavailable. Assisted timing definitely suppressed pursuit while idle. There is no proof that the prior direct executeMove call alone caused pass-through.

Changed the default to realtime and supplied batched directions through native moveByInput, with a post-move hook counting normal successful steps. Added local collision diagnostics (player through/debug-through, nearby sprite solidity). No AI, collision flags, story switches, or save data are rewritten.

Validation: 13 broker/MCP tests, 17 bridge tests, and 8 native-engine tests pass. Native tests load RPG Maker objects, chase/stop plugins, and the first entrance guard's live page on synthetic terrain. They verify wall/guard collision, player and enemy contact, realtime pursuit, matching keyboard/bridge trajectories per frame, batch bounds, and coaching cancellation races. They do not reproduce the full live room or execute the guard battle. Live confirmation of the original pass-through report remains outstanding.

Added a local coach page, persistent notes, CLI tell/messages, and funger_ack_messages. Interrupt notes cancel active/queued batches and hold simulation until acknowledged; non-interrupt notes leave time running. All gameplay tools require unread-note acknowledgement. Authenticated HTTP flows, persistence, note/error delivery, and interruption are covered. The page was not visually tested in a browser.
