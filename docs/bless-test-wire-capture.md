# Real wire capture validation — 14 October 2026

**Result:** the recovered exact-build decoder successfully processes all 102 encrypted inbound frames in the supplied capture. The death at **21:51:22.250 Europe/Riga** identifies **ChuinonVN (19426)** as victim and **Raigor (19989)** in the killer-ID field. Earlier packets provide both name/ID mappings. The user independently identified Raigor as the killer; the screenshot clock reads 21:51:23. This is packet evidence for this particular death, not attribution of every damage frame or a production integration.

## Input and scope

- Input: `C:\Games\bless-test.pcapng`, 71,643,380 bytes, 82,743 captured packets.
- Capture SHA-256: `7348c051f76ed1c5ccc50580d8fdfe7345e8d4114ec56843b72b8c5d3a94ce0e`.
- Whole capture: 21:49:18.342841–21:51:34.850234, duration 136.5073924 seconds.
- Selected connection: Wireshark `tcp.stream == 50`, local `192.168.8.126:52514`, remote **37.59.18.58:56080**. The capture contains the TCP handshake and the MU server-entry/name traffic identifying the game connection. The remote endpoint is an observed peer; it does not prove a concealed origin/backend address.
- Inbound game payload: 21:49:34.955998–21:51:34.826230, approximately 119.870 seconds.
- Executable checked by the decoder: October 13 Main.exe, SHA-256 `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.

All processing was offline. No game attachment, outbound decryption, traffic injection, server probing or live capture was performed. Unrelated captured conversations were excluded from decoding. The full capture and decoded logs are local investigation artifacts, not release-package content.

## Reconstruction and decoding

| Measure | Result |
| --- | ---: |
| Inbound payload-bearing TCP segments | 1,779 |
| Unique reassembled inbound bytes | 39,770 |
| Overlapping duplicate TCP bytes | 1,400 |
| Missing TCP byte ranges / conflicting overlaps | 0 / 0 |
| Complete inbound MU frames | 2,382 |
| Plain C1 / C2 wire frames | 2,106 / 174 |
| Encrypted C3 / C4 wire frames | 101 / 1 |
| Successfully decrypted encrypted frames | 102 |
| Checksum/decode failures / rejected MU frames | 0 / 0 |
| Decoded counter discontinuities | 0 |
| Unparsed trailing bytes | 0 |

The independently reconstructed inbound bytes from Wireshark's Follow TCP Stream match our reconstruction byte for byte; the matching stream SHA-256 is preserved in `named-kill-evidence.json`. MU parsing begins at byte zero and consumes the entire selected inbound stream, without skipping or scanning forward to hide invalid framing. No outer Bless records are present in these selected inbound bytes. Successful checksums, continuous counters, plausible packet structures, and decoded player IDs provide real-traffic validation of the recovered receive constants. There is no simultaneous dispatcher trace for this session, so a packet-by-packet live handoff comparison is not claimed.

Zero rejected frames and zero stream gaps are observations about this capture and decoder. They are not proof of zero upstream/server loss or zero capture-driver drops. Duplicated TCP bytes are deduplicated and are not counted as additional game frames. Timestamps are capture arrival/completion times, not server event timestamps; original epoch strings retain nanosecond precision while readable timestamps are rounded to microseconds. Local conversion explicitly uses UTC+03:00 for this date.

Decoded C3 opcodes: `19=48`, `1E=47`, `F3=2`, `1C=3`, `22=1`. The single decoded C4 has opcode `F3` and wire length 652. These frames are reconstructed as C1/C2 for analysis, as in the client's own receive path.

Complete decoded opcode counts (all wire types):

```text
00=12 01=15 03=1 07=88 0B=37 0D=29 0F=9
12=37 13=18 14=53 17=5 18=214 19=48 1C=3 1D=728 1E=47 1F=2
20=10 21=13 22=1 25=21 26=52 27=72 2A=20 2D=33
48=5 65=35 66=22 67=1 A0=1 B2=2 B8=4 C0=1 D6=43 DC=62 DE=1
F1=2 F3=14 F5=1 F6=1 F7=167 FB=329 FC=115 FD=8
```

## Named death evidence

| Time (Europe/Riga) | Capture frame | MU index | Evidence |
| --- | ---: | ---: | --- |
| 21:49:34.955998 | 10897 | 1 | `C1/F1/00` identifies this connection's player ID as `4BE2` = 19426 |
| 21:49:39.434054 | 12235 | 157 | First entry of `C2/12` contains raw ID `CBE2` (masked `4BE2`) and name `ChuinonVN` |
| 21:51:12.814189 | 70941 | 1779 | First entry of `C2/12` contains ID `4E15` = 19989 and name `Raigor` |
| 21:51:21.899195 | 76500 | 2008 | Encrypted C3 decodes to `C1091900014E15CBE2`; standard skill-animation interpretation links actor `4E15` and flagged target `CBE2` |
| 21:51:22.161196 | 76643 | 2014 | Encrypted C3 decodes to `C10A1E000E4E15DF4E0D`, consistent with area skill 14 by object `4E15` |
| **21:51:22.250221** | **76699** | **2025** | **Death frame `C109174BE2000E4E15`** |

Death frame, zero-based offsets:

```text
C1 09 17 | 4B E2 | 00 0E | 4E 15
header   | victim| skill | killer
         | 19426 | 14    | 19989
         | ChuinonVN    | Raigor
```

The [OpenMU death schema](https://munique.github.io/OpenMU/Packets/C1-17-ObjectGotKilled_by-server.html) supplies the reference semantics for bytes 3/4, 5/6 and 7/8. The [player-list schema](https://munique.github.io/OpenMU/Packets/C2-12-AddCharactersToScope_by-server.html) places the first entry at 5, its ID at entry+0 and name at entry+22. For these records the literal names occur at packet offset 27, independently connecting the death IDs to names. The extraction deliberately uses the first entry only; it does not assume every Bless variable-length list entry matches an OpenMU stride. [Server-entry](https://munique.github.io/OpenMU/Packets/C1-F1-00-GameServerEntered_by-server.html), [targeted skill](https://munique.github.io/OpenMU/Packets/C3-19-SkillAnimation_by-server.html), and [area skill](https://munique.github.io/OpenMU/Packets/C3-1E-AreaSkillAnimation_by-server.html) definitions provide additional reference cross-checks.

This combination supports attributing this recorded death to Raigor, agreeing with the user's report and screenshot time. The death itself arrived as plaintext C1; C3 decryption independently exposes the preceding skill activity. This is stronger than proximity or timing alone. The older ZalupaEgor capture used different session object IDs; those original IDs and its conservative assessment remain unchanged.

The 62 DC frames across this capture still have no individually proven source-ID field. The skill records must not be used to assign every nearby damage packet to Raigor. General kill tracking must also handle object-ID reuse, viewport removals, map/session changes, missing names, and exceptional death causes before enabling automatic attribution in the app.

## Reproduction and saved evidence

Artifacts are in `artifacts/packet-diagnostics/bless-test-wire-2/`:

- `wire.jsonl`: full reassembled MU wire frames with TCP packet provenance and original wire header.
- `decoded.jsonl`: all decoded frames and counters.
- `summary.json`: complete counts and error/gap arrays.
- `deaths.json`: all five death packets.
- `named-kill-evidence.json`: connection player ID, both name mappings, matching death and independent stream comparison.
- `kill-window.jsonl`: 23 selected combat/resource packets within two seconds of the named death.

The `bless-test-wire/` directory is an aborted first analysis with empty files caused by missing Python timezone data; it contains no usable result. The successful `-2` run uses an explicit UTC offset instead. Source TSV and capture metadata are preserved alongside these directories. The initial bilateral TSV was superseded by the direction-specific export; only the inbound export was decoded.

Export the selected inbound stream using Wireshark 4.6.9:

```powershell
& 'C:\Program Files\Wireshark\tshark.exe' -r 'C:\Games\bless-test.pcapng' -Y 'tcp.stream == 50 && ip.src == 37.59.18.58 && tcp.len > 0' -T fields -e frame.number -e frame.time_epoch -e ip.src -e tcp.srcport -e ip.dst -e tcp.dstport -e tcp.seq_raw -e tcp.len -e tcp.payload -e tcp.analysis.retransmission -e tcp.analysis.out_of_order | Set-Content -Encoding utf8 artifacts/packet-diagnostics/bless-test-inbound-tcp.tsv
python scripts/packet-diagnostics/analyze-wire.py --input artifacts/packet-diagnostics/bless-test-inbound-tcp.tsv --exe 'C:\Games\Bless Reforged\Main.exe' --output artifacts/packet-diagnostics/bless-test-wire-new --utc-offset-hours 3
python scripts/packet-diagnostics/summarize-wire-kill.py --folder artifacts/packet-diagnostics/bless-test-wire-new --victim ChuinonVN --killer Raigor
```

The analyzer refuses an existing output directory. Final validation: ten decoder tests (including two captured combat vectors) and six TCP reassembly tests pass. Reassembly tests cover reordering, duplicate data, conflicting overlap rejection, gaps, sequence wrap, mixed endpoints and truncated payload. Real combat regression vectors are saved in `scripts/packet-diagnostics/fixtures/c3-bless-receive.json`; they exclude login and chat payloads.
