# Dungeon detection investigation · 0.8.2

The user reports that killing a Dungeon Ancient Lord produces **no History entry**. This is earlier than part assignment: the disabled Dungeon 1/2 classifier cannot explain a missing observation by itself. The live cause is not yet reproduced.

## Findings from the uploaded executable

Static inspection used Main.exe SHA-256 `cb4d0f113c2683409bfde3899beccb35eab21e49d6d65036cbbda2ca771c1bb7`; the game was not executed.

- `0080d960` selects the ordinary terrain number as map ID + 1, then formats `World%d`. Dungeon map ID 1 therefore loads **World2**. This loader formats `Data\World2\EncTerrain2.map`, `.att` and `.obj`.
- `00692980` writes byte X/Y inputs to the character's 32-bit fields at **+0xb4/+0xb8**, matching the watcher. These are tile coordinates, not screen pixels or world units. Valid tile coordinates are 0–255.
- `00651b30` resolves the death packet's victim and writes float **1** at **+0x34**, matching the watcher's explicit death-state field. This confirms the layout; it does not prove every live death is retained long enough to sample.
- `007b2c40` uses text key map ID + 30 for the base maps; Dungeon normally uses key 31. A temporarily unreadable text tree previously prevented the native boss tracker from forming a world context. Dungeon now uses its fixed catalogue identity directly for native map ID 1.
- Startup at `007f9340` references **Data\Gate.bmd** and **Data\Local\movereq.bmd**. Their contents are separate assets; the executables do not supply their deployed data.
- Terrain loader `007d21b0` supports byte and word attribute buffers (0x10004 and 0x20004 bytes after decoding). Terrain attributes describe collision and flags. They do not establish named boss spawn slots or Bless's two-part timer boundary.

Only Main.exe and Launcher.exe were attached. Existing terrain/gate research came from the different MuMain reference build. Its Dungeon/Dungeon2/Dungeon3 warps and integrity sentinel at (227,120) remain **reference evidence**, not a verified Bless Dungeon 1/2 boundary. The user explicitly said those splits differ. No new boundary or spawn coordinates have been invented.

## Changes and diagnostics

Invalid or changing coordinates no longer discard a monster with a stable identity and readable life state. Its wire position is null; explicit death detection continues. Identity changes, missing allocations, invalid death counters and gaps still invalidate death inference.

Pending Dungeon E/D deaths show observed X/Y and map ID in History, with a persistent History count and a link from Mobs. Selecting a part uses the original observation timestamp. General Dungeon bosses still start their one map timer directly.

In **Settings → Running Bless client → Dungeon observations**, watch the exact names, monster type/object IDs, tile coordinates and death counters. After a missed kill click **Copy Dungeon diagnostics** before stopping the watcher. Paste the report into this conversation. It includes the current monsters, each object's last observed state (up to 400), and the last 50 native Dungeon death events, including names that did not match the catalogue. It excludes characters, accounts and chat. It stays in memory and clears on disconnect; copied text is not uploaded automatically. A disappearing monster still does not count as dead.

For map inspection, upload a ZIP containing the current game's:

- `Data/World2/EncTerrain2.att`, `EncTerrain2.map`, `EncTerrain2.obj`;
- `Data/Gate.bmd`;
- `Data/Local/movereq.bmd` (or equivalent MoveReq files);
- `Data/Custom/Config/Monster.dat`, if present, to check the actual monster definitions and names.

Terrain and portals can establish geometry. If the two timer parts or Ancient Lord placements are server-defined rather than labeled in those assets, verified E/D spawn coordinates in each part or server placement data will still be needed. No automatic two-part assignment is enabled until that mapping is verified.

## Validation

Native fixtures cover stable Dungeon deaths with missing coordinates, torn coordinates, map identity without localized text, corpse baselines, object reuse and absence. Browser checks cover pending part selection, coordinate/map display, copy diagnostics, unmatched names, reload persistence and disconnect clearing. Linux cross-builds verify packaging. Live Windows/Bless sampling and the reported failure still require the user's client observation report.
