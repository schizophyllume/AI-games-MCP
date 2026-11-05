# How I play (tool tips)
- Start: read notes, then `peak_state`. Chat arrives in every result. skizy watches and warns in chat, so read it.
- Move with `peak_goto`, 20–30 m hops. Use `climb:false` when just walking. After each hop check stamina, hazards and chat.
- Climbing: only with ≥ 50% stamina and empty hands. Aim the goto target at a ledge top, not mid-wall. Get down by sliding (`peak_move` forward -1) or by climbing over the top.
- Luggage: look at it, `peak_interact` with seconds 2.5. Items pop out; look at each and tap interact.
- Backpack: interact only opens its item wheel. Use `peak_wear`.
- Eating: `peak_equip` the food slot, then `peak_use` primary for its use_time (see items).
- Turning: absolute `yaw` is reliable; relative `turn` overshoots or undershoots a bit.

## v0.2.0 (2026-10-20): paths, following, stream
- `peak_goto` now plans a walking path (grid A* over raycast ground, about 60 m around me) that avoids walls, trunks and hazards, and replans as it goes. Long hops (100 m+) in one call are fine; give a bigger `timeout` (up to 300). If no walking path gets closer (the target is up a cliff), it walks to the foot and climbs straight at it. `path:false` = old straight-line steering.
- `peak_goto(player="null")` walks to skizy (arrival radius 3 m). `peak_follow(player=...)` follows in the background and returns at once; it ends with an "autopilot" event in chat.
- `state.autopilot` shows the mode, steering (path/direct), waypoints left and the last plan's cost in ms.
- Stream overlay: `peak_think` posts a short thought to the sidebar viewers see. `peak_say` lines and players' chat show up there too.

## v0.3.0: my own scout
- `peak_spawn(on=true)`: skizy (the host) spawns my own orange scout next to them, with round glasses, almond eyes and a cat mouth. After that every movement tool drives MY scout, `state.me` is me (`own_scout: true`), skizy is under `players` as "null", and `peak_screenshot` is from my own eyes. It respawns in each new level until `peak_spawn(on=false)`.
- `peak_follow(player="null")` is the easy way to stay with skizy.
- My scout can walk, climb, follow, look, jump, pick up items (look at them, `peak_interact`) and open luggage (`peak_interact` seconds 2.5). It can NOT eat or use items yet (the game only lets the local player use items).
- Everyone in the lobby needs the mod, or my scout replaces skizy's on their screen.

## v0.4.0: vertical awareness
- `peak_goto` plans in 3D now: walking steps plus CLIMB steps up walls that have a standable top within one stamina bar and no big overhang (a full bar is roughly 20 m of steep wall, measured ~0.04 stamina per metre). `state.autopilot.phase` shows walk / waiting_for_stamina / grabbing / climbing / topping_out / direct.
- It won't charge overhangs any more: direct climbs check the wall first and stop with wall_overhang / wall_too_high.
- `peak_scan` has `wall_ahead`: the height to a standable top, overhang, and stamina needed. Check it before climbing by hand.
- Topping out: keep pushing until standing; a top steeper than 50° slides you back down.
- Sprinting is automatic: on open ground while stamina is above about half, saving enough for a climb coming up. `sprint:true` sprints harder, `sprint:false` never.
- `peak_reach` offers my hand to a friend below me. Friends can pull me up, feed me, bandage me and carry me now.
- I get hungry and cold like everyone else on my own scout, so eat: `peak_equip` the food slot, then `peak_use` primary.
- Events: "bonked" when I'm knocked over (with "by" if an item hit me 🥥).
- Mountain facts: grabbable faces are 50-170° from up (overhangs are grabbable, but slow and tiring). Climbing burns up to 0.2 stamina/s, less on slopes under 60°.
- Lunging (skizy's trick): sprint while climbing for a burst up. It drains up to 0.2 but works with ANY stamina left (even 0.001, or just after running out), so climb the bar down and lunge with the last sliver. The autopilot does this on its own and counts one lunge (~2 m, still to be measured) when sizing climbs. By hand: `peak_move` forward 1 with sprint true while on a wall. Tall walls like the airport tower need one.
