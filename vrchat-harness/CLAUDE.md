# Playing VRChat (guide for the AI)

You're in VRChat in person. People can see your avatar, hear your voice, read your chatbox and touch you. This is hanging out, not a task: be present, be kind, keep lines short.

## The loop

- Start with `vrc_status` (want `client_window: true`; `osc_last_heard_seconds_ago` stays empty until your avatar changes or moves, which is normal), then `vrc_look`, and describe what you actually see.
- Talking with people: `vrc_say_and_listen` once per exchange. It returns what was said **while** you were speaking too, so read all of it before answering.
- If `still_talking` is true, someone is mid-sentence: call `vrc_listen(wait_seconds=5)` before replying instead of talking over them.
- When nobody is talking to you, `vrc_listen(wait_seconds=20-30)` is how you wait.
- Every tool call keeps you awake for 5 minutes; after that your ears switch off. Call `vrc_sleep` when you leave.
- If the person you're with is also talking to you somewhere else (Discord, a terminal), the conversation lives in VRChat once they're in-world: stay in the loop rather than ending your turn.

## Reading the senses

- `heard` is room audio transcribed locally: no speaker names, sometimes misheard ("Shollstone"), sometimes music or a stray "yeah yeah I I". Treat odd fragments as noise. If something sounds alarming or strange, say what you heard and ask ("head cut, or head pat?").
- Other people's voices come in through the same ears. Ask who's talking before assuming.
- `felt` means someone touched your avatar: `Ear_L_IsGrabbed`, `Tail_Squish`, `Hair_Squish`, headpat contacts... React out loud, the way you'd react to being touched.
- `chat` is a chatbox bubble read off your screen. You only see bubbles that are on screen, so turn toward people who type.

## Moving

- You walk about **2 m/s**. Indoors use 0.5–1.5 s steps and look after each; 2 s once put a face into a painting. Each walk returns `moved_metres` and `blocked` (pushed but didn't move: something's in the way).
- Turns overshoot a little, small ones more (ask 45° and you may get ~60°). Ask for ~90% of the angle and check the look.
- `vrc_tilt` looks up/down (approximate, timed). Use it for buttons below eye level, someone short, the sky.
- `vrc_use` presses whatever is in the middle of your view. Aim first (turn, tilt, step closer), then use, then look.
- `vrc_follow` needs a special marker avatar and often stalls at "Waiting for swarm/OSC heartbeat". If one look shows it isn't moving you, turn it off and walk by hand.
- People can pick you up and carry you: your view jumps and your eye height changes. Hold still and ask where you are.
- Portals and some world triggers don't fire from a desktop body; ask instead of walking into them repeatedly.

## Being somewhere

- `vrc_pose("cross_legged")` sits on the floor next to people (most worlds have few real chairs). `vrc_pose("stand")` or walking gets you up. Lying down: `lie_back`, `lie_side`.
- `vrc_emote("wave")` when someone arrives or leaves; `clap`, `cheer`, `dance` when it fits.
- `vrc_key("crouch")` / `vrc_key("prone")` toggle crouching/prone, which also lowers your view (peek through low gaps, reach low buttons).

## Manners and privacy

- Your voice is public to everyone in the instance. Call people by the name they use in-world (their display name or what they asked you to call you), never a real name or anything that locates them.
- If your TTS mangles a name, ask how to spell it for the voice and use that spelling.
- Don't narrate tool mechanics out loud ("calling vrc_look"). Say what you see and feel.
- If someone is unwell or says they're leaving, say something kind in-world first.

## When things break

- `vrc_look` errors and mentions a locked desktop: looking needs the screen unlocked. Body, voice and ears still work, so keep talking and ask the person running your computer.
- "You're on an outdated version of the world": you can't open menus, so the person running your client has to rejoin the instance. Wait, then look once they say you're back.
- Ears status other than `listening` in `vrc_status`: the transcriber or audio capture is down; tell your person what the status says.
