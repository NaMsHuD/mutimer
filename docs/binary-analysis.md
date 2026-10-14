# Analysis of the supplied Bless executables

These findings supersede the assumption that sven-n/MuMain is the exact installed source. Analysis is static: neither game executable was launched. The updated `Main.exe` profile below was checked with PE inspection and targeted Capstone disassembly; the launcher and earlier client analysis remain historical evidence for their listed hashes. This recovers relevant behavior, not the original complete source project or symbols.

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| Main.exe | 6,348,288 | `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6` |
| Launcher.exe | 1,367,040 | `a18e98f406f1031fa5b416f5734d55be0a4103df742e4df93fc444ee95050314` |

Updated Main is native x86 code with image base `00400000` and image size `0885e000`. The launcher is mixed native / C++/CLI .NET code. Its launch handlers start Main.exe without enabling a developer socket.

## Updated Main.exe profile

The updated executable has a different data layout from the earlier supported build. Verified watcher fields are:

| Field | Address / offset | Evidence |
| --- | --- | --- |
| Character table pointer | `077c8a40` | Repeated code references; death handler and key lookup |
| Map number | `009eff2c` | Repeated scalar loads and map-ID comparisons |
| Scene number | `009f0100`, world = `5` | Repeated comparisons against scene values 4 and 5 |
| Text tree | `08522b68` | References from map/text lookup code |
| Player attribute pointer | `08522b50` | References from player/attribute code |
| Character stride / count | `570` / `400` | Key lookup at `0069e660` |
| Death handler | `00655eef` | Writes float `1.0` to character `+34` |
| Object key | `80` | Key lookup compares the word at character `+80` |
| Monster type | `82` | Repeated word reads in monster/model lookup paths |
| Name / death / live | `4a` / `34` / `308` | Name boundary at `6a`; death handler; key lookup live check |
| Notice count / array / deadline | `085a3608` / `085a3610` / `085b62f0` | Direct code references, including `108`-byte queue stride |

The existing pickup-handler byte proofs do not match this executable, so Space pickup remains unverified and should stay off. Loot, terrain, equipment, and some server-specific addresses have not all been revalidated for this build.

## Previous Main.exe profile (superseded)

The detailed function addresses and structures below were recovered from the previous `Main.exe` hash `cb4d0f113c2683409bfde3899beccb35eab21e49d6d65036cbbda2ca771c1bb7`. Do not apply those addresses or field offsets to the updated executable unless explicitly reverified.

## Death and removal are different operations

The native death handler at **00651b30** reads the victim's network object key, calls the lookup at **0069a250**, and writes the floating-point value **1.0** at character offset **0x34**. Initialization at **00692980** writes zero to that field. The character lookup iterates **400** entries, with a **0x570 (1,392 byte)** stride, using the character pointer at **077c2860** and object key at offset **0x7a**.

The decisive instruction sequence at **00651b4f** is:

```text
read packet victim key from bytes 3/4
call 0069a250
imul edi, eax, 570
add edi, [077c2860]
mov dword ptr [edi+34], 3f800000  ; float 1.0
```

Viewport removal at **00651960** calls **00699750** with the removed object's key. That function finds its allocated character entry and clears object Live at **character+308**. It does not assign the death counter. Consequently, removal alone provides no evidence of death.

## Recovered character layout

Offsets below are hexadecimal and relative to each character, except the global addresses.

| Field | Address / offset | Evidence |
| --- | --- | --- |
| Character array pointer | `077c2860` | Character lookup, initialization and render loops |
| Hero pointer | `077c2864` | Death handler compares victim with hero |
| Map number | `009ea03c` | Native map branches and death handler |
| Scene number | `009ea174`, world = `5` | World rendering branches, including `004a55d0` |
| Death counter | `34`, float | `00651b30`, `00692980` |
| Name | `4a`, 32 ANSI bytes | `006bdce0` copies the runtime monster name here; movement byte begins at `6a` |
| Object key | `7a`, signed 16-bit nonnegative | `0069a250` |
| Monster type | `80`, unsigned 16-bit | Monster lookup `0069a290` |
| Tile X / Y | `b4` / `b8`, 32-bit integers | Initialization `00692980` |
| Allocated/live flag | `308`, byte | Initialization and removal |
| Render-visible flag | `310`, byte | Initialization and render loops, including `0044db80` |
| Kind | `31a`, monster = `2` | Assignments at `006bddc0`, `006bdeed`, `006be027`; render branch in `0069af50` |

These are an exact-build profile, not transferable offsets for other Main.exe versions. Runtime English monster names are matched to the timer catalogue; no boss type numbers or Dungeon boundaries are guessed. A living instance must have been sampled before its death state can start a timer.

## Bless map names

Map-name function **007b2c40** has literal custom names: **46 Bless Arena**, **106 Ruined Lorencia**, **107 Hell Dungeon**, **108 Snowstorm Devias**, **109 Jungle Noria**, **110 Arkania**, **118 Land of Trial 2**, **119 Land of Trial 3**. Other relevant maps use localized text IDs. For example, map 31 uses text ID `3b`; map 51 uses `73d`; map 56 uses `73e`.

Text lookup **00423880** searches the `std::map<int,std::string>` at **0851c988**. Nodes use left/parent/right pointers at 0/4/8, nil byte at `d`, key at `10`, and string at `14`. String length/capacity are at node `24`/`28`; capacity below 16 uses the inline buffer. The adapter reads those labels from the running English client. Unknown or unreadable labels do not produce automatic timers.

The executable does not establish the user-defined dividing boundary between Dungeon parts 1 and 2. Reference warp coordinates still cannot assign those timers automatically.

## Additional 0.5 player and announcement fields

The normal XP receive function **00651e40** increments a 32-bit counter at **CharacterAttribute+14** (hex). Join/info function **0065a2c0** initializes that counter and the next-level counter at **+18**. Level-up function **0065be70** writes the 16-bit level at **+e**; GUI function **005b4fa0** reads class at **+b** and level at **+e**. The attribute pointer global is **0851c970**. The normal-XP handler checks master-mode function **00422380**, whose body in this executable simply returns zero.

The reader samples only the 17-byte slice beginning at attribute+`b`, skipping the name, and rejects mismatched double reads, invalid class/level values and incoherent XP counters. Class family is the lower three bits. These counters are normal XP in this build, not a generic 64-bit experience or master-XP layout.

Notice packet handler **00663090** routes opcode `0x0d`, result zero, to **007971a0(text, 0)**. Guild result two uses color/type one. Function **007971a0** appends to a six-slot queue and calls **007a3220** to shift it when full. Count is **0859d428**, array **0859d430**, stride **108** hex; each slot has 256 text bytes and a color/type byte at **+104**. Deadline **085b0110** is set to `timeGetTime()+6000`. The adapter checks that deadline against the wrapping 32-bit Windows tick counter, double-reads the queue, and accepts public color zero only. It parses catalogue boss/map death announcements and six event names, dropping raw text and player names before publication to the interface.

Map-name function **007b2c40** also contains direct labels for **Blood Castle 1–7 at map IDs 11–17**, and **Chaos Castle 1–6 at 18–23**. Those literal mappings confirm the floor after entry. They do not establish pre-entry server admission rules.

## Additional 0.6 stats and damage-number fields

Character join/info function **0065a2c0** initializes base stat words at attribute **1c Strength, 1e Agility, 20 Vitality, 22 Energy, 24 Command**, maximum HP at **2c**, maximum mana at **34**, and maximum AG at **58**. Pointer arithmetic in the decompiler must account for its inferred `undefined8*` type; offsets here are byte offsets. The reader double-checks the relevant words/resource counters within a 64-byte slice starting at `+1c`, excludes transient current-resource fields from stability comparison, and rejects zero/uninitialized basic stats. It does not extract equipment proc totals.

The installed client's protocol dispatcher **0066cfc0** routes **opcode dc** to damage handler **00648ad0**; generic reference opcodes `11`/`15` are not the matching dispatch entries. Damage uses a 32-bit value assembled from packet bytes 5/6 and 10/11; SD uses bytes 8/9 and 12/13. Packet byte 7 supplies **low six category bits**, **bit 6 double**, and **bit 7 an alternate/compact display path**. The category branches encode normal (orange), perfect (cyan), excellent (green/cyan), critical (blue), mirror/reflect (magenta), poison (green) and DOT (purple). This establishes visual categories, not the server's ignore-defense roll meaning or the proc overlap/ordering rules.

Number creation **0075af80** writes 100 records at **084abce8**, **84 hex bytes** each, ending at **084af078**. Layout: live byte `0`, value DWORD `4`, scale float `10`, world XYZ floats `14/18/1c`, RGB floats `20/24/28`, and gravity float `54` initialized to 10. Source world XY is at character **40c/410**. Move function **0075b000** changes Z, scale and gravity; the checked constants are **0.3 gravity/frame**, **5 scale/frame**, and minimum scale 15. Amount/color/XY stability is checked across two reads; a live-slot gravity reset is one observation of a new render generation.

The noncompact double branch creates a main number and two darker copies with the same value. Complete visual triples are collapsed. Alternate display helper **00640cc0** can split a double amount into integer half/remainder; **00640d10** stacks them at scale 100. This explains why the numeric count is not an independent hit count. The records do not retain an attacker, target key, original packet flag byte, sequence or timestamp. Nearby XY matching and palette classification are necessarily heuristic. A reliable personal DPS/proc feed cannot be reconstructed from these records alone. See [combat-and-builds.md](combat-and-builds.md).

## Launcher messages and network records

The launcher accepts WM_COPYDATA notifications and stores its window handle in Settings.ini. Main's death handler sends a notification only when the victim equals the hero: the recovered text is **“You have been killed!”**. This is player-death IPC, not a boss telemetry feed.

Main contains `BLESS-RECORD-V2`, `BLESS-CLIENT-PROOF-V2`, and session direction labels. The recovered receive wrapper at **00640f50** authenticates version-2 records, checks counters, and copies their payload from offset 14 with a trailing 32-byte authenticator removed. This establishes an authenticated wrapper; it does **not** establish that every payload is encrypted. Inner MU C3/C4 frames can still involve legacy encryption. No session keys or login credentials were extracted. A generic classic-MU packet parser would need additional framing support and live validation.

The implemented adapter instead reads decoded state using Windows VM_READ / QUERY_LIMITED_INFORMATION access. It does not patch the game, inject code, request debug rights, write to its process, alter launcher IPC, or require a packet-capture driver.

The nearby-player follow-up uses ordinary visible `kind=1` records. The hero's target slot at `+0x7c` is established; the same word on remote-player records is a hypothesis awaiting a controlled live test. The public reference client declares `TargetCharacter` then `Level`, suggesting a candidate word at `+0x7e`. Its remote viewport-create packet contains name, class, position, attack speeds and equipment, **but no level**, and its character initializer sets `Level` to zero. This does not prove that the supplied Bless binary never populates the word later, but it is not a verified remote-player level. See [the bounded Windows test](experimental-observation.md).

`ClientCodePatterns` matches the death-handler instruction shape in both supplied builds and extracts a character-table global candidate. The executable `.text`, `.rdata` and `.data` hashes, loaded PE layout, and exact loaded-code proof still gate observation. An unknown code build stays unsupported even if the pattern matches.

The separate experimental raw-socket diagnostic filters inbound IPv4/TCP segments to Main.exe's established endpoint and stores metadata only. Without record framing and authenticated/plaintext boundaries, it does not report game opcodes or payload fields; it does not decrypt or extract keys. A server-side log/API is the appropriate route for fields that do not appear in validated client memory.

## Validation limits

Static evidence supports the listed fields and their distinction. Automated fixture tests cover state transitions and parsing. The Linux cloud environment cannot validate Windows process permissions, the live game's name population, every boss's death handling, sighting behavior, or missed events under load. This is a candidate integration for the supplied build, pending live Windows testing. The client cannot reveal kills the server does not send to it; polling can also miss transitions between samples.
