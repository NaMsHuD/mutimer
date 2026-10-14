# One-hour combined capture — 14 October 2026

Later, separate wire validation: [bless-test.pcapng](bless-test-wire-capture.md) decrypted all 102 encrypted inbound frames and matched a death at 21:51:22.250 to Raigor using decoded name/ID mappings and the death packet. This is a different session from the ZalupaEgor test below, with different object IDs.

The user requested a one-hour check including combat logs and the earlier investigation scope. The combined capture for **PID 27652 / ChuinonVN / hero ID 19127** was **stopped at the user's request before the hour completed**, after recording the controlled player-hit phase.

**Run start:** 18:15:55 Europe/Riga. **Stopped:** 18:33:45 Europe/Riga. **Attached duration:** 1,070.737 seconds (17 minutes 50.737 seconds). The final summary is cancelled/partial; no completed-hour result is claimed.

Saved capture directory: `artifacts/packet-diagnostics/hour-27652-full-2/`. The recorder has exited. The former recorder PID and paths are saved in `artifacts/packet-diagnostics/active-capture.json` and `hour-27652-process-2.json`; console logs are `hour-27652-2.stdout.log` and `hour-27652-2.stderr.log`. Preparation is `hour-27652-preparation`; the short validation is `hour-27652-revalidation-2`.

## Final partial-run result

**34,628 decoded frames saved:** 33,582 C1 and 1,046 C2. **35,990 combat/watcher records saved.** There were zero read failures, invalid frames, queue drops, writer omissions, shutdown omissions, application exceptions forwarded, thread-coverage failures, or restore failures. All received-frame calls returned through the fallback address `00677983`. There were 11,956 successful high-address frame copies. Detailed opcode counts are preserved in `summary.json`, including `DC=943`, `17=1,847`, and `F7=6,875`.

The observer saved 9,822 combat samples, 935 world-context/player-map samples, 1,015 nearby-target damage events, 1,662 client-event publications, two unclassified self-death observations, 984 player/equipment/stat observations, seven parsed public notices, plus other snapshots/poses/status records. These are record counts, not independent-hit or kill totals.

Cleanup restored the debug registers and detached with zero reported failures. The user was leaving the game, so the in-world postflight could not find a stable hero and the unchanged summary records `targetHealthy=false` with `Postflight health check failed: Stable hero identity is unavailable.` This is a failed in-world health assertion, not proof of a new crash. A separate read-only Windows query at **18:34:25 Europe/Riga** succeeded and confirmed **no debugger attached to PID 27652**; `detach-verification.json` records it. No diagnostic process remained running.

The first attempt at `hour-27652-full` was stopped cleanly after 215.182 seconds because its frame reader rejected many buffers. It saved 9,060 frames and 9,066 combat/watcher records, but had 9,001 read omissions plus one shutdown frame. Its cancelled summary and healthy postflight remain preserved. It is **not** a completed or adequate one-hour result.

Main.exe's PE characteristics are `0123`, including `LARGEADDRESSAWARE`. The original diagnostic reader incorrectly rejected addresses at or above 2 GiB. The corrected reader accepts unsigned x86 addresses up to the four-GiB boundary without allowing range wrapping. It separately records read-failure reasons/examples and counts copies involving addresses above 2 GiB.

The repeat ten-second live validation saved **886 frames (866 C1, 20 C2)** and **421 combat/watcher records**, with **zero dropped frames, read failures, logging failures, unexpected application exceptions, or restore failures**, and a healthy game after detach. The full hour was restarted from zero after this result; it does not include time from the cancelled attempt.

First-minute verification of the corrected run: **5,744 decoded frames and 2,549 combat/watcher records saved**, with zero read/invalid/queue/writer failures. **2,185 successful copies involved addresses above 2 GiB**, confirming that the broadened unsigned address range is exercised in the live client. This is a progress sample, not the final-hour total.

## Successful live revalidation

| Evidence | Result |
| --- | --- |
| Duration | 5.005 seconds |
| Decoded frames saved | 468: 458 C1, 10 C2 |
| Receive path | All 468 returned to `00677983`, the fallback call at `0067797e` |
| Watcher/combat records saved | 214 |
| Read/invalid/queue/writer/restore failures | 0 |
| Dropped frame | 1 queued shutdown frame consumed without payload capture |
| Application exceptions forwarded | 0 |
| After detach | Same hero in world, no attached debugger, game healthy |

Opcode counts: `07=1, 13=5, 14=46, 17=54, 18=19, 19=61, 1D=12, 1E=61, 26=21, 27=30, 2A=2, 2D=1, 44=25, 48=2, 9C=24, DC=8, F7=91, FC=5`.

These are received decoded frames, not independent hit counts. The stream contained active combat traffic; the short run is a technical capture/detach validation, not a controlled no-hit baseline.

## Streams

- `frames.jsonl`: timestamp, sequence, thread, return address, header, opcode, length, flags, raw decoded payload, and observer-work timing. Full payloads are enabled while scene 5 is active, so unknown combat packets remain available for later field analysis. C3/C4 on the wire are decoded before this dispatcher observation point.
- `combat.jsonl`: 100 ms requested combat sampling, raw attribute slices, readable resources and omission reasons, HP/SD loss observations, new floating-number generations with amount/color/position/scale, nearby monster damage, self-death evidence, boss death events, per-second stable player names/object IDs, monsters, map/server context, and target selection.
- `observations.jsonl`: all other watcher publications, including equipment, ancient/Harmony/socket diagnostics, base stats, cached bonuses, attack/magic speed, readable active buffs, XP, parsed public boss/event notices, status/coverage, client snapshots and character pose.
- `progress.json` and `progress.jsonl`: per-minute packet counts, drop/error counts, logger record counts and remaining duration.
- `summary.json` and `postflight.json`: final counts, separate shutdown/read/invalid/queue/writer omissions, exceptions, restore results, observer errors, and target health after detach.

Queues are bounded; drop counts remain separate for packet records and observer records. Upstream network/server loss and packets rejected before the dispatcher remain unknown. Polling can miss transitions; unreadable or changing fields remain null. Public notices follow the existing parsed watcher feed, not a comprehensive chat log. Captured world packets remain raw evidence until their semantics are established.

## Resource uncertainty

The short sample's profile-parsed current HP was null, while its nominal maximum-HP field changed during combat. Consequently, the hour recorder additionally preserves both raw 64-byte attribute slices starting at `+1C`, with an explicit resource-layout cross-check note. SD was readable. Raw slices also preserve candidate current/maximum mana and AG words for later validation. No reinterpretation of these words is asserted without comparing decoded packets and the game display.

The October character object/type profile was corrected to `+7A` / `+80`, as proven by exact lookup functions `0069e660` / `0069e6a0`. This correction enables stable player and monster identity for the combat recorder. Other optional equipment/resource/buff formulas retain their existing validation limits.

## Player-hit evidence and stopping

Later reference comparison: [OpenMU protocol comparison](openmu-protocol-comparison.md) documents an exact match between the two self-death frames and OpenMU's C1/17 layout, whose bytes 7/8 are named KillerId. This strongly supports the ZalupaEgor killer candidate for those deaths while retaining the original capture assessment and the requirement for Bless-specific confirmation before automatic attribution.

The hour can include ordinary play plus separately marked controlled phases. Record attacker names and each phase's start/end with `--test-mark hour-27652-preparation --phase LABEL --reported-attacker NAME`. Markers include a fresh read-only snapshot and remain user-reported evidence. Attacker identity is not inferred from nearby players, floating numbers, resource changes, or timing alone.

Controlled-hit phase: the user reported **ZalupaEgor** as the attacker and said the hits were starting now. `player-hit-start` was recorded at **18:29:34.264 Europe/Riga**, and `player-hit-end` at **18:31:03.887**: an 89.623-second marked interval. The fresh snapshot on map 2 contains **ZalupaEgor = object ID 19469** and **ChuinonVN = object ID 19127**. This establishes the displayed name/object mapping and the user-reported test label, not decoded attacker semantics.

Offline interval extraction saved **740 received frames**, with **12 DC frames addressed to victim 19127**, **two 17 death frames for victim 19127**, and **two matching self-death observations**. Both self-death frames are `C109174AB700004C0D`: bytes 3/4 are `4AB7` = victim 19127, and bytes 7/8 are `4C0D` = ZalupaEgor's object ID 19469. This is concrete decoded evidence for the candidate identity field, but this test alone does not establish its general killer/attacker semantics; it remains an unproven object reference. The DC handler proves victim identity but does not expose a source ID. No individual damage frame is automatically attributed to ZalupaEgor.

The interval artifact is `artifacts/packet-diagnostics/player-hit-ZalupaEgor-27652/analysis.json`, with extracted packet, combat and observer streams alongside it. The snapshot reader parsed complete lines only, recorded snapshot byte lengths/any incomplete active tail, and reported zero parse errors. Markers are operator observation times for the user's reported actions, not exact server timestamps. Further semantic validation and an A/B attacker-change test remain necessary before automatic attribution.

Creating `artifacts/packet-diagnostics/hour-27652-full-2/stop.request` asks the recorder to restore registers, drain owned queued traps, detach, and write a cancelled/partial summary. Unexpected application exceptions, observer/writer errors, or unreadable process memory end the run through the same cleanup path. The final health check must confirm that the process remains healthy; successful restore calls alone are insufficient.

Validation before the corrected launch: 28 diagnostic/receipt/field/address-range checks, 53 combat/audio checks, 50 native model checks, three synthetic capture/cleanup scenarios, the repeat ten-second combined live revalidation, and a desktop build with zero warnings/errors. The later user-requested stop and independent detach query are documented above. No completed-hour or proven-attacker result is claimed.
