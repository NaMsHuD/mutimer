# Dungeon detection investigation · 0.13.9

Dungeon E/D deaths can now be assigned to Dungeon 1 or Dungeon 2 after the connected client observes a verified route anchor. If the app connects mid-route and cannot prove the part, it preserves the death in History for manual selection.

The live route evidence is recorded in [dungeon-route-test-2026-10-15.md](dungeon-route-test-2026-10-15.md).

## Executable and memory findings

The supported live build is Main.exe SHA-256 `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.

- Dungeon uses native map ID 1 and terrain folder `World2`.
- The client stores hero and monster tile coordinates as 32-bit values at character-record offsets `+0xb4/+0xb8`. Valid tile coordinates are 0–255.
- The native observer reads the character table twice and publishes hero coordinates only when identity and both coordinate fields remain stable.
- The explicit death-state field at `+0x34` remains the only native death proof. Disappearance, proximity, and HP snapshots do not imply a kill.
- Existing terrain and gate data came from a different MuMain reference build. Its Dungeon/Dungeon2/Dungeon3 labels and the `(227,120)` integrity sentinel are not used to assign Bless parts.

## Verified route transition

The October 15 read-only trace recorded 3,673 accepted samples and zero dropped samples. The player labeled Dungeon 1 entry at 23:18:21 Europe/Riga near `(40,14)` and Dungeon 1 exit at 23:21:47 at `(243,128)`, the Dungeon 2 entrance.

The low landing near `(3,17)`, or any first stable route sample at `Y <= 133`, establishes Dungeon 1. After that state exists, moving through the doorway and reaching `X >= 235, Y >= 134` establishes Dungeon 2. `X >= 235, Y <= 122` is the reverse threshold. The doorway band retains the previous part so small movements cannot flip the classification.

Later Dungeon 2 samples returned through coordinates near `(150,238)`, overlapping the area traversed before Dungeon 1. A global rectangle or Y-only split would therefore be wrong. MuTimer keeps the route state until the client leaves map ID 1, changes server, disconnects, or returns through a verified anchor.

## App behavior

When a part is established, Dungeon E/D sightings and explicit deaths use only that part's catalogue record. When it is unknown, pending deaths show observed X/Y and map ID in History, and selecting a part uses the original observation timestamp. General Dungeon bosses continue to use their single Dungeon timer.

In **Settings → Running Bless client → Dungeon observations**, the diagnostic readout now includes the detected part and current hero position. **Copy Dungeon diagnostics** includes the route state, current monsters, last-seen monsters, and the last 50 native Dungeon death events. It excludes accounts and chat and is not uploaded automatically.

Connecting in the middle of Dungeon 2 can remain unknown until MuTimer sees an anchor. This fallback avoids inventing a part when overlapping coordinates do not prove route progression.

The native publisher sends a player observation before its scene-reset/map event pair when the world context changes. The browser observer retains the coordinate-derived dungeon part across that reset while clearing viewport identities; the paired map event and following snapshot remain responsible for changing map context. This prevents a valid Dungeon 1 detection from being erased immediately after entry.

## Validation

Native fixtures cover stable Dungeon deaths with missing coordinates, torn coordinates, map identity without localized text, corpse baselines, object reuse, and absence. The Dungeon classifier check covers the native message order, snapshot callback context, mid-route Dungeon 1 recovery, doorway hysteresis, Dungeon 2 persistence through overlapping coordinates, and map reset. The Windows desktop project builds successfully for the supported target.
