# Automatic boss observations for Asgard

The implemented route reads MuMain's **decoded client events through its optional local control socket**. A decoded death event confirms a death observed by that client; deleting a viewport object never does. This avoids trying to infer death from disappearing pixels and avoids reconstructing encrypted TCP payloads in the timer app.

**Status:** the timer app adapter, favorites, notifications, automatic timestamps, duplicate suppression and Dungeon review queue are implemented and tested with fixtures. The Windows app cross-build passes. Neither the Windows executable nor a rebuilt game client has been tested against a live Bless session. Installing this timer alone does not enable telemetry in an ordinary game build.

## Evidence from the confirmed client reference

Inspected commit: [`21728b1e5b03e0763b38ef9e23f79645e0df7ad2`](https://github.com/sven-n/MuMain/tree/21728b1e5b03e0763b38ef9e23f79645e0df7ad2). The user confirmed this repository as the Bless client source; build flags and deployed assets still need validation.

| Client behavior | Source evidence | Timer behavior |
|---|---|---|
| Monster viewport creation, opcode `0x13` | [WSclient.cpp](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/Server/WSclient.cpp#L2954) creates the monster and records `view_enter` | Remember its object identity. This alone does not mean it is on screen. |
| Viewport removal, opcode `0x14` | [WSclient.cpp](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/Server/WSclient.cpp#L3173) records `view_leave` then deletes the local character | Remove visibility only. Never start a kill timer. |
| Normal experience/death, opcode `0x16` | [ReceiveDieExp](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/Server/WSclient.cpp#L5734) marks dead and calls `RecordDeathOf` | Record a matched boss death. |
| Explicit death, opcode `0x17` | [ReceiveDie](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/Server/WSclient.cpp#L5961) marks dead and calls `RecordDeathOf` | Record a matched death; suppress a repeated death for the same object generation. |
| Extended experience/death | [ReceiveDieExpLarge](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/Server/WSclient.cpp#L5811) marks dead but has **no death-event tap** | Requires the supplied client patch before relying on this event path. |
| Nearby object visibility | [ControlState.cpp](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/App/Control/ControlState.cpp#L439) projects its bounding-box center using the last world camera | Alert for a favorite only when `alive=true` and `pixel` is non-null. |

The socket exists only in builds with `ENABLE_CONTROL_SOCKET=ON`. [Its documented protocol](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/docs/control-socket.md) uses a filesystem Unix-domain socket on Windows/Linux and newline-delimited JSON. Runtime `MU_CONTROL_SOCKET` cannot enable code that was compiled out.

The app sends **only `ping`, `state`, and `events`**. It does not send input, attack, move, login or chat commands. State responses are reduced to scene, map and nearby monster facts before reaching the UI. Account, player names, inventory and chat are not persisted. No video is captured or saved.

## Client patch and Windows connection

`client-patches/extended-death-event.patch` applies to the pinned source and extracts death marking into a small helper that records the death **before** max-level, zero-experience and other early returns. It does not change experience calculations. The patch passed `git apply --check`; a game-client compile and runtime regression check remain required.

From a checkout of the confirmed game client:

```powershell
git apply --check C:\path\to\MuTimer\docs\client-patches\extended-death-event.patch
git apply C:\path\to\MuTimer\docs\client-patches\extended-death-event.patch
```

Follow that repository's [Windows build prerequisites](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/docs/build/README.md). The existing player preset can be configured with the explicit telemetry flag:

```powershell
cmake --preset windows-x64 -DENABLE_CONTROL_SOCKET=ON
cmake --build --preset windows-x64-release
```

These are source-derived build instructions, not a game build executed in this cloud task. Use the correct architecture, launch arguments and Bless runtime assets for the deployed client. Do not replace runtime assets with the public repository's sample assets merely to connect the timer.

Create a short local directory for the socket, then launch the compatible game executable from the same PowerShell session:

```powershell
New-Item -ItemType Directory -Force C:\MuTimer | Out-Null
$env:MU_CONTROL_SOCKET = 'C:\MuTimer\game.sock'
# Start the compatible game client using its normal required arguments.
```

The client must create the socket; a regular empty file is not a socket. In the timer's **Settings → Client observations**, enter `C:\MuTimer\game.sock` and click **Connect client**. No administrator privileges or game credentials are requested by this adapter. If the launcher starts a different process without the variable, configure that launcher to pass it to the actual game process.

Star any boss/location to favorite it. Enable **Favorite sighting notifications** and, optionally, **Beep for favorites**. Favorites affect sighting alerts, while matched death events can update any configured timer. Closing the timer to its tray keeps the app running.

## What is and is not guaranteed

The method distinguishes **a received death event** from leaving view. It cannot guarantee detection of every boss death on the realm. A client only knows events the server sends it; a boss killed outside its server viewport may never be reported. Disconnections, an occluded/frozen client, event-ring overflow and unsupported builds interrupt coverage. The app reports a stop instead of manufacturing timestamps or replaying old deaths on reconnect.

A `pixel` value means the alive object's center projects into the last rendered camera viewport. It is not proof that unobscured monster pixels are visible: camera state can be stale, UI/terrain can cover an object, and rendering has additional conditions. A sighting is labeled **alive in camera view**, not a confirmed respawn.

The current identity matching uses **exact English boss name + exact configured map name**, with the user-confirmed `Land of Trial` → `Land of Trial 1` alias. Unknown names, unknown victims and unsupported map names do not reset timers. The repository's bundled `NpcName_Eng.txt` contains standard entries (including Bali/Soldier); it does not establish all 29 custom Asgard identities. The actual Bless data/build must be profiled. A production feed should include validated monster type ID, map/channel identity, spawn-slot identity and an object generation, rather than relying entirely on display names.

The app treats each boss/location timer as the **latest observed kill estimate**. Several monsters of the same type can exist on one map; their respawns need separate spawn-slot records if independent timers are required. No shared global spawn state is inferred from one kill.

The timestamp is the **client's UTC observation time**, not an authoritative server death timestamp. Respawn intervals remain the user's supplied values; `~`, unknown daily time and the Condor Beast range retain their uncertainty.

For reliable realm-wide coverage, the strongest design is a Bless server/plugin event feed carrying `{realm, channel, mapId, spawnSlotId, monsterTypeId, eventId, occurredAtUtc, eventType}` for spawn/death and a reconnectable event cursor. That requires server-side access. Local client telemetry is sufficient for confirmed events this client receives, subject to validation; it cannot substitute for an absent server-wide feed.

## Dungeon 1/2 coordinate investigation

**No verified dividing line was found.** The four configured Ancient Lord timers remain separate, but automatic part assignment is disabled.

- [MapManager.h](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/World/MapInfra/MapManager.h#L7) defines one Dungeon map, `WD_1DUNGEON = 1`; it does not define two Dungeon maps.
- [MapManager.cpp](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/World/MapInfra/MapManager.cpp#L1199) loads Dungeon from `Data\World2`, including `EncTerrain2.att`.
- [_define.h](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Core/Globals/_define.h#L242) defines a **256 × 256** tile grid and **100 world units per tile**. Object `position` in socket telemetry already uses tile coordinates.
- [Terrain loading](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Render/Terrain/ZzzLodTerrain.cpp#L119) decrypts collision attributes; these describe non-move/non-ground/safe-zone flags, not Bless part names.
- Decrypted `EncTerrain2.att`: 65,540 bytes, header `[0,2,255,255]`, 27,289 attribute-zero tiles, 11,994 `4` tiles, 21,592 `8` tiles, 4,660 `12` tiles and one `14` tile. SHA256 `28ceef72610a7ab87b53167469a1c34afeefb5cf49358eca0156945e9c82b97f`.
- `TerrainWall[120*256+227] == 4` is a **loader integrity sentinel at tile (227,120)**. It gives no boundary or boss spawn coordinate.

The bundled English move list and gate table do contain **warp destinations and portal rectangles**, which are more useful reference points than the loader sentinel:

| Warp entry | Gate | Destination rectangle in tile coordinates |
|---|---:|---|
| Dungeon | 2 | X 107–110, Y 247 |
| Dungeon2 | 6 | X 231–234, Y 126–127 |
| Dungeon3 | 10 | X 3–4, Y 83–86 |

The first reference portal transition is **gate 5: X 239, Y 149–150 → gate 6: X 231–234, Y 126–127**. Its return transition is **gate 7: X 232–233, Y 127–128 → gate 8: X 240–241, Y 148–151**. These identify the reference Dungeon/Dungeon2 transition, not a single straight border. The assets name three sections. **The user confirmed on 2026-10-12 that Bless uses a different split**, so these warp labels and portal rectangles must not be used to assign either timer part.

Decoding follows [OpenGateScript](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Engine/Object/ZzzInfomation.cpp#L154) and [MoveCommandData](https://github.com/sven-n/MuMain/blob/21728b1e5b03e0763b38ef9e23f79645e0df7ad2/src/source/Network/MoveCommandData.cpp#L10): repeating FC/CF/AB XOR per record; 14-byte gate records and 84-byte move records following a four-byte count. `gate.bmd` SHA256 is `dfcd55e110a49985ded2fda42b9bdf43274bf9929f5590b594c9566b747f8640`; `MoveReq_eng.bmd` SHA256 is `bbd2c2ec01842f9b296fe21ca0f8d4e815e95ac025277edeec6161afbe74c81c`.

A connectivity check on tiles without NOMOVE/NOGROUND flags places the three destination anchors in **three different walkable components** under both four- and eight-neighbor adjacency. Component sizes for eight-neighbor adjacency are 14,392 (Dungeon), 9,426 (Dungeon2) and 3,415 (Dungeon3). This identifies reference terrain sections only. The user-confirmed Bless split differs, and no correspondence from these components to either timer part is established.

`data/dungeon-regions.json` records this evidence with an empty, unverified region list. The terrain inspection script and SVG show the actual collision grid without inventing part labels.

The two Bless parts remain independent of the reference warp sections. Until their boundary is verified, an Ancient Lord E/D death in Dungeon goes to **History → choose part**. Its timestamp is preserved; choosing Dungeon 1 or 2 applies it to that part only.

To finish automatic separation, obtain the deployed Bless `World2` map data plus either server spawn/region definitions or confirmed coordinates for each part's Ancient Lord E/D spawn areas. Trace and validate region polygons against the connecting corridor and boundary tiles. Use the **monster's position**, not the player's position; a player can see or kill across a boundary. Overlapping regions and unclassified corridor tiles must stay unresolved. A generic X/Y midpoint is insufficient evidence.

## Validation completed

- 13 existing catalogue/UI regression groups: passed.
- Observer UI checks: passed; favorites persist, off-camera/dead objects do not alert, leaving view does not kill, duplicate death is suppressed, reused IDs work, Dungeon selection is isolated, saved client history reloads, disconnect stops processing.
- Native transport checks with real Unix-domain sockets: passed; NDJSON fragmentation, startup event discard, personal-data filtering, event gap rejection, mismatched response IDs, oversized frames and relative paths.
- 8 native persistence/reminder checks: passed.
- Windows app build/publish: passed, zero compiler warnings/errors.
- Client patch applicability: passed. **Game-client build and live Windows/Bless behavior: not run.**

Before claiming production readiness, test each configured boss identity, normal and extended death paths (including zero experience and max level), other-player kills, movement out of view, dead corpses, object-ID reuse, teleport/channel changes, minimizing/occlusion, disconnect/reconnect and save/restart. Confirm all Dungeon regions using deployed assets. A client-only implementation still cannot guarantee deaths the server never sends it.
