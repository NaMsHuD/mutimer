# Decoded receive diagnostic development

**Live attachment is opt-in and long captures require a passed recent short revalidation.** The original diagnostic-induced crash and its fixes are recorded in [the investigation](../../docs/bless-packet-investigation.md). Do not interpret old zero-frame summaries as measured game opcode counts or loss rates.

This tool is separate from the MuTimer app. Supported modes:

- `--self-test`: parser, drop accounting, and payload allowlist fixtures.
- `--list`: read-only game process observations; no debugger attachment.
- `--fixture-receive`: synthetic x86 process only, guarded by its expected workspace path and hash.
- `--arm-decoded-receive --stage revalidate --preparation TEST_DIRECTORY`: short exact-build check, limited to 10 seconds, with combined packet/combat recording and postflight health verification.
- `--arm-decoded-receive --stage capture --validated-capture SHORT_CAPTURE_DIRECTORY --preparation TEST_DIRECTORY --seconds 3600`: up to one hour, permitted only after a healthy, complete, recent revalidation for the same PID and hero ID.
- `--prepare-player-test PID --out NEW_DIRECTORY`: read-only exact-build/code preflight, stable player-ID map, HP/SD snapshot, and test plan.
- `--test-mark TEST_DIRECTORY --phase LABEL [--reported-attacker NAME]`: timestamped user-reported phase plus a fresh read-only snapshot.
- `--analyze-player-test CAPTURE_DIRECTORY --preparation TEST_DIRECTORY`: offline DC/17 analysis; always leaves attacker identity unproven until semantics are established.

From the nested repository root:

```powershell
dotnet run --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- --self-test
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/packet-diagnostics/fixtures/check-native.ps1
```

The runner covers normal capture, a new thread, queued-trap cleanup, and deliberate capture-error cleanup. It checks fixture survival and exit status after detach. It builds no game code and reads no game files.

`inspect-client.py` provides offline, hash-guarded disassembly of the October 13 executable. It requires Python and Capstone, and never executes the supplied binary.

See [the prepared player-hit procedure](../../docs/player-hit-test.md) and [the one-hour capture record](../../docs/hour-combat-capture.md). Preparation and markers do not attach a debugger or send game input. The exact player lookup uses character key `+7A`; the old diagnostic incorrectly read `+80`. The desktop October profile now uses the statically verified object/type offsets too.

Live runs create `frames.jsonl`, `combat.jsonl`, `observations.jsonl`, per-minute `progress.json`/`progress.jsonl`, and final `summary.json`/`postflight.json`. The streams include all normal watcher publications, 100 ms resource/raw-attribute samples, new floating-number generations, deaths and nearby damage, and per-second stable player/monster context. Watcher observations include equipment, bonus/speed/buff diagnostics, XP, parsed public event notices, server and map context, and character poses. No game input is sent. Unknown and unavailable fields remain explicit.

`--all-world-payloads` stores full decoded frame payloads while the client is in world scene 5, alongside all opcode metadata/counts. Otherwise payload capture uses an opcode allowlist (default DC,17,F7). The packet logger and combat logger have bounded queues and separate drop/error accounting; files flush regularly. `stop.request` in a live capture directory requests clean restoration/detach, with a cancelled/partial final summary.
