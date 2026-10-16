# Five-minute passive PvP test — 15 October 2026

Authorized local capture of ChuinonVN, Main.exe PID 18616, October 13 build
SHA-256 `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.
Time: **20:48:09–20:53:09 Europe/Riga**, 300.005 seconds.

Used `scripts/passive-combat-recorder`, reusing the desktop app's Npcap reader,
decoder, kill tracker and read-only memory observer. No debugger, hooks,
injection, game writes or game input were used. The recorder followed the
game process's existing connection; the user-supplied candidate origin IP was
not probed. This does not provide server-internal logs or calculations.

## Capture health and counts

Three-second preflight: 326 decoded frames, 53 encrypted frames, no reported
drops or counter gaps. Release build succeeded with zero warnings/errors.

| Five-minute measurement | Count |
| --- | ---: |
| Decoded MU frames | 18,749 |
| Encrypted frames decoded | 2,398 |
| DC damage packets | 118 |
| All received 17 death packets, including other actors | 69 |
| Selected hero's deaths retained by tracker | 10 |
| Selected hero's outgoing PvP kills retained | 1 |
| Client observer publications | 9,392 |
| Driver drops / interface drops / encrypted-counter gaps | 0 / 0 / 0 |
| Deduplicated TCP bytes | 1,297 |
| Startup bytes skipped | 0 |

All 118 DC frames had the verified 14-byte layout. Opcode counts are in the
final summary; full decoded frames and observations remain in local ignored
`artifacts/pvp-passive-5min-20261015/`. Files: `session.json`, `frames.jsonl`,
`observations.jsonl`, `deaths.jsonl`, `progress.json`, `summary.json`.
The recorder completed without capture/observer errors and closed automatically.
Postflight process check showed Main PID 18616 and MuTimer PID 27964 responding.
Zero loss indicators do not prove every server combat event was received or
that the current parser understands every relevant message.

## Offline decoding result

The original live parser read only the first entry from each C2/12 player-list
packet. The completed capture contains **268** C2/12 packets and **1,089**
character entries; **821** entries occur after the first entry. The corrected
variable-length parser accepts all 268 packets, including 53 multi-entry
packets. Each entry is 36 bytes plus its declared visible-effect bytes. Fifty-two
packets have one observed zero extension byte after the final entry. All names
pass the printable-ASCII check and no packet required partial or speculative
parsing.

Replaying the saved decoded frames with the corrected production tracker
recovers a fresh name and class family for **9 of the 10** self-deaths:

| Time (Riga) | Killer | Decoded class family | Death skill | Victim DC totals, HP / SD | Killer animation cadence |
| --- | --- | --- | ---: | ---: | ---: |
| 20:49:04.039 | MILF | Fairy Elf | 59 | 32 / 235 | 6 over 4.677 s; 1.069 messages/s |
| 20:49:24.728 | Loki | Magic Gladiator | 55 | 536 / 4,816 | 7 over 4.969 s; 1.207 messages/s |
| 20:49:38.064 | Turbokulez | Fairy Elf | 59 | not captured | 4 over 2.375 s; 1.263 messages/s |
| 20:50:04.485 | Giovanni | Dark Lord | 78 | 10 / 15 | insufficient samples |
| 20:50:17.888 | Infor | Dark Wizard | 59 | not captured | 3 over 3.480 s; 0.575 messages/s |
| 20:50:33.996 | BANGARANGA | Magic Gladiator | 59 | not captured | 3 over 3.982 s; 0.502 messages/s |
| 20:50:52.324 | fanatDORY | Dark Wizard | 59 | 6 / 52 | 5 over 2.672 s; 1.497 messages/s |
| 20:51:49.565 | Unknown, ID 19479 | Unknown | 38 | 6,330 / 1,998 | 6 over 4.102 s; 1.219 messages/s |
| 20:52:10.831 | Bumblebee | Magic Gladiator | 57 | 30 / 0 | insufficient samples |
| 20:52:49.863 | Whahaha | Fairy Elf | 51 | not captured | insufficient samples |

The unknown ID had last appeared in a player entry **37.966 seconds** before
death, beyond the tracker's verified 20-second lifetime. An older name is not
used. The class byte decodes to the base family from the first appearance byte;
MILF's packet-derived Fairy Elf family independently agrees with the fresh
read-only client observation retained during the live test. Distance remains
available only from a matching fresh client observation.

At **20:51:44.602**, selected hero **ChuinonVN (19681)** was the killer in a
decoded death packet for **Whahaha**. The victim's retained DC packets total
**3,168 HP / 5,528 SD**. As with the self-death rows, these are victim-window
totals and are not asserted as one attacker's damage.

The saved stream contains 1,728 targeted C1/19 animation frames. A 50 ms
preceding-window comparison leaves 59 of 118 DC damage frames unmatched and
finds only three unique source correlations matching an eventual killer.
At 250 ms, eight damage frames already have multiple candidate sources; at one
second, 34 are ambiguous. C1/DC has a victim ID but no validated source ID, so
MuTimer continues to label individual DC packets as attacker-unavailable.

The cadence column counts source-bearing animation messages and is not the
game's attack-speed stat or a hit count. Attacker level, defense and actual
attack speed remain unavailable rather than being inferred from class, timing,
nearby actors, or the eventual killer.

## Validation and limits

The parser layout is independently consistent with OpenMU's public Season 6
[C2/12 packet definition](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/docs/Packets/C2-12-AddCharactersToScope_by-server.md),
[variable entry indexer](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/src/Network/Packets/ServerToClient/AddCharactersToScope.cs),
and [appearance serializer](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/src/GameServer/RemoteView/AppearanceSerializer.cs).
This is protocol-family corroboration, not evidence that Bless runs OpenMU.

The replay output is `deaths-redecoded.jsonl` in the ignored capture folder.
It is derived data; the original `frames.jsonl` and `deaths.jsonl` remain
unchanged. The recorder saved diagnostic files only and did not import events
into MuTimer's persistent history or alter its settings. A controlled isolated
attacker test or server-operator logs would still be needed to validate a
per-attacker damage formula or the unavailable server-internal stats.

Validation after the parser change: **41** packet/formatter/native-replay
checks, **18** death-model checks, packet UI checks, and the Release desktop
build all pass. The build reports zero warnings and zero errors.
