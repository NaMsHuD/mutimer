# MuTimer 0.13.2 — duplicate object keys

The updated game client can expose more than one active monster with the same object key. MuTimer 0.13.1 treated this as a fatal observation error and stopped immediately after Start watching, reporting `Duplicate active object IDs; observations paused.`

MuTimer now uses the character-table slot as the unique identifier for observations, boss death transitions and DPS target selection. It still checks the game's object key, type and name to reject a changed occupant of a reused slot. Two monsters with the same game key remain separate, and one dying does not mark the other as dead. Existing death rules still require a stable observed alive-to-dead transition; disappearances and reconnect baselines do not count as kills.

The updated native model suite covers duplicate keys, independent deaths, slot reuse and the supplied `Main.exe` profile. The Windows app cross-builds cleanly. A live Windows game session is still needed to confirm that the observer and other client features behave correctly in play.
