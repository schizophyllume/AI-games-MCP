# Afflictions
Every type takes a share of the stamina bar (see mechanics). From code: CharacterAfflictions.STATUSTYPE.

| Status | What it is / how to fix (behaviour from code where noted) |
|---|---|
| Injury | Falls, hits, creatures. Bandages / first aid (*unverified*). Doesn't decay by itself (*unverified*). |
| Hunger | Grows constantly (0.0005/s). Food with RestoreHunger removes it. |
| Cold | Night exposure, snow and high altitude. Campfire / heat (*unverified*). |
| Poison | Urchins, bad berries, some mushrooms, poison clouds. **Decays over time on its own** (poisonReductionPerSecond after a cooldown). Antidote clears it (*unverified*). |
| Crab | (*unknown, check in play*) |
| Curse | Cursed luggage / items. Doesn't decay (*unverified*). |
| Drowsy | Some foods / mushrooms. Decays on its own (code: drowsyReduction). |
| Weight | Carrying heavy items or players. Goes away when you drop the weight. |
| Hot | Heat zones (Caldera / Kiln, desert sun). Decays on its own (code: hotReduction). |
| Thorns | Thorny plants. Decays (code: thornsReduction). |
| Spores | Spore zones, grows fast or slow while inside. Decays outside. |
| Web | Spider webs. |
| Arrow | Darts / arrows. |
| Petrify | If you pass out while petrifying you die instantly (code: shouldPetrify then DieInstantly). |
| FlyTrap | Venus fly traps. |
