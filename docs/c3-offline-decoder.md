# Bless C3/C4 offline receive decoder

**Real-traffic update:** [the supplied bless-test.pcapng analysis](bless-test-wire-capture.md) successfully decoded all 101 C3 and one C4 frames, with zero checksum failures or counter discontinuities. It also documents the Raigor/ChuinonVN death-ID match. The missing-capture limitations below describe the initial synthetic-only stage and are superseded for this supplied capture. The decoder now has ten tests, including captured combat regression vectors.

Investigation date: 14 October 2026. Supported Main.exe SHA-256: `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`.

## Result and limits

Recovered the exact-build receive decoder's block operations and key initializer through static disassembly. Added `scripts/packet-diagnostics/decode-c3.py`, which reads complete inbound wire frames from a local text/JSONL file, decrypts C3/C4, reconstructs C1/C2, and reports opcode counts, rejected inputs and counter discontinuities. It also passes through plaintext C1/C2 frames.

Nine offline tests pass, including 512 synthetic block round trips, 18 synthetic frame reconstructions, malformed input/checksum rejection, counter wrap/gap accounting, output overwrite refusal, and wrong-build rejection. Synthetic fixtures use inverse modular equations and an independently written bit packer. They are not recorded server traffic and cannot prove end-to-end wire compatibility. No `.pcap` or `.pcapng` was found in the workspace. The original 33-second capture is required for real-traffic validation; a summary of frame counts is insufficient.

The existing 34,628-frame dispatcher recording already contains decoded data. Its reconstructed C1/C2 headers do not retain the original wire header, so we cannot retrospectively label which records were originally C3 from that file alone. Do not count plaintext passthrough as C3 decryption validation.

No process attachment, game patch, packet transmission, server scan or backend discovery was performed. This development tool is separate from the production app and release archive.

## Static evidence

| Address | Observed behavior |
| --- | --- |
| `0064a758`–`0064a785` | C3 strips the two-byte header; C4 strips the three-byte header |
| `0064a788` / `0064a795` | Uses receive context `05ae90d8`, calling `004203b0(output, payload, length)` |
| `004203b0` | Advances input by 11 bytes and output storage by 8; calls `00420540`; returns negative on a failed block |
| `00420540` | Unpacks four 18-bit values; reverses chained XOR; performs unsigned 32-bit multiply/modulus and XOR to recover four little-endian words |
| `00420659`–`0042069b` | Decodes block length using XOR constant `3D`; verifies XOR checksum seeded with `F8`; checksum mismatch returns -1 |
| `0064a7a2` / `0064aec0` | Compares decoded first byte with receive-counter state; later advances that state |
| `0064aed3`–`0064af2b` | Replaces the decoded counter with a reconstructed C1 or C2 header/length |
| `0064af49` | Calls receive wrapper `00677710` |
| `00681ff7` / `00681ffc` | Initializes receive context through `0067d850` |
| `0067d850` | Stores four moduli at context+04, four decryption multipliers at +24, four XOR values at +34 |

The tool extracts these initializer instructions from the file only after verifying the entire executable hash and the exact instruction pattern. No key file, login credential, live process memory or session secret is needed for this recovered initializer. Whether other runtime paths overwrite its state remains unverified against actual wire data.

The structure matches the modern SimpleModulus family described by OpenMU's [base implementation](https://github.com/MUnique/OpenMU/blob/master/src/Network/SimpleModulus/PipelinedSimpleModulusBase.cs) and [decryptor](https://github.com/MUnique/OpenMU/blob/master/src/Network/SimpleModulus/PipelinedSimpleModulusDecryptor.cs), but the recovered receive constants differ from its public default client decryption key. This is further evidence against assuming default OpenMU cryptographic settings.

Disassembly artifacts are under `artifacts/packet-diagnostics/`: `c3-receive-disassembly.txt`, `c3-decoder-disassembly.txt`, `c3-context-references.txt` and `c3-key-setup-disassembly.txt`. The helper `inspect-c3-xrefs.py` finds mov-ECX references to the receive/send contexts without executing the client. Reference search is limited to that immediate-instruction form, not a comprehensive call/data-flow analysis.

## Usage

From the nested repository root, with a working Python 3 installation:

```powershell
python scripts/packet-diagnostics/check-c3.py 'C:\Games\Bless Reforged\Main.exe'
python scripts/packet-diagnostics/decode-c3.py --exe 'C:\Games\Bless Reforged\Main.exe' --input artifacts/inbound-wire.jsonl --output artifacts/inbound-decoded.jsonl
```

Input is one full inbound MU frame per line, either a hexadecimal string or a JSON object with a `hex` string. It must already be direction-separated and TCP-reassembled. Ethernet/IP/TCP headers, retransmissions and partial/coalesced frames must be handled before this stage. Do not give this tool the pcap binary directly. It does not unwrap authenticated Bless outer records.

Output contains the reconstructed hex, original wire header, opcode, decoded counter when present, and counter-discontinuity annotations. Rejected records contain the input line number and error. The command prints summary counts to stdout, exits 1 if any frame was rejected, and refuses to overwrite existing output. Initial counter is unknown; subsequent counters wrap at 255. A gap can reflect incomplete capture, stream mixing or bad decoding and is not proof of server/network packet loss.

The decoder is deliberately stricter about malformed lengths and short interior blocks than unchecked native memory handling. It does not emulate error recovery or turn malformed input into accepted data. The block checksum validates corruption detection, not cryptographic authenticity.

## App integration gate

Before relying on a passive wire feed, validate C3 frames from the actual client session and compare reconstructed frames/opcode counts with the established dispatcher evidence. Report checksum failures and counter gaps separately. Continue validating each combat/resource field against the exact Bless handler; decryption alone does not prove attacker identity or standard OpenMU field semantics. See [the protocol comparison](openmu-protocol-comparison.md) and [controlled-hit evidence](hour-combat-capture.md).
