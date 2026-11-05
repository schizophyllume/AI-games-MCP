# Mechanics
Core rules, read from the game code (v2.6.b) unless marked *unverified*.

## Stamina
- **Max stamina = 1 − (sum of all afflictions)**, never below 0. Every affliction eats into the bar from the right. Poison 0.3 means max stamina 0.7.
- Climbing drains stamina the whole time you're on a wall, more when moving and on steeper angles. Climb-jumping (sprint while climbing) costs extra.
- Out of stamina on a wall: you start sliding and then fall. Grabbing a wall right after running out isn't allowed (≈1 s lockout).
- Stamina regenerates on the ground. Holding still regenerates fastest (*unverified*).
- Extra stamina (from some foods) is a bonus bar on top that gets used first.

## Afflictions to pass-out to death
- When the afflictions add up to ≥ 1.0, the screen fades and you **pass out within ~5 s**.
- While passed out you can be revived by teammates and carried. The death timer runs:
  - ~60 s normally,
  - ~10 s if nobody else is alive,
  - ~3 s if you hold interact (giving up).
- Hunger grows 0.0005/s, so a full bar of hunger takes ~33 min. **Eat before it gets big.**
- Night cold adds 0.002/s when exposed at night (8× faster than hunger). Stay by the campfire or carry heat at night.

## Climbing (CharacterClimbing)
- Grab = hold primary (left mouse) with **empty hands** and face a wall within ~1.25 m. Equipping an item cancels climbing.
- On a wall: forward = up, right = shimmy, back = slide down fast (still drains stamina).
- Jump while climbing = let go. Releasing primary = let go.
- Walls that are too flat or wrong materials can't be grabbed. Some surfaces are slippery or slow (ClimbModifierSurface).
- Fall damage becomes Injury, which also eats the stamina bar.

## Progress
- The mountain is split into segments: Beach → Tropics → Alpine → Caldera → TheKiln → Peak.
- Each segment ends at a **campfire**. Lighting it with everyone nearby (*unverified*) saves progress, and the next segment starts there.
- `state.map.campfire` is the next campfire's position. That's the macro goal.
