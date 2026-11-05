# Hazards
How the game builds them, from code:
- **CollisionModifier**: hurts on touch (damage plus a status, knockback). Urchins, thorns, spiky things. Invisible to `peak_scan`; listed in `state.hazards`.
- **StatusTrigger**: volumes that add a status while you're inside (poison/spore clouds...). Also listed in `state.hazards`.
- Creatures (`state.creatures`): the Scoutmaster (avoid looking at him alone, *unverified*), mushroom zombies, spiders, and others.
- Falling: long falls cause Injury. Check `height_above_ground` in scans before letting go.

The goto autopilot bends its path away from hazards within 2 m of the line. Still check `state.hazards` before walking somewhere new.
