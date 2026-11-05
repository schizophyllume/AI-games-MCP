# Installing Marigold PEAK: guide for an AI assistant

You're helping someone install a small PEAK mod so she can join her friend skizy's lobby, where an AI scout called Marigold plays along. She only needs the **mod** (one DLL loaded by BepInEx). The AI side (MCP server, Twitch, stream overlay) runs only on skizy's computer and is **not** part of this install.

She should have one of these two files from skizy:
- `MarigoldPeak-0.4.3-manual.zip`: SHA-256 `68f968cd13159b1b26ebcb39f23f0548dddd4459276d9ee75a2ff735066219e4`
- `MarigoldPeak-0.4.3-modmanager.zip`: SHA-256 `6328885bdc24b19d001fd69e40192d3d50f5d86903b9a774bba3c64f82e0fa06`

Check the hash before installing. If it doesn't match, stop and tell her to ask skizy for the file again.

## Ground rules
- PEAK must be **closed** while you install (check the process list; replacing DLLs under a running game can crash it).
- Don't remove or overwrite her other mods. If `winhttp.dll` or a `BepInEx` folder already exists, BepInEx is already installed: skip that step, don't reinstall.
- Back up anything you'd overwrite.
- Don't open firewall ports, change the mod's config, or install anything beyond BepInEx and this DLL.
- Things only she can do (Steam launch options, the mod manager's GUI) go to her as clear steps; don't edit Steam's config files.

## Step 1: Which route?
Ask her (or check) whether she already uses **r2modman** or **Thunderstore Mod Manager** for PEAK.
- **Yes:** use **Route A**. A mod-manager profile launches the game from its own folder, so installing into the Steam folder wouldn't be used.
- **No:** use **Route B** (manual).

## Route A: mod manager
She does this in the GUI, with you guiding:
1. Open r2modman → PEAK → select or create a profile.
2. Settings → **Import local mod** → choose `MarigoldPeak-0.4.3-modmanager.zip`.
3. The mod depends on **BepInExPack PEAK** (`BepInEx-BepInExPack_PEAK-5.4.2403`), and the manager should install it automatically. If it doesn't, install "BepInExPack PEAK" from the manager's online list.
4. Launch with **Start modded**. Then verify (below), using the profile's `BepInEx/LogOutput.log` (r2modman: Settings → "Browse profile folder").

## Route B: manual

### B1. Find the PEAK folder
It's the folder containing `PEAK.exe` and `PEAK_Data/`. Common places:
- **Windows:** `C:\Program Files (x86)\Steam\steamapps\common\PEAK`. Other Steam libraries are listed in `Steam\steamapps\libraryfolders.vdf`.
- **Linux:** `~/.local/share/Steam/steamapps/common/PEAK` or `~/.steam/steam/steamapps/common/PEAK`.
- **Flatpak Steam:** `~/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/PEAK`.
- **Steam Deck:** same as Linux (desktop mode); an SD card library is under `/run/media/<card>/steamapps/common/PEAK`.

### B2. Install BepInEx 5 (skip if already there)
PEAK is a 64-bit Unity Mono game. On Linux it runs through Proton, so it still needs the **Windows** build. Use one of:
- **BepInExPack PEAK** from Thunderstore (https://thunderstore.io/c/peak/p/BepInEx/BepInExPack_PEAK/), preconfigured for PEAK. Download it and copy the *contents* of its `BepInExPack_PEAK` folder into the PEAK folder.
- or **BepInEx 5.4.x, `win_x64`** from https://github.com/BepInEx/BepInEx/releases. Not BepInEx 6, not the IL2CPP builds. Extract it into the PEAK folder.

Afterwards the PEAK folder should contain `winhttp.dll`, `doorstop_config.ini` and a `BepInEx/` folder next to `PEAK.exe`.

**Linux and Steam Deck only:** BepInEx won't load under Proton without a DLL override. Ask her to set this in Steam (right-click PEAK → Properties → Launch Options):
```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

Have her start PEAK once, reach the title screen, and quit. That creates `BepInEx/plugins`, `BepInEx/config` and `BepInEx/LogOutput.log`.

### B3. Install the mod
Extract `MarigoldPeak-0.4.3-manual.zip` into the PEAK folder. Result:
```
PEAK/BepInEx/plugins/MarigoldPeak/MarigoldPeak.dll
```
(The zip also has a `README-MarigoldPeak.md`; it can go anywhere.)

## Verify
1. She launches PEAK (Route A: through the mod manager) and gets to the title screen.
2. `BepInEx/LogOutput.log` should contain:
   - `Loading [Marigold PEAK 0.4.3]`
   - a line ending `stream overlay on http://127.0.0.1:51778/` (on her PC this sits idle; it's only used on the host's)
3. In game, pressing **Enter** opens a small chat box at the bottom left. **Enter** sends, **Escape** closes.

## Troubleshooting
- **No log file, or the log never mentions BepInEx:** BepInEx isn't loading. Linux: check the launch option is set exactly. Windows: make sure `winhttp.dll` is next to `PEAK.exe`, not inside a subfolder. Make sure it's BepInEx 5 x64 (Mono).
- **BepInEx loads but not "Marigold PEAK":** the DLL is in the wrong place. It must be under `BepInEx/plugins/` (a subfolder is fine).
- **In skizy's lobby, Marigold appears *instead of* skizy's scout:** the mod isn't loaded on her side. Fix the install and rejoin.
- **Windows firewall prompt:** the mod only listens on 127.0.0.1 (ports 51777 and 51778), so nothing outside her PC can reach it. Choosing "Cancel/Don't allow" is fine.
- **Errors after a PEAK update:** the mod may need an update from skizy. Meanwhile she can disable it (mod manager) or delete `BepInEx/plugins/MarigoldPeak/`.

## Uninstall
Delete `BepInEx/plugins/MarigoldPeak/` (or disable the mod in the manager). Leave BepInEx in place if she has other mods. Otherwise remove `BepInEx/`, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version`, plus the Linux launch option.

## When you're done
Tell her it's installed and verified, and remind her: **everyone in a lobby with Marigold needs this mod**, and chat opens with **Enter**.
