# Experimental client and receive diagnostics

Passive network capture can trigger anti-cheat controls or violate the game's terms, even when it watches only your own connection. Get the operator's and any anti-cheat provider's approval before running the network probe. It needs administrator rights for a raw IPv4 socket. The normal MuTimer app does not start it.

## What is established

- The supplied 32-bit Main.exe has a 400-entry character table, with 0x570-byte records. The hero's resolved target uses +0x7c. Whether another player's +0x7c field means the same thing, and how long it remains set, is **unverified**.
- The public reference client declares a `CHARACTER.Level` field immediately after `TargetCharacter`. That suggests +0x7e in this build, but its remote-player viewport creation packet has no level field, its character initializer sets `Level = 0`, and its viewport handler does not assign a level. The actual Bless build has not been observed populating it. The app does not display remote levels.
- Floating-number records have amount, color and location but no attacker ID or packet timestamp. MuTimer now makes a second, targeted read between full scans: up to 40 known nearby monster slots and the 100 damage-number slots. Each published hit has an `observed_at` timestamp, and the Combat page shows the latest 20 observed monster hits. This is **observation time**, typically up to roughly 50 ms after a visual appeared, and is not a server hit timestamp. Lost or reused visual slots can still be missed.
- A death-handler instruction pattern locates the character-table pointer candidate in both analyzed executables. An unknown `.text` hash remains **unsupported** until a new full profile and loaded-code proof are checked. Pattern discovery alone never enables process observation.

## Validate the remote-player field on Windows

1. Run a build containing this change. Close MuTimer, then launch it in PowerShell with `$env:MUTIMER_EXPERIMENTAL_NEARBY_DIAGNOSTIC='1'; .\MuTimer.exe`. This switch is off by default and applies only to that PowerShell process.
2. Watch Main.exe. With one consenting player nearby, remain idle for about 15 seconds, select that player without attacking for about 15 seconds, ask the player to target you without attacking for about 15 seconds, then have them attack for about 15 seconds. Note the local times for each phase. If possible, repeat with two players and a target change.
3. Read the newest file under `%LOCALAPPDATA%\MuTimer\Diagnostics\nearby-*.jsonl`. It holds at most one line per second for 60 samples per world session and at most eight visible players per line. It has anonymous slot labels, raw target words and an **unverified** +0x7e word, but no names, object keys or game addresses. Paste the file and phase times back for comparison. Delete it when finished.

A useful +0x7c result must follow the controlled target changes, point to the right slot repeatedly, clear or change when targeting stops, and survive map changes and multiple players. Matching only while HP falls does not prove the field is an attacker ID. For +0x7e, compare a consenting player's known level across logins and level-ups; a constant zero or unrelated value rejects the candidate. Do not show it in the UI until the exact build demonstrates the value and its source.

## Receive-only packet metadata

From an elevated PowerShell in the repository, with the pinned .NET 10.0.401 SDK installed, run:

```powershell
dotnet run --project scripts/network-diagnostic/NetworkDiagnostic.csproj -c Release -- --experimental-receive --pid <Main.exe PID> --seconds 30 --output C:\Temp\mutimer-receive-summary.json
```

The separately built Windows executable accepts the same options without `dotnet run`: `NetworkDiagnostic.exe --experimental-receive --pid <PID> --seconds 30 --output C:\Temp\mutimer-receive-summary.json`. Create `C:\Temp` first and choose a new output filename; existing files are never overwritten.

The tool refuses to run without `--experimental-receive`, checks the PID is Main.exe, and uses Windows' TCP owner table to select that PID's established IPv4 connection. It opens a receive-only raw socket, filters packets to the exact inbound endpoint tuple, and exports endpoint, packet count, transport payload byte count and size distribution. It retains **no packet payload**. It never connects to the server, sends, replays or modifies packets. It observes IPv4/TCP only; UDP, IPv6, TCP reassembly, new connections formed after capture starts, and retransmission removal are not implemented. Windows capture and anti-cheat behavior have not been tested here. An administrator may need to allow raw sockets, or the probe may be unavailable on your system.

If Windows reports socket error 10013, no capture began. Check elevation once. If an elevated PowerShell gets the same error, stop the network test; the OS or security software is restricting raw sockets. Do not disable those protections for this diagnostic. The memory-only nearby-player test remains available.

`opcodes` is deliberately `null`: the supplied client uses an authenticated BLESS-RECORD-V2 wrapper and may encrypt inner MU frames. Transport segment boundaries are not game message boundaries. Guessing an opcode from packet bytes would produce false results and could expose secrets. If the operator wants exact other-player levels, combat events or killer IDs, request a server-side log or narrowly scoped read-only API feed with those fields; this project does not extract session keys or bypass the record layer.
