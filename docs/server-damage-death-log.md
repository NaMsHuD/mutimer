# MuTimer 0.13.8 — server damage and observed damage

Death records now retain the received DC damage packets for the victim, separately from the client's resource changes and floating numbers. This fills the previous logger's missing server-hit information without assigning those hits to an unproven individual attacker.

## What is filled

- Exact unsigned 32-bit HP and SD damage fields from the verified 14-byte C1/DC layout. The victim ID is masked with 7FFF; damage uses low BE16 at 5/6 and high BE16 at 10/11, and SD uses 8/9 plus 12/13. The original flags are retained.
- The last received server hit before the death, its packet category/display flags, and its time relative to the death packet. This is a temporal last hit, not a claim that a specific packet is the killing blow or belongs to the named killer.
- Captured server HP/SD totals and individual samples from up to the preceding five seconds. Only the death victim's damage is included. Bounded or startup windows are labeled partial. At most 200 samples are saved per death; totals cover the retained samples.
- Separate observed HP/SD decreases and floating numbers. Resource decreases are summed separately from floating numbers; neither is added to server totals. Server amounts need not equal observed resource decreases, and visual effects may duplicate a displayed number.
- The skill ID in the death packet. A skill name is not invented from the number.
- The attacker's base class family and last client-observed tile distance when a fresh stable read agrees with both the decoded killer ID and decoded player name. This uses the existing double-read character table, with no extra process-memory reads. Observations expire after 1.5 seconds, and ambiguous IDs or mismatched names supply no class/distance. Coordinates remain observations, not exact server positions at the instant of the kill.
- When at least three source-bearing skill-animation messages span at least one second in the five-second window, the killer's observed message count, span and rate. Source IDs come from decoded 19/1E packets. Multiple targets, skills and delivery timing can affect this rate: it is explicitly **not the game's attack-speed stat**, a hit count, or per-hit ownership.

## What is still unavailable

The validated incoming packets/character layout do not currently provide the attacker's actual attack-speed stat, level or defense. These remain null in stored data. The popup explains unavailable fields together instead of filling its main lines with repeated Unknown values. The selected character's attack speed, level or defense are not substituted for the attacker's.

Old records have no retained DC packet history and cannot be retroactively filled from resource changes or a screenshot. New records receive the enrichment while packet reading is enabled. A missing server sample is shown as not captured, not fabricated as zero damage.

## Presentation and persistence

The existing kill/death popup uses one shared formatter, shows server and client data in separate sections, and limits displayed detail rows while retaining bounded samples/totals in app storage. A late memory observation can add resources to the same packet record. An already open popup refreshes its text after that merge without creating another notification or restarting its lifetime.

The previous five-record history limit and manual logging/capture/popup/sound controls remain. Actual attack speed is displayed only from an explicitly verified source; observed skill-message rate has its own field and label. Map/session/respawn changes clear damage and cadence evidence. The victim's buffered damage is removed after its death snapshot, preventing a second life from inheriting the earlier damage history.

## Validation

Only offline checks were performed for this update; the running game was not queried, attached, launched, or captured. The native reader replayed the supplied capture file and again matched all 2,382 MU frames. The Raigor death now contains one victim DC packet: **2,283 HP damage, 2,790 SD damage, normal category, 351 ms before death**, and death skill ID **14**. The capture alone has no fresh client-table snapshot, so its replay correctly leaves class/distance unavailable and has insufficient animation samples for a cadence estimate.

Generated examples: `artifacts/packet-death-0.13.8-example.json` and `artifacts/packet-death-0.13.8-preview.txt`. These are derived offline artifacts, not new live observations.

Checks: 37 packet/formatter checks, 18 death-model checks, headless UI persistence/merge tests, and desktop/native model regression checks. Tests cover high damage words, flags, excluding other victims, stale/wrong-name actor snapshots, unknown layouts, bounded/truncated data, map reset, cadence labeling, and preserving server data when memory observations merge. Release build has zero warnings/errors. Live validation of the newly enriched log is deferred until the user is ready.
