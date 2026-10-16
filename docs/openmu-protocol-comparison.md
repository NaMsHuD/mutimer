# OpenMU compared with Bless — 14 October 2026

**Later validation:** the [real wire-capture report](bless-test-wire-capture.md) now demonstrates successful decryption of all 102 encrypted inbound frames using the recovered Bless constants and documents a specific Raigor kill through name/ID mappings. Earlier statements below about missing raw traffic describe the initial comparison stage. OpenMU implementation provenance remains unestablished.

**Finding:** Bless uses the MU Online protocol family which OpenMU implements. The evidence does not establish that Bless uses OpenMU's networking library or server software. Bless's observed combat protocol has custom differences, so OpenMU is a reference rather than a drop-in decoder.

Scope: public OpenMU source/documentation inspected at commit
`d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9`, compared offline with the
October 13 Main.exe investigation and the saved captures. Main.exe SHA-256:
`9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.
The five-minute capture used the existing game connection and the passive
receive-only recorder; no request was sent to a server for this comparison.

## Implementation and framing

[OpenMU's README](https://github.com/MUnique/OpenMU/blob/master/README.md) describes an independent server implementation, focused on Season 6 Episode 3 ENG and an extended open-source client. This does not identify Bless's server or client implementation.

The [network documentation](https://github.com/MUnique/OpenMU/blob/master/src/Network/Readme.md) specifies C1/C3 with one-byte lengths and C2/C4 with two-byte lengths; C3/C4 carry encrypted payloads. It implements processing with .NET pipelines. Bless's supplied wire counts (678 C1, 46 C2, 354 C3) and its decoded C1/C2 dispatcher stream fit this framing family. C4 was not reported in the supplied wire sample. Shared framing is not an implementation fingerprint.

OpenMU's [SimpleModulus decryptor](https://github.com/MUnique/OpenMU/blob/master/src/Network/SimpleModulus/PipelinedSimpleModulusDecryptor.cs) handles C3/C4 and removes the encrypted counter from delivered content while retaining the input header type. Bless reconstructs C1/C2 before the observed dispatcher. We have not compared encrypted test vectors or exact Bless keys/algorithm with OpenMU, so cryptographic interoperability remains unverified.

The Bless executable contains a separate authenticated-record path investigated previously, including Bless-specific record/proof labels. All 34,628 frames in the successful partial run used the fallback dispatcher handoff. That run establishes neither active outer-record traffic nor OpenMU provenance. See [capture evidence](hour-combat-capture.md).

## Combat packet comparison

| Packet | OpenMU reference | Bless evidence | Assessment |
| --- | --- | --- | --- |
| Death | C1/17, 9 bytes; BE16 killed ID at 3, skill ID at 5, killer ID at 7 | Two self-death frames have exactly this header/length and matching player IDs | Exact structural match; strong support for the candidate killer field |
| Standard damage | C1/11, 10 bytes; victim at 3, HP damage at 5, flags at 7, shield damage at 8 | C1/DC, 14 bytes; same initial field positions, extra high damage words at 10 and 12 | Custom opcode and extended amounts; cannot use the standard decoder unchanged |
| OpenMU extended damage | C1/11, 16 bytes; flags at 3, little-endian victim at 4, damage integers at 8 and 12 | Bless DC has a different length, ordering and encoding | Also not the observed Bless layout |

References: [death](https://munique.github.io/OpenMU/Packets/C1-17-ObjectGotKilled_by-server.html), [standard damage](https://munique.github.io/OpenMU/Packets/C1-11-ObjectHit_by-server.html), [extended damage](https://munique.github.io/OpenMU/Packets/C1-11-ObjectHitExtended_by-server.html). Bless field positions come from the exact-build handler investigation in [the player-hit report](player-hit-test.md), not from assuming these schemas apply.

## Player viewport entries and class family

OpenMU's commit-pinned [C2/12 packet
definition](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/docs/Packets/C2-12-AddCharactersToScope_by-server.md)
places entries at byte 5. Its [custom
indexer](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/src/Network/Packets/ServerToClient/AddCharactersToScope.cs)
advances 36 bytes plus the entry's effect count. The server serializer writes
ID, position, 18 appearance bytes, ten name bytes, target position, rotation,
hero state and effects in that order. Its [appearance
serializer](https://github.com/MUnique/OpenMU/blob/d5d0c6a31d68cfb15d0871a24c740e0a7e1379c9/src/GameServer/RemoteView/AppearanceSerializer.cs)
stores the class number in the upper five bits of the first appearance byte.

The saved Bless capture independently validates that structure across all 268
C2/12 packets: 1,089 entries, including 821 entries beyond the first, parse to
the declared packet end; 52 packets have one additional zero byte. Exact-client
analysis already established the Bless name copy from entry offset 22. The
production tracker now validates a complete packet before publishing any name
or class mapping. Replaying the five-minute stream resolves 9 of 10 selected-
hero deaths; the one unresolved identity is 37.966 seconds old and remains
outside the 20-second acceptance lifetime.

This agreement is strong evidence for the packet layout and class field. It is
still not evidence that the private Bless server uses OpenMU code.

## ZalupaEgor test interpretation

Both recorded victim deaths are `C1 09 17 4A B7 00 00 4C 0D`:

| Zero-based bytes | Value | OpenMU interpretation | Local corroboration |
| --- | --- | --- | --- |
| 3–4 | `4AB7` = 19127 | KilledId | ChuinonVN's recorded object ID and two self-death observations |
| 5–6 | `0000` = 0 | SkillId | Previously named deathParameter; conditional animation behavior in Bless is compatible with a skill selector |
| 7–8 | `4C0D` = 19469 | KillerId | ZalupaEgor's recorded object ID during the reported attack interval |

This adds independent protocol documentation to the observed ID match: ZalupaEgor is a strongly corroborated killer candidate for these two deaths. It is not proof that every Bless death follows OpenMU semantics, and it supplies no source ID for the twelve victim DC damage frames. Preserve the original raw capture and its conservative `attackerIdentity: unproven` assessment. Automatic attribution remains disabled pending Bless-specific semantic confirmation, preferably an alternate attacker taking turns and appropriate negative cases.

Source capture: `artifacts/packet-diagnostics/player-hit-ZalupaEgor-27652/analysis.json`, death sequences 33267 and 33608. Nearby names, timing, and OpenMU's field names alone must not be promoted to per-hit attacker proof.

## Practical use

Follow-up: [the offline C3 decoder investigation](c3-offline-decoder.md) recovered the exact-build receive initializer and SimpleModulus block operations. Its constants differ from OpenMU's public defaults. Synthetic validation passes; actual encrypted wire validation remains pending because the raw capture is absent.

Use OpenMU packet definitions as hypotheses for offline analysis, validating opcode, length, byte order and meaning against this Bless build before assigning names. It cannot currently replace our Bless-specific DC parsing, prove the server implementation, or make passive encrypted wire capture immediately decodable.
