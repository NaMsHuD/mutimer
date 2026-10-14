# Controlled player-hit test preparation

Prepared on 14 October 2026 for **PID 27652, ChuinonVN**. Read-only preflight verified the October 13 executable and loaded dispatcher/receive-call/ID-lookup bytes, confirmed there is no attached debugger, and captured stable hero ID **19127** on map **110 (Arkania)**. IDs are session observations and must be refreshed after a reconnect, character change, or map change.

Initial preparation is stored at `artifacts/packet-diagnostics/player-test-27652-preparation/`. The current [one-hour combined capture](hour-combat-capture.md) uses refreshed `hour-27652-preparation` plus a passed five-second technical live revalidation. No automatic player input is issued. Attacker names and controlled phase labels are still needed for the hit test.

## Exact-build evidence

- Dispatcher `00671390` routes opcode **DC** through branch `00672c2b` to `0064ce70`, and opcode **17** through branch `0067321a` to `00655ed0`. Opcode selection is read through byte-index table `00676f54` and target table `00676cf8`.
- Object lookup `0069e660` starts at character-table pointer `077c8a40` **plus `7A`**, checks allocation flag `308`, and compares a signed word ID, with stride `570` and 400 slots. The prior diagnostic's `80` ID offset was wrong. The diagnostic and October desktop profile now use `7A` for object ID and `80` for monster type, matching the exact lookup code.
- C1/DC: bytes 3/4 contain the victim ID with high flag bit masked by `7FFF`. Damage is BE16(5/6) OR BE16(10/11) shifted left 16; SD damage is BE16(8/9) OR BE16(12/13) shifted left 16. Byte 7 is preserved as raw flags. This establishes the victim, not an attacker.
- C1/17: bytes 3/4 resolve the victim. Bytes 5/6 select death behavior; bytes 7/8 are resolved as another object only on conditional animation paths for values 40/59. Neither extra field is labeled a killer or attacker. A nine-byte frame alone does not prove attacker semantics.

The analyzer currently supports only those inspected C1 layouts. C2 variants or additional trailing fields remain raw evidence. Full payloads for DC and 17 are required in a future decoded capture; metadata alone is insufficient. All received opcodes must still be counted, and additional payload opcodes can be chosen after baseline inspection.

## Procedure

Use characters on the same server and map, visible to the victim. Move to a quiet area, avoid mobs, and keep equipment/buffs/skill fixed for the first pass. Refresh the preparation if the map, PID, or victim ID changes. Do not start hits until the capture operator confirms the diagnostic has passed a short idle attach/capture/detach check and the game remains responsive.

| Phase | Action |
| --- | --- |
| Idle baseline | Stand still for 10 seconds. |
| Attacker A | Three ordinary single hits on the victim, about five seconds apart. Mark each hit separately. |
| Idle | No attacks for 10 seconds. |
| Attacker B, if available | Three single hits on the same victim, about five seconds apart. |
| Idle | No attacks for 10 seconds. |
| Attacker A repeat | Three more single hits under the original conditions. |
| Stop | Stop attacks, detach cleanly, and confirm the game remains responsive and connected. |

One attacker suffices for an initial damage-format test. Two taking turns provide stronger evidence when investigating an identity field. Disable auto-attack and avoid overlapping attackers for this pass. Do not deliberately kill the victim in the initial test. Skill, reflect/DOT, reverse-direction, and death tests are separate later phases, each with a fresh baseline and explicit participant agreement.

Stop for lag, disconnect, an unexpected exception, restoration failure, or a changed world identity. Preserve incomplete capture files and label the run incomplete. A missing frame or unreadable field remains unknown.

## Commands for the operator

Run from the nested `mutimer` repository root. These preparation/marker commands are read only with respect to the game:

```powershell
dotnet run --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- --prepare-player-test 27652 --out artifacts/packet-diagnostics/player-test-NEW --attacker-a PLAYER_A --attacker-b PLAYER_B

dotnet run --no-build --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- --test-mark artifacts/packet-diagnostics/player-test-NEW --phase A-hit-1 --reported-attacker PLAYER_A

dotnet run --no-build --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- --analyze-player-test CAPTURE_DIRECTORY --preparation artifacts/packet-diagnostics/player-test-NEW
```

Markers are user-reported actions, with UTC times and a fresh read-only player/HP/SD snapshot. They are not exact server hit times. Each phase should be marked at its start and after the action so the operator can bound the interval. Use `idle-start`, `A-hit-1-start`, `A-hit-1-end`, etc. Do not sum floating numbers and resource changes as independent damage.

The offline report retains the original capture summary, drop counts, raw hex, exact decoded victim/damage fields, and marker annotations. Reported attacker labels are stored separately from `AttackerId`, which remains null. A proved attacker field must have independently established exact-build source semantics, resolve to that player's stable object ID, and consistently follow the A/B/A switches. Proximity, timing correlation, user labels, or a death animation alone do not meet this standard.

Validation: 18 parser/field/drop-accounting checks, including multiword damage, victim flag masking, truncated frames, unverified C2 layouts, and death references never promoted to attacker identity. The debugger's previous synthetic checks are documented in [the investigation](bless-packet-investigation.md); preparation does not revalidate live capture.
