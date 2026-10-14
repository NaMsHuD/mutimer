# Bless decoded receive investigation — 14 October 2026

**Current status:** the corrected packet/combat recorder captured 34,628 decoded frames and 35,990 observer records with zero recorded drops on replacement PID 27652. The user stopped the planned hour after 17 minutes 50.737 seconds. A controlled ZalupaEgor hit phase produced 12 victim damage frames and two self-death frames; the extra death-packet object reference matches ZalupaEgor's ID, but its attacker semantics remain unproven. The diagnostic is stopped and independently verified detached. See [the full partial-run report](hour-combat-capture.md). The earlier crash and failed probes remain documented below.

## Build and supplied capture

Installed `C:\Games\Bless Reforged\Main.exe` was independently hashed and matches the October 13 build: `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.

The user supplied the following Wireshark result, not independently recounted in this session: 33 seconds, 1,078 inbound MU frames, comprising 678 C1, 46 C2, and 354 encoded C3, with no Bless outer records. These are wire-frame counts, not decoded opcode counts.

The user selected PID **20668**. Read-only discovery returned character `ChuinonVN`, world scene 5, map 110. The profiled hero-key field returned `FFFF`; it was not accepted as a usable object ID. TCP inspection showed an established connection for the selected process.

## Observation point

The supplied C3 decode/reconstruction path is near `0064a795`, `0064aec0`, and `0064af49`. Offline Capstone inspection of the exact executable establishes:

- `0064af49` calls receive wrapper `00677710`.
- `006778fd` calls dispatcher `00671390` on the wrapper's accepted-record path.
- The same wrapper has a fallback call at **`0067797e`**, also targeting `00671390`. Observing only `006778fd` does not cover this fallback.
- At dispatcher entry, the x86 stack is return address, opcode, frame pointer, frame length, flags, at offsets `0`, `4`, `8`, `C`, `10`.

The first prototype watched `006778fd`. A 3-second probe and a 33.054-second probe attached and detached but captured **zero** handoff events. The subsequent prototype moved to the shared dispatcher entry. It crashed the game on its breakpoint event before recording a frame. Consequently, **live decoded opcode counts and dropped-frame totals are not established**. The zeroes in those early JSON summaries are diagnostic counters from failed probes, not evidence of zero inbound traffic or zero loss.

## Confirmed crash

Windows Application event **1000**, at **17:30:43 Europe/Riga**, identifies:

| Field | Value |
| --- | --- |
| Process | Main.exe, PID `0x50BC` = 20668 |
| Exception | `0x4000001e` (`STATUS_WX86_SINGLE_STEP`) |
| Module offset | `0x00271390` |
| Image base + offset | `0x00400000 + 0x00271390 = 0x00671390` |
| Report ID | `f7b3510f-cc71-40de-8c12-6b41dcf07600` |

The crash address is exactly the diagnostic's hardware breakpoint. The tested version recognized `0x80000004`, but forwarded the WOW64 event `0x4000001e` as an unhandled application exception. This caused the crash. The last prototype summary incorrectly reported a successful detach despite two forwarded exceptions; cleanup success alone does not establish target health.

Event 1001 corroborates the exception and address. A copy of the event messages is in `artifacts/packet-diagnostics/main-crash-windows-events.json`. Original probe records remain under `artifacts/packet-diagnostics/`; they have not been overwritten. The relaunched process is not used for debugger testing.

## Current implementation and recovery

The separate development tool lives under `scripts/packet-diagnostics`. It is not integrated into the release package. After the crash, live attachment was disabled during repair and preparation. It has now been reopened through explicit short-revalidation and long-capture stages; long capture requires an exact-build preflight and a successful recent short run for the same hero/PID. Fixture mode requires the specific locally compiled `PacketDiagnosticFixture.exe` path and SHA-256 and refuses Main.exe.

The corrected fixture debugger recognizes both native and WOW64 single-step codes, confirms the event address and debug-register ownership, and marks its own trap handled before capture work that might fail. It saves and restores debug registers, uses its own duplicated thread handles, preserves the application on debugger exit, and separately counts capture read failures, malformed frames, bounded-queue overflow, writer failures, and shutdown events that were consumed without capturing a frame.

Synthetic testing also found a detach race: an already queued hardware-breakpoint event can fault the target after detach even if the debug registers have been restored. Cleanup now suspends the tracked threads together, restores registers, consumes queued owned traps while threads remain suspended, detaches, then releases those suspensions. Microsoft's [ContinueDebugEvent documentation](https://learn.microsoft.com/en-us/windows/win32/api/debugapi/nf-debugapi-continuedebugevent) explains the distinction between a handled debugger event and an exception forwarded to the application.

Metadata is recorded for every valid C1/C2 frame. Payload hex is restricted to an explicit opcode allowlist (default DC); unknown fields are never converted into an attacker claim. Opcode counts include valid frames even if logging drops them. Encoded C3/C4, length disagreement, and opcode disagreement are rejected. The timing metric measures capture work, not complete game pause time or network latency. Server/network loss and frames rejected before the dispatcher remain unknown.

## Validation after the crash

The synthetic executable contains a native RET stub with the same argument layout, produces alternating C1/DC and C2/F7 frames, and creates a second sending thread during capture. It loads no game files. Each scenario checks that the fixture continues after detach, produces its completion record, and exits with code zero.

| Final synthetic scenario | Captured/saved | DC | F7 | Dropped | Reason | Fixture exit |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Normal A | 149 | 74 | 75 | 1 | Queued shutdown frame consumed without capture | 0 |
| Normal B | 145 | 73 | 72 | 1 | Queued shutdown frame consumed without capture | 0 |
| Deliberate capture error | 5 | 2 | 3 | 0 | Stops after five captures; expected diagnostic exit 1 | 0 |

All three scenarios had zero read failures, invalid frames, logging overflows, forwarded application exceptions, and register-restore failures. Two earlier synthetic attempts exposed setup/address and detach issues and are not successful validation. The final runner results are recorded in `artifacts/native-fixture/checks.json`; each referenced capture has `session.json`, `frames.jsonl`, and `summary.json`.

Additional validation: 13 parser/accounting/payload-allowlist checks; build with zero warnings/errors; live-attachment refusal checked without opening the target or creating a capture directory.

Run parser checks from the nested repository root:

```powershell
dotnet run --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- --self-test
```

Run the synthetic debugger checks only:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/packet-diagnostics/fixtures/check-native.ps1
```

The execution-policy setting is scoped to that test PowerShell process. The runner builds an x86 .NET Framework fixture using the installed compiler; it does not attach to the game.

## Player-hit evidence still required

No controlled player-hit capture has been performed. Attacker and victim names, a valid decoded object ID mapping, hit timings, and an exact-build decoded field with proven attacker semantics are still needed. Packet proximity, a nearby name, an animation, resource loss, and a victim-only damage field do not establish an attacker. Attacker identity remains **unproven**. Live diagnostic revalidation and the controlled hit test are outstanding; this investigation is not complete.

Preparation update: [the player-hit procedure](player-hit-test.md) covers replacement PID 27652. Read-only preflight established the stable hero name/ID and found the earlier diagnostic's key offset error: exact lookup `0069e660` uses character `+7A`, not `+80`. Both the diagnostic and October desktop object/type profile are corrected. Loaded code, player mapping, phase markers, and an offline DC/17 analyzer are prepared. The subsequent five-second live revalidation passed; the [one-hour capture](hour-combat-capture.md) includes combat/resource/raw-field and watcher logs. A controlled hit phase and attacker proof remain outstanding.
