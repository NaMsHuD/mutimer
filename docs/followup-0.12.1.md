# MuTimer 0.12.1 follow-up review

This build addresses the supplied 0.12.0 pickup diagnostics and adds asset-driven character rendering, expanded received-player information, overlay controls and an enemy inspector. It is a review build, not a claim of verified game pickup or an exact rendered MU character.

## Pickup diagnosis and change

The supplied report has fresh observations, readable loot, up to six drops in foreground history, and zero input attempts/key transitions/requests. During stationary foreground samples it repeatedly reports `builtin-picker`. In 0.12.0 `ValuableItems.Decide` returned that status **before selecting a drop**. The observer repeated the built-in-OFF check at preflight and during the input pulse. Thus the built-in collector toggle alone could suppress MuTimer and leave `pickup.item` null. The report does not establish that any particular item matched the filters or was inside 1.7 tiles.

0.12.1 uses a dedicated `PickupController` to evaluate every observed item and retain the native first-slot target even when foreground/movement/input guards pause the action. The built-in collector setting is telemetry only. Actual pending requests, one in-flight pulse and an observed-outcome wait prevent conflicting requests. A final pending-request check runs immediately before key-down. Three attempts exhaust an unchanged item's retry identity; removal/replacement resets that identity. The observer respects configured sampling intervals down to 250 ms instead of always sampling loot at 400 ms.

The normal Space handler selects by slot inside its native **XYZ distance <3 tiles**, not an arbitrary requested item. An unselected first drop or a first drop outside your smaller configured radius still blocks selective collection. A later jewel may be eligible yet unreachable through this filtered hotkey. Unfiltered mode explicitly allows normal first-item loot. No supported item-specific collector interface was verified; no process writes, injected commands or client patches were added.

The report's other states matter:

| State | Meaning / next step |
| --- | --- |
| `background` | MuTimer cannot send game input while its own window has focus. Return to the game. Copying diagnostics naturally creates a background sample; foreground history is retained. |
| `moving` | Wait for 800 ms of stable horizontal position. Vertical attack animation alone does not reset this. |
| `unreadable` | Two read-only samples disagreed about an item/position or a read failed. No uncertain first-slot input is sent. The actual error appears in diagnostics. |
| `mouse-outside` | Keep the pointer in the playable world. The supplied viewport was **unverified**, fell back to width 260, and its pointer X was 300; this would block a later ready action. The new panel exposes this separately. No cursor movement is forced. |
| `waiting-server` / `awaiting-result` | An actual game request or the current item's observation wait is in progress. |
| `retry-exhausted` | Three attempts on the unchanged item have stopped. No infinite retries. |

Diagnostics show detected/eligible counts, native target, distance, per-item rejection, state, built-in toggle, viewport confidence, last input, Windows acceptance/key/request evidence, failures/timeouts and bounded recent logs. **Confirmed pickup count is unavailable (null)** because no reliable inventory confirmation source exists here. A disappearing item is explicitly unverified: another player, expiry or the built-in collector can explain it. Failed-attempt counts mean input/request evidence failed or an observed request timed out with the item still present; they are not a server-authoritative inventory failure count.

Live test: quit the old tray instance, extract the full ZIP, connect, choose one selected nearby visible drop, enable MuTimer pickup, return to the game, keep the pointer in the world and stand still. Repeat with built-in pickup OFF and ON. Inspect actual inventory and copy the new foreground diagnostics after each test. Also test a filtered blocker, a pending request, chat/held modifiers, movement, elevation mismatch and an unreachable item. **Do not regard pickup as fixed until an actual inventory acquisition is verified in your running client.**

## Character assets and live preview

The default procedural mannequin has been removed. Without appropriate assets/current equipment the viewer displays an unavailable state, not a substitute humanoid. The separate dockable/resizable/topmost window retains saved placement and lighting/background/orbit/zoom controls. Its local WebGL renderer uses Three.js 0.180.0, textured materials, supplied skeletons and asset idle animations (when enabled). The current received nickname is projected above the rendered model. Equipment/class/session changes rebuild the mapped appearance; absent/stale equipment or a character switch clears previous visuals.

MuTimer automatically locates the connected, hash-verified `Main.exe` folder and reads compatible `Data/Player` and `Data/Item` assets. Standard BMD versions **10 and 12**, OZJ JPEG textures and OZT TGA textures are supported; unsupported layouts fail explicitly. Armor uses matching vertex-bone names/hierarchy, and standard hand/back bones provide basic weapon/shield/wing attachments. The 514 source mappings require an exact received English item-name match and existing local files. Missing/custom pieces, incompatible skeletons, class evolution/costume rules, native enhancement shaders, cloth/aura/particles and unverified attachments remain reported limitations. The asset idle action is rendered at ten keys/second; it does not mirror current game animation or orientation. Use **Game files** to switch back from a manual import. No assets from another client are silently substituted.

For compatible full exports or custom pieces, import **authorized exported GLB assets** using GLB pack. A ZIP must contain `manifest.json` plus self-contained `.glb` files at its root, with embedded buffers/textures. Maximum pack size is 64 MB expanded/compressed, each GLB 16 MB, and each model 200,000 triangles. The renderer and dependencies are bundled locally; external model/texture URLs are rejected. Hashed local copies persist under `%LOCALAPPDATA%\MuTimer\Models`. The manual OBJ option remains an explicitly untextured manual mesh preview; it is not live character reconstruction.

No screenshot or game data folder was included in the two follow-up attachments. Following your instruction, actual models/textures and loader conventions were gathered from the [MuMain reference source](https://github.com/sven-n/MuMain/tree/98816a6e54fea90e67923102071b35f501cdf2b8/src/bin/Data), and the [official Bless downloads](https://bless.gs/en/index.php?page=files) were checked. The currently offered Reforged installer is not proof of the exact analyzed installed build. The app uses your connected client’s local files to obtain the correct asset version; reference game files are not bundled as a replacement. Actual reference BMD decoding/textured assembly passed here, including armor, a weapon, a shield and wings. Your exact Bless appearance still requires a live run with its Data folder. Live game orientation, evolution/costume overrides, aura/particle telemetry and undocumented material/upgrade rules remain unavailable; missing mapped items and option/upgrade-specific visuals are listed.

### Asset manifest v1

The identifiers below are **format examples only**, not verified MU asset mappings. Export real local assets you have permission to use and substitute the matching observed IDs.

```json
{
  "version": 1,
  "classes": [{"class_id": 1, "file": "body.glb", "idle": "Idle"}],
  "items": [{
    "type": 123,
    "slot": 0,
    "class_id": 1,
    "level": 7,
    "excellent_flags": 0,
    "ancient_version": 0,
    "file": "weapon.glb",
    "bone": "RightHand",
    "position": [0, 0, 0],
    "rotation": [0, 0, 0],
    "scale": [1, 1, 1]
  }],
  "avatars": []
}
```

Class ID, item `type`, `slot`, `level`, excellent flags and ancient variant come from the observed equipment diagnostics. `bone` names a node in the supplied body asset; rotations use radians. Omit bone to place a mesh in common exported character coordinates. `hide` can name body nodes replaced by an armor part. Item mappings can omit class/slot/option constraints for shared base geometry; absent level/variant constraints produce explicit upgrade/option warnings rather than invented effects. Static equipment exports attached to bones follow that body's supplied animation; incompatible skinned gear requires a compatible complete export.

Alternatively, `avatars` maps a complete GLB to a `class_id` and an **exact** `equipment` array with every observed equipped item's `slot`, `type`, `level`, `excellent_flags` and `ancient_version`. Every entry and item count must match; changing gear removes a mismatched avatar. Class/part mappings provide a fallback if available. Correct bindings, proportions, textures and effects depend on the supplied exports; the application does not guess them.

## Player table, overlay and enemy details

The setting is now **Player Names**. OFF shows the original received fields. ON may retain a legitimately received name for a temporary missing sample in the same session/map/server, with a two-second bound. Explicit `Unknown` or concealment flags invalidate cached names. King Ring/Colosseum hidden identities are not recovered; the game's DPS board is not modified.

The table/overlay offer nickname, class, level, distance, DPS and total-damage columns. Nearby player distance derives from observed tile coordinates and the live hero; it is a tile approximation. Your own class/level are observed and displayed in the character summary. **The supported opponent feed exposes no verified class/level/guild/target/equipment/gear score or attacker-attributed damage.** Those opponent columns use a dash and the inspector explains availability. Aggregate monster DPS is retained separately and never attributed to a received player.

Enable DPS Overlay creates a separate topmost desktop window for windowed/borderless play. Use the existing lock/click-through and opacity controls, the new scale/colors/column controls, and optional **Ctrl+Alt+D**. The shortcut acts natively and persists the setting. Windows 11 system backdrop blur is requested through DWM; unsupported systems report the translucent-color fallback. Native focus/drag/click-through/blur/hotkey behavior remains Windows testing work. Exclusive fullscreen can hide desktop overlays.

Enemy Character Details is collapsed initially. A table Details button selects and expands a received player; subpanels show basic information, twelve equipment slots, combat statistics and character details. Removed/stale selections clear. Unavailable opponent gear remains empty, with slot symbols rather than invented game item icons. A verified official score would be labeled official. The optional MuTimer equipment index requires genuinely received gear attributes: Σ defense + mean weapon damage + 10 × item level + 20 × excellent-option count. It is explicitly estimated, a comparison only, and unavailable with the current opponent feed.

## Build and validation

Install the pinned .NET SDK from `global.json` and Edge WebView2 Runtime for Windows execution. The generated offline renderer is committed; Node is only needed to regenerate it:

```sh
cd scripts/renderer
npm ci --ignore-scripts
npm run build
cd ../..
python3 scripts/sync-web.py
bash scripts/publish-windows.sh
```

PowerShell can run the equivalent `dotnet restore` / `dotnet publish` commands in the existing [build guide](modernization-guide.md). Preserve the full `Web` and `Assets` folders next to MuTimer.exe. The publish script bundles .NET. No game executable or user asset pack is included.

Checks: 74 native observer/pickup models, 14 storage, 48 combat/audio, 24 feature/event, 45 modernization/input/assets and 5 helper-settings checks (210 reported checks), plus six portable BMD checks and three actual reference-file decoding checks (219 counted checks in this run), plus build-model checks and twelve browser suites. New injected-input fixtures exercise eligible action execution with built-in pickup OFF/ON, request races, concurrency and key release. New browser fixtures exercise an actual WebGL GLB with an embedded texture and supplied animation, equipment/character replacement, textured BMD armor/weapon/shield/wings and asset idle animation, concealment flags, distance display, inspector lifecycle and overlay preferences. Fixture values/geometry are explicitly test data; they are not evidence of gameplay or your actual appearance.

The Windows x64 cross-publish and ZIP checks are recorded in the [delivery report](followup-delivery.md). Live inventory acquisition, exact supplied asset appearance, native overlay/backdrop/docking/focus/DPI/hotkeys and long-session CPU/GPU remain unverified on this Linux workspace.
