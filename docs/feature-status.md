# Feature status

Status at China#1 0.2.0 review build. “Implemented” describes source/build behavior; it does not imply live-game verification.

| Area | Status | Evidence and limits |
|---|---|---|
| New architecture | Implemented | Separate core, Windows integration, desktop presentation, tests, and data directories. No dependency on the MuTimer assembly. |
| New interface | Implemented; browser verified | Responsive rail, overview, Enemy Info, loot, events, character, settings, accent, collapsible sections, reduced motion, and high-DPI manifest. Native WebView/WPF behavior awaits Windows testing. |
| Exact client compatibility | Implemented; static-client verified | Both supplied SHA-256 values, PE image sizes, and loaded death-handler proof bytes pass. The October update uses an explicit non-uniform address map. |
| Own character | Implemented; fixture verified | Nickname, class, level, XP, and world position use independent stable reads. Live Windows verification pending. |
| Own stats | Implemented; fixture verified | Base attributes and HP/MP/AG maxima have an independent observation state. Live Windows verification pending. |
| Own equipment | Implemented; fixture verified | Twelve local records plus damage, defense, speed, requirements, bonus stats, available points, and attack/magic speed decode independently. Dynamic samples are rejected. Live Windows verification pending. |
| Enemy Info | Partially implemented; fixture verified | Received nickname, class bits, position/distance, visual gear types, and HP/mana cache values are supported. Cache age is unknown. Enemy level, base attributes, SD, full inventory, and gear score have no verified source. |
| DPS | Implemented as observed estimate; fixture/browser verified | Fresh outgoing damage visuals are deduplicated before the 30-second and session trackers consume them. Type breakdown, reset, projection, and native overlay are included. It is not server-authoritative and requires live tuning. |
| XP tracker | Implemented; fixture/browser verified | Active-time session and rolling rates exclude gaps over five seconds, reset on character/session change, calculate ETA, and feed a native overlay. |
| Stats build | Implemented; fixture/browser verified | Observed stats and local gear fields feed the migrated class formulas and next-100-point comparisons. Hidden server modifiers remain outside the estimate. |
| PvP deaths | Unavailable | The supplied feed proves local death state but not killer, final hit, skill, or PvP cause. No record is fabricated from proximity. |
| Ground loot | Implemented; fixture verified | Stable ground identifiers, names, levels, visibility, positions, distance, and migrated valuable filters. |
| Auto-pickup input | Disabled in 0.2.0 | The planner validates stable targets, native first-drop ordering, radius, filters, retries, and confirmation semantics. Windows input is disabled until a live test proves dispatch and inventory confirmation. The UI says “Detection only.” |
| Character preview | Dockable unavailable-state window | Authentic extracted files are excluded from the repository/package. Full live appearance and animation mapping are not yet proved, so no generic model is shown. |
| Event schedule | Implemented | Riga schedule, next-event UI, persistent notification ledger, configurable lead/duration/opacity, and native popup test. Custom audio and live Windows popup placement remain pending. |
| Boss timers | Implemented; fixture/browser verified | Search, per-server kill recording, atomic persistent history, undo, interval/window countdowns, and reminders use the canonical catalogue. Missing daily schedule times remain explicitly unknown. |
| Enemy overlay | Implemented; Windows pending | WPF topmost window, click-through mode, opacity, position persistence, limits, name toggle, and distance/DPS sorting. Multi-monitor UI remains pending. |
| XP/DPS overlays | Implemented; Windows pending | Separate WPF topmost, click-through metric windows use native tracker state. Window behavior still requires a Windows run. |
| Storage | Implemented | Validated settings, atomic replacement, backup, and archive of invalid JSON. Notification delivery keys persist separately. |
| Public character profile | User-initiated link only | Opens the official page for a received name in the normal browser. China#1 does not automate Cloudflare-protected pages. |

The next live-test gate is Windows execution with the updated supplied `Main.exe`. Results from that gate must determine whether input dispatch and native character rendering can be enabled; source compilation and fixtures alone are insufficient.
