# MuTimer 0.13.7 — built-in packet tracking

MuTimer reads the selected game's inbound network traffic directly through the installed Npcap driver, reconstructs TCP/MU frames and decrypts the verified October client protocol inside the app. Wireshark, tshark, Python and a separate recorder do not run as part of this feature. Npcap is a system driver dependency; it is already installed on the development/user machine. It is not bundled or installed automatically.

## Use after the current event

1. Extract the new build into its own folder and open MuTimer when ready to test it.
2. In Settings, select your running Bless client and choose **Start watching**.
3. In Combat, open **Kills and deaths** and enable **Read game packets in MuTimer**. This also enables history saving. Capture is off by default and your choice is saved.
4. Wait for the status to show **Reading game packets**. A stream baseline is needed before events can be used.
5. Enable **Show Death Popup Automatically** and **Notification sound** if wanted. The popup also supports a confirmed outgoing player kill. Automatic popups respect notification enablement, mute and quiet hours; manual history clicks remain available.
6. Turn packet reading off or stop watching the client to stop capture. After a capture error, toggle it off and on to establish a fresh baseline.

The panel keeps the latest five kill/death records in normal app storage. Clicking one opens the existing detailed popup. Clearing history removes those records. Raw network captures, chat and credentials are not written to disk by the live feature.

## Identity and coverage

- A self death must contain the selected hero's ID in C1/17's victim field, agree with fresh read-only world context, and use the current session/map baseline.
- A killer name is used only when the packet's killer ID matches a recent decoded C2/12 character entry. Nearby names and timing do not supply an attacker ID. Missing/stale names remain **Unknown**.
- An outgoing player kill requires the selected hero ID in the killer field and a recent decoded character identity for the victim. Unknown targets may be monsters and do not generate player-kill notifications.
- Name mappings reset on reconnect/session/map changes and relevant world packets, expire after 20 seconds, and are invalidated by viewport-removal records. Every C2/12 character entry is parsed with its 36-byte base and declared visible-effect byte count. The app commits no names unless the complete packet has a valid length and structure. The first appearance byte also supplies a base class family when its value is in the validated range. Missing or stale entries still leave identity unknown.
- Starting mid-session cannot recover earlier viewport/name packets. Capture errors do not silently fall back to proximity-based identity.
- Memory-observed and packet-observed versions of the same self death within 1.5 seconds merge into one history record. Packet identity is preserved and resource observations can enrich it. The memory popup waits briefly for that enrichment.
- No individual DC damage frame is assigned to an attacker. Per-attacker DPS, proc rules and unvalidated HP/SD layouts are not promoted to verified data.

The live reader selects the established IPv4 connection owned by the selected PID. If there are no connections it waits; if there are multiple it pauses rather than choosing a possibly unrelated connection. It follows connection changes and filters to the exact inbound four-tuple. Ethernet, up to two VLAN tags, IPv4 raw and IPv4 loopback formats are handled. IPv6, IP fragments and other adapter formats are not supported in this version.

TCP retransmissions are deduplicated, bounded reassembly handles ordinary out-of-order delivery, and three adjacent valid MU frames establish synchronization. Initial skipped bytes are counted. Conflicting overlaps, persistent byte gaps, checksum/framing errors, encrypted-counter gaps, capture-driver drops or buffer exhaustion stop attribution and show a status error. Visible counters distinguish frames, encrypted frames, duplicate bytes, synchronization skips, counter gaps, driver drops and interface drops. These do not measure upstream/server loss.

The decoder requires the full October 13 executable hash `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`. No debugger, injected code, process writes or packet-transmit API is used by the packet feature. The existing normal watcher supplies fresh hero/map context through read-only observations.

## Validation

The production C# reader opened the supplied `bless-test.pcapng` directly through Npcap and parsed the Ethernet/IP/TCP data itself. Its reassembled/decrypted **2,382 MU frames** exactly match the independently validated offline analysis, including all **101 C3 and one C4** frames and the named Raigor death. See [the source evidence](bless-test-wire-capture.md). That saved-file replay does not interact with the running game.

The later five-minute passive replay validates all 268 captured C2/12 packets,
including 53 multi-entry packets and 1,089 total character entries. It recovers
fresh packet identities for 9 of 10 recorded self-deaths. Multi-entry, optional
trailing-zero, truncation and packet-derived class cases are covered by the
packet checks. Unknown/unconfirmed death records continue to pass desktop
storage validation; a null class does not cause popup formatting to throw.

A later five-minute passive gameplay run reused the production Npcap reader,
decoder and tracker in the diagnostic recorder. It decoded 18,749 frames,
including 2,398 encrypted frames, with no reported driver/interface drops or
encrypted-counter gaps. The game remained responsive. No debugger, hook,
injection, game write or game input was used. The full character-entry parser
was then validated by offline replay of that completed capture.

Offline regression commands from the repository root:

```powershell
dotnet run --project scripts/packet-checks/PacketChecks.csproj -- 'C:\Games\bless-test.pcapng'
node scripts/packet-death-model-checks.cjs
node scripts/packet-ui-checks.cjs
```

The optional developer `--live-smoke` check must not be run while live testing is paused. The feature uses the documented [Npcap capture API](https://npcap.com/guide/wpcap/pcap.html) and the Windows [PID-owned TCP table](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable).
