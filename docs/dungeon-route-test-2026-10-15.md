# Dungeon 1 / Dungeon 2 live route test · 2026-10-15

The read-only transition recorder observed `Main.exe` PID 23652. Its SHA-256 was `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`, the supported October 13 build. The recorder requested `PROCESS_VM_READ | PROCESS_QUERY_LIMITED_INFORMATION`; it did not inject code, attach a debugger, or write game memory.

The trace contains 3,673 accepted samples at a 100 ms target interval and zero dropped samples. Times below are Europe/Riga, as reported by the player; UTC is three hours earlier.

- At 23:18:12, the character jumped from the earlier route near `(85,191)` to `(3,17)`.
- The player marked entry into Dungeon 1 at 23:18:21. The nearest samples were `(39,14)` and `(40,14)`.
- The player marked the end of Dungeon 1 at 23:21:47 while standing at the Dungeon 2 entrance. Repeated samples at that moment were exactly `(243,128)`.
- Forward movement reached `(243,134)` in Dungeon 2. Later Dungeon 2 samples returned through coordinates near `(150,238)`, overlapping the area traversed before Dungeon 1.

The overlap proves that a global rectangle or `Y >= 129` rule would misclassify the route. MuTimer now retains route state:

- the landing near `(3,17)`, or a first stable sample with `Y <= 133`, establishes Dungeon 1;
- after Dungeon 1 is established, `X >= 235` and `Y >= 134` establishes Dungeon 2;
- `X >= 235` and `Y <= 122` provides reverse hysteresis;
- the doorway band between those thresholds retains the previous part;
- leaving map ID 1, changing server, or disconnecting clears the state;
- if MuTimer connects after the route anchor and cannot prove the part, Dungeon E/D deaths stay in the manual History review queue.

The native observer now publishes stable hero tile coordinates with its existing player observation. The browser observer uses those coordinates only for Dungeon route state. A confirmed Ancient Lord death is assigned automatically only when the route state has established exactly one Dungeon part.
