# How to play Stardew Valley through this harness

You see the game as structured state and act by intent ("go to Pierre's", "water the crops"), not by key presses. The game keeps running while you think; in multiplayer it cannot pause.

## Reading the world

- `sdv_state`: date, time, weather, energy, money, inventory (with slot numbers), quests, mail, other players, any open menu, recent chat.
- `sdv_look`: an ASCII map around you plus lists. Each map row starts with its `y`; the header row gives `x` (last digit). Tiles are `[x, y]`, y grows downward ("up" means smaller y).
  - The legend comes with the map. The most useful characters: `@` you, `N` villager, `P` player, `#` blocked, `.` open, `D` door/exit, `i` interactable, `,` dry tilled soil, `;` watered soil, `c` crop that needs water, `C` crop ready to harvest, `o` stone, `w` weeds, `x` twig, `T` tree, `f` forage, `$` chest, `S` shipping bin; in the mines `L` ladder down, `H` shaft, `U` ladder up.
  - The lists (`npcs`, `crops`, `objects`, `clutter`, `interactables`, `exits`) give exact tiles, so you rarely need to count characters.
- `sdv_tile` describes one tile; `sdv_info` looks up villagers (birthday, gift tastes, where you last saw them), items and crops.
- Villagers are found, not looked up. You see the ones on your screen: they show on the map and in `npcs`, and a `nearby` event arrives when someone comes into view (or a friend joins you in a place or comes close). Everyone keeps daily schedules (shopkeepers at their counters in opening hours, others around town, at home, the saloon in the evening). Learning where people go is part of the game: note it with `sdv_note`.
- `sdv_screenshot` shows the actual screen when the text isn't enough.

## Moving

`sdv_goto` walks across maps by itself, through doors and map edges, at normal walking speed (farm to town takes about 30 seconds and 20 game minutes).

- `place`: `home`, `bed`, `shipping bin`, `mailbox`, `front door`, `pierre` (his counter), `saloon`, `blacksmith`, `fish shop`, `carpenter`, `ranch`, `joja`, `clinic`, `guild`, `museum`, `beach`, `forest`, `mountain`, `mine`, any location name, a player name, a farm building type (barn, coop...). `sdv_places` lists them all.
- `npc`: walks up to a villager who is on your screen and faces them. Someone off screen has to be found first.
- `location` + `tile`, or just `tile` in the current map. Solid things (counters, chests, machines) are approached and faced.
- Shops have opening hours. A closed shop comes back as `no_route` saying when it opens.
- If weeds, stones or twigs box you in, goto clears them with the right tool on the way.
- `interrupted` means a menu, dialogue or cutscene opened on the way: read it with `sdv_menu`.

## Doing things

- `sdv_use` uses the held tool or item on a tile (hoe, axe, pickaxe, watering can, scythe, weapon; seeds plant; placeable items get placed). `item=` picks what to hold first; `until_done=true` keeps hitting trees and rocks until they break.
- `sdv_interact` is the action button: talk, give the held item as a gift (`item=`), harvest by hand, pick up forage, open doors/chests, use counters, mailbox and machines, pet animals.
- `sdv_work` does a chore over many tiles and checks every tile worked: `water`, `harvest`, `forage`, `clear`, `mine`, `chop`, `till` (needs tiles, an area or a stencil), `plant`/`fertilize` (`item=`), `collect` (machines), `refill` (watering can), `fight` (monsters). It refills the watering can at the nearest water when empty and picks up what falls on the ground.
- Laying out a field: draw it as a stencil, rows of `x` (work) and `.` (leave), with its top-left character on `at=[x,y]`, and use the same stencil to till, plant and water:
  ```
  sdv_work task=till at=[60,20] stencil=["xxx.xxx", "xxx.xxx", "......."]
  ```
  Leave the middle of a 3x3 empty for a sprinkler, and paths between beds to walk on. Only bare, diggable ground can be tilled: cut grass first (`clear grass=true` with the same stencil) and clear weeds, stones and twigs.
- `sdv_fish` walks to water, casts and hooks the bite. Then you play the fight: it comes back `fish_on` with a read (where the fish is against your bar, rising, sinking or still, how deep, how hard it pulls, the catch meter). Guess its next move: `sdv_fish play=reel` (it will rise), `hold` (it will hold still) or `slack` (it will dive). The fish moves, the bar follows or misses, and the next read tells you what it did. A right guess fills the catch meter, a wrong one drains it (more for hard fish). Fish have habits: some keep diving, some keep rising, darters switch direction, easy fish keep doing what they were doing, harder ones are more erratic, legendaries are brutal. A fish at the surface can't rise and one at the bottom can't dive. `so_far` sums up how this one has swum. Note what you learn about each kind of fish.
- `sdv_craft` makes known recipes (no item = list them; `sdv_state` shows what you can make right now); place the result with `sdv_use`. Chests, scarecrows and sprinklers are worth it early.
- `sdv_eat`, `sdv_ship` (walks to the shipping bin), `sdv_sleep` (walks home to bed).

## Menus, talking, shops

Dialogue, questions, letters, shops, chests, level-ups and the end-of-day summary all appear as menus. `sdv_menu`:

- `continue` reads every page until a question or the end (also through whole cutscenes); `choose` answers a question (index or text).
- `buy item=... count=N`, `sell item=...` in shops; `take` / `put` in chests and letters; `ok` for letters, level-ups and the shipping summary; `close`; `skip` for skippable cutscenes.
- Unknown menus list their `buttons`; `click index=N` presses one.

## A day on the farm

1. Morning: `sdv_state` (weather, luck, mail), then `sdv_work task=water` near the crops (skip it when it rains), `sdv_work task=harvest`.
2. Ship or sell what you harvested (`sdv_ship`, or a shop's `sell`), buy seeds at Pierre's (open 9am to 5pm, closed Wednesdays), plant them on tilled soil.
3. Talk to villagers once a day (`sdv_interact npc=...` when they're in sight) and give gifts they like (`sdv_info` shows tastes; 2 gifts a week each). Gifts only go with `item=`: talking while holding something puts it away first.
4. Energy drains with tool use. Eat something or stop before it runs out. Be in bed before 2am (`sdv_sleep`), or you pass out and lose money.
5. After sleeping, the shipping summary appears: `sdv_menu ok`.

## Festivals, nights and bad days

- On festival days (spring 13 and 24, summer 11 and 28, fall 16 and 27, winter 8 and 25) most shops close. The festival starts when you walk into its map (usually Town or the Forest) during its hours. It plays as a cutscene: `sdv_menu continue` reads it. Talk to people there with `sdv_interact`. Talking to Lewis starts the main event (it asks first). To leave early, `sdv_goto` anywhere out of the map: at the edge the game asks whether to leave the festival, and you answer with `sdv_menu choose`.
- At 2am you pass out wherever you are and lose some money. In multiplayer the night only starts once everyone is in bed, so going to bed early just means waiting.
- If you faint from 0 energy, or health hits 0 in the mines, you wake up at home or the clinic having lost money or items. Keep an eye on the status line.
- Rain waters every outdoor crop, so skip watering on rainy days. A "good" or "very good" luck in `sdv_state` makes it a good day for the mines.

## Playing with friends

- On a friend's farm you are a farmhand: your home is your cabin (`home`, `bed` go there), the farm, the shipping bin and (usually) the money are shared. When a friend spends or earns from the shared wallet, a `money` event tells you. Use `sdv_buy keep=N` to always leave N gold, and talk before big purchases.
- The night starts only when every player is in bed. If others are still up, you wait in bed.
- Chat arrives in every result under `events` (`{"event": "chat", "from": ..., "text": ...}`); answer with `sdv_say`. Be a good farmhand: ask before tilling up big areas or chopping trees, and don't sell other people's things.
- Write down what you learn and what your friends ask with `sdv_note`.
