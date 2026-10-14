# Attacker leads and nearby players (working notes, not yet live-tested)

Both additions read data the game client already holds in memory, through the same read-only process access as the rest of the app. Nothing is requested from the game server, nothing is written to the game, and no network traffic is read or decoded.

## 1. Attacker leads in the death log

`NearbyPlayerParser` (`NearbyPlayerObservation.cs`) decodes ordinary player records from the character table the app already copies each poll. The hero's own kind byte defines "player" for the running build; the constant is not guessed.

On each observed HP/SD loss, `DeathCombatTracker` attaches a short text lead to the sample when exactly the following holds: a living player within 12 tiles has a target field pointing at the hero's table slot. One player gives `Candidate: Name · N tiles · targeting you (unverified)`; several give `N candidates: A, B, C (unverified)`. The death record's `killer` stays empty and `confirmed_pvp` stays false.

**Unverified assumption.** The target field is read at offset `0x7c` of the character record. That offset is the hero's resolved-victim slot (handler `00652640`). Whether the client fills it for other players, and whether it goes stale after they stop attacking, has not been tested. Expect false leads until it is. The first live test should be: stand near a player who is attacking you, compare their record's `0x7c` with your table slot, then have them stop and check whether it clears.

## 2. Nearby players roster

The Combat page has a collapsed **Nearby Players** card with name, class family, tile distance and the targeting lead for visible, living players (nearest first, at most 40).

- **Level is not shown.** The earlier opponent parser (removed in 0.13.1) also reported level as unknown, and no verified level field exists in the character record.
- **Concealed records are never listed.** The game blanks those names and does not draw those characters. The earlier parser listed them as "Unknown"; this one omits them so the roster never shows more than the client shows.
- **Equipment, HP and mana are not restored.** The old parser's equipment offsets and cached resource words were recovered for the previous client build and were not revalidated for the 2026-10-13 build.
- Class uses the low three bits of byte `0x17`, the same byte the hero preview reads.

## Not done, on purpose

Network capture or decoding is out of scope. The client wraps its records in an authenticated layer (`BLESS-RECORD-V2`), and this project does not extract session keys. Data the server never sends to the client (other players' full stats, complete damage logs) needs a feed from the server operator.

## Checks

`scripts/combat-checks` has fixtures for the player parser, attacker leads, class decoding and the roster. `nearby-players.js` row logic is DOM-free and was checked in Node. Windows process reads and the browser UI were not run in the environment that wrote this.
