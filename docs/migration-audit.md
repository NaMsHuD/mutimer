# MuTimer migration audit

Audit date: 2026-10-13. Legacy source: `NaMsHuD/mutimer`, all 20 commits through `0f7df79`, the `main`, `work`, `codex/publish-0.11.0`, and `codex/overhaul-0.12.0` branches, tag `v0.11.0`, supplied client executables, analysis notes, generated datasets, and existing fixture suites.

## What the legacy project established

MuTimer contains substantial client research. The most valuable artifacts are the boss/event catalogues, class formulas, map labels and terrain data, valuable-loot identifiers, BMD decoding research, exact client hashes, native structure layouts, code-byte proofs, and tests for stable double reads. Those artifacts are evidence and migration inputs for China#1.

The following features have meaningful implementations: local timers and history, atomic storage recovery, event schedules, local character/XP reads, base-stat and resource-max reads, equipment record decoding, nearby entity observation, outgoing damage-point capture, received opponent name/class/position and visual gear observation, public notices, read-only server selection, overlay windows, notification audio, and a guarded Space-input pickup experiment.

## Failure analysis

| Area | Evidence | Root cause | China#1 response |
|---|---|---|---|
| Client updates | The old watcher accepts one SHA-256 and embeds absolute addresses across parsers. The supplied update moved code and globals non-uniformly. | Compatibility and parsing were coupled to global constants; one hash rejection disabled all automatic observations. | Explicit immutable client profiles map every address and proof. Unsupported builds do not affect offline features. |
| Automatic stats | Player identity and the full stat block were sampled as one broad operation and reported through a single error string. | A torn or temporarily uninitialized field obscured which group failed. UI retained stale state without field-level provenance. | Independent observation groups carry source, timestamp, freshness, and error state. Stable reads are bounded and retried. |
| Automatic gear | Twelve 65-byte records and changing metadata were compared as a single snapshot. | Normal durability/effect changes could invalidate the entire set; errors were nested under the player observation. | Each record is validated independently, then the complete set is committed only with stable root pointers. Gear errors are first-class. |
| Enemy statistics | The client receives nickname, class bits, position, visual item types, and HP/mana cache writes, but no verified feed for level, allocated stats, SD, full equipment, or gear score. | UI ambitions exceeded the verified received protocol. Public character pages are protected by Cloudflare and no supported server API was found. | Show received fields with exact provenance and age. Unsupported fields remain visibly unavailable. No automated protected-page access or undocumented server queries. |
| DPS | Damage is inferred from the client damage-number table and associated spatially to nearby targets. | Point reuse, polling gaps, overlapping targets, movement, and visual double-number effects can misattribute hits. | A dedicated correlator rejects ambiguous matches, resets after gaps, records confidence, and keeps observed DPS separate from server-authoritative damage. |
| PvP deaths | Hero death state is observable, but attacker/final-hit/skill metadata is not in the verified feed. | A death transition alone cannot identify a killer. | Record an unclassified death unless a verified attacker event is added later. Estimated incoming damage remains labeled as an estimate. |
| Auto-pickup | Ground loot detection worked more often than collection. The native Space handler could choose the first drop, while built-in helper state, UI focus, motion, and viewport affected input. | Detection was treated too close to success; target selection was not controlled and collection had no confirmation loop. | Separate detection, eligibility, dispatch, and confirmation. A collection is confirmed only when the same stable drop disappears within a bounded window. |
| Character preview | Earlier generic models and fixture equipment looked convincing but were not necessarily the live character. Later BMD work decoded authentic assets but live appearance remained incomplete. | Rendering and observation provenance were mixed. | Preview opens only from a live supported appearance snapshot plus authentic local files. Otherwise it explains which input is missing. |
| Architecture | `TimerWindow` owns WebView, storage, client lifecycle, audio, tray, overlays, pickup, popups, and bridge routing. Frontend behavior spans many globals. | Tight coupling made testing and recovery difficult and encouraged cross-feature stale state. | Core domain, Windows integration, application coordinator, presentation bridge, and overlays have separate boundaries. |
| Verification | Extensive fixture and browser tests pass, while documentation correctly notes that live Windows behavior was untested. | Build-time fixture success was sometimes visually easy to mistake for live support. | Verification labels are `fixture`, `static-client`, `Windows`, or `live-game`; UI exposes the same distinction. |

## Data migrated

- `boss-catalogue.json`, `event-catalogue.json`, `class-formulas.json`, `dungeon-regions.json`, and the canonical user boss list;
- valuable-loot filter names and identifiers;
- literal map names and verified structure layouts;
- two supplied client fingerprints and address evidence;
- established limits and validation rules for character, damage-point, equipment, and nearby-player structures.

Game executables, private client configuration, account data, and extracted proprietary game assets are excluded from the China#1 repository and packages.

## Deliberately not migrated as working claims

- hidden enemy identity recovery;
- enemy level/base stats/SD/full equipment/gear score;
- server-authoritative DPS, skills, final-hit attribution, or killer identity;
- authenticated server endpoints or client session material;
- generic mannequin imagery presented as a live character;
- successful pickup based only on sending a key;
- realm-wide boss deaths inferred from a local client.
