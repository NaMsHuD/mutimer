# MuTimer — Asgard / English

Windows 11 desktop boss timers, grouped by spawn location. The configured list contains **29 boss types, 81 location entries and 23 locations**.

**0.13.9 working build:** adds a separate quest tracker with the official 419-quest catalogue, live credited kill counters, rewards, location hints, next quest, kills/minute, ETA and a native quest overlay. Progress is stored per realm and character. The new system-message reader passed a local read-only test (644 to 665 / 700, zero read errors); no packet capture is needed. The current release also maps the deployed Asgard slots as Main/Sub12/Sub13, removes Lucky of the Day, gives every text/number/select field a complete control surface, and restores installed-file equipment rendering when native render parts are incomplete. A live read-only check resolved ChuinonVN's two weapons, five body pieces and wings into eight textured BMD parts. Native enhancement shaders remain unavailable. See [setup and verification](docs/quest-tracker.md).

**0.13.8:** the death log now keeps exact server HP/SD damage separately from observed resource changes and floating numbers, with the latest received hit, captured five-second totals and death skill ID. Fresh identity-matched client data can fill attacker class family and observed distance. Source-bearing skill-message cadence is labeled separately from the actual attack-speed stat; unavailable stats are not guessed. See [damage logging and validation](docs/server-damage-death-log.md).

**0.13.7:** opt-in packet capture and C3/C4 decoding run inside MuTimer using the installed Npcap driver, with no external capture application. Combat records named self deaths and confirmed outgoing player kills, merges duplicate memory observations, and offers optional popups/sound. Unknown identities stay Unknown. Full saved-capture replay passes; live gameplay testing is deferred until after the user's event. See [setup, evidence and limits](docs/packet-kill-tracking.md).

**0.13.5 working build:** Saves observed self-deaths with HP/SD and recent damage observations, with a manual PvP confirmation action. Unknown killer, damage given, exact final hit, and defense are explicitly left unknown. Character appearance refreshes now keep the previous model visible until the replacement is ready. See [0.13.5 changes and limits](docs/client-0.13.5.md).

[Download MuTimer 0.13.9 for Windows](downloads/MuTimer-0.13.9-windows-x64.zip) · [Source ZIP](downloads/MuTimer-0.13.9-source.zip) · [SHA-256 checksums](downloads/SHA256SUMS.txt)

Offline lottery, crafting-rate and RNG findings are documented in [the research report](docs/lottery-mix-rng-investigation.md). The research tools inspect local files and saved captures; no server-side odds modification is implemented.

**0.13.0 supplied-client review (historical):** read received class and visible gear, matched original client models and observed animation frames, added shared nearby-player limits and collapsible Enemy Info/notifications, and implemented persistent confirmed-event death history with a floating detail window. Actual inventory collection, exact appearance and native Windows behavior remain unverified. Automatic PvP death classification and unavailable enemy build statistics are unsupported. Read the [client guide](docs/client-0.13.0.md) and [delivery evidence](docs/delivery-0.13.0.md) for the review build.

**0.12.0 review build:** persistent Appearance/effect presets and scaling, a separate dockable character companion, configurable desktop popups with multiple warning times/repeats/quiet hours, permitted received-name controls, global shortcuts and stronger pickup policy/timing/diagnostics. Existing data and features remain. Exact MU equipped visuals, the game's hidden identities and live Windows pickup are not claimed. See [modernization guide](docs/modernization-guide.md) and [audit](docs/modernization-audit.md).

**New in 0.11.0:** clip-inspired charcoal/violet menu, animated navigation brackets and switches, circular opacity controls, Ctrl+K tool search, editable accent color and movable 3D class preview with orbit/zoom and validated local OBJ import. The preview is an illustrative mannequin, not your actual equipped MU character. See [menu and character preview](docs/menu-and-character-preview.md).

**New in 0.10.1:** compact dark-violet interface, dark custom Windows title bar, persistent connected-server/version display and four directly visible WAV/MP3 import buttons. Pickup distinguishes vertical attack animation from walking and retains ground diagnostics while moving. Added an optional received-opponent-data check; real hidden names and enemy HP/SD overlays remain unverified. See [compact UI and pickup](docs/compact-ui-and-pickup.md).

**New in 0.10.0:** automatic equipped-item/ancient-option and supported buff activity reads; gear-aware PvE/PvP comparisons using allocated plus available points; corrected native pickup viewport/range checks and retained foreground diagnostics; independent alert sounds; separate Asgard Main/Sub12/Sub13 timers; expanded map labels and refreshed terrain. Full combat effect decoding and item-specific pickup remain incomplete; live Windows behavior needs testing. Read [automatic gear, pickup and server timers](docs/automatic-gear-and-pickup.md).

**New in 0.9.1:** removed Quest Helper, improved the minimap with high-DPI rendering, crisp terrain contours and up to 10 position updates/second, and added automatic Space pickup input observation and diagnostics. Enable pickup in the app after disabling the game's collector; you do not press any keys yourself. The native Space handler still targets the first drop, so ordinary loot can block valuables. Read [loot and minimap](docs/loot-and-minimap.md) for setup, findings and live-test limits.

**New in 0.8.2:** Dungeon map identification works without readable map text, and missing coordinates no longer discard stable death states. Pending part selection is visible in Mobs/History, with X/Y in review. Settings has live Dungeon observations and a copyable diagnostic report for missed kills. The actual Bless Dungeon 1/2 boundary still needs verified deployed assets or spawn coordinates; see [Dungeon detection](docs/dungeon-detection.md).

**New in 0.8.1:** DPS captures nearby mobs continuously by default, with independent current-target and overall counters. The Arkania Worm-specific mode and server DPS label are removed. Early-hit ordering, moving-mob matching and final-hit retention are corrected. See [nearby-dps.md](docs/nearby-dps.md). The Russian interface, stable source deletion, overlays and prior timer features remain.

**New in 0.5.0:** separate Mobs, Events and XP views; six configurable event schedules; class-aware Blood Castle/Devil Square entry estimates; observed Chaos Castle floors; public boss/event announcements; measured XP/hour and one-hour projections; custom WAV notification sounds; a taskbar/tray logo; and **Created by namshud** in the footer. See [events-and-xp.md](docs/events-and-xp.md) for schedules, entry rules, source conflicts and observation limits.

## Run

Extract the complete Windows ZIP and open **MuTimer.exe**. The package includes .NET. Microsoft Edge **WebView2 Evergreen Runtime** is required and normally present on Windows 11; if missing, use Microsoft's official WebView2 installer. This is an unsigned build. Native launch and tray behavior need testing on Windows; the build and interface checks run in Linux.

Select a location, then a boss, and record a kill. Closing the window hides it to the tray and keeps reminders running; choose **Quit** from the tray menu to stop it. Timers, settings and backup files live in `%LOCALAPPDATA%\MuTimer`.

**Storage fix in 0.4.1:** the watcher waits for native save verification. Settings shows the underlying error and offers retry, validated backup recovery, or an explicit fresh start that archives both original state files first. See [storage-recovery.md](docs/storage-recovery.md). Quit the older app from its tray before opening the update; existing timers are retained automatically when valid.

## Location rules

- Maps are grouped alphabetically, with natural part numbering. Within a map, shorter configured intervals come first.
- Dungeon **1 and 2 each have two Ancient Lord E timer slots and one Ancient Lord D timer**. A second observed E death on the same server and in the same part fills E timer 2 while timer 1 is active. The user confirmed that their split differs from the reference Dungeon/Dungeon2/Dungeon3 warp sections; those labels do not determine the timer parts.
- Other Dungeon bosses remain under the general Dungeon heading. Their parts were not supplied.
- The user confirmed Ancient Lord A's unnumbered Land of Trial means **Land of Trial 1**.
- Condor Beast uses the supplied **approximate 3–7 hour window**. Window opening/closing never asserts a confirmed spawn.
- Asteroth is **Daily**, with its exact spawn time unknown. No kill-relative 24-hour countdown is invented.
- `~` and the supplied Pyrelord/Sea Shogun uncertainty markers are retained. No numeric probability is inferred.
- Ragehorn `1.3h` equals **1 h 18 min**.

Existing compatible timer timestamps retain their saved rule snapshots. Older undivided Dungeon E/D records are preserved for review, rather than copied into both new parts. Exports retain the original older state. Unsupported or damaged saved data is not overwritten.

**Version 0.4 observes the installed Bless client through read-only process observations. Version 0.9 optionally sends normal Space key input when explicitly armed.** Start the game, then use Settings → Refresh list → select Main.exe → Start watching. Star bosses and enable sighting notifications/beeps. The watcher uses fields recovered from the supplied executable; it requires no game socket or client rebuild. A previously observed living monster must enter an explicit death state to start its timer. Disappearance never counts as a kill. Different executable builds are rejected.

See [automatic-detection.md](docs/automatic-detection.md) for Windows instructions and [binary-analysis.md](docs/binary-analysis.md) for decompilation evidence. Live Bless behavior and Windows launch remain untested. Polling can miss transitions, and coverage is limited to state this client receives; realm-wide 100% detection needs a server feed. Automatic timestamps are local observation times. Dungeon part boundaries are unverified, so Dungeon Ancient Lord deaths preserve their timestamp in History until you choose a part. Map timers represent the latest observed kill, not every independent spawn instance.

## Development

Install the pinned .NET SDK **10.0.401**. The UI has no framework or runtime package dependencies. WebView2 SDK **1.0.4258.31** is pinned in the desktop project.

```sh
python3 scripts/build-catalogue.py
python3 scripts/sync-web.py
dotnet build src/MuTimer.Desktop/MuTimer.Desktop.csproj -c Release
```

On Windows:

```powershell
dotnet run --project src/MuTimer.Desktop/MuTimer.Desktop.csproj
```

Linux cross-publish:

```sh
bash scripts/publish-windows.sh
```

Browser regression checks use Node with Playwright (validated here with 1.57.0) and Chromium. Run `node scripts/ui-checks.cjs` (set `MUTIMER_CHROMIUM` if Chromium is not at `/usr/bin/chromium`). After that, run `dotnet run --project scripts/state-checks/StateChecks.csproj -- artifacts/UI-state.json` for persistence and reminder checks using the actual interface's state. Observer checks: `node scripts/observer-ui-checks.cjs` and `dotnet run --project scripts/native-checks/NativeChecks.csproj`. The native checks exercise the actual-build layout and death state machine with synthetic memory fixtures; they do not validate live Windows process reads. The retained `scripts/observer-checks` suite tests the legacy reference-client socket adapter.

Run `node scripts/desktop-bridge-checks.cjs` for the Windows host handshake and storage recovery interface. Native storage checks use the same DesktopStateSession class as the desktop host.

Run `node scripts/events-ui-checks.cjs` for Events/XP behavior, and `dotnet run --project scripts/feature-checks/FeatureChecks.csproj` for exact-build player/notice parsing, event reminders and WAV validation. These use fixtures; live Windows/Bless operation remains untested.

For gear, DPS and overlay features, run `node scripts/combat-ui-checks.cjs`, `node scripts/build-model-checks.cjs` and `dotnet run --project scripts/combat-checks/CombatChecks.csproj -c Release`. The last optionally accepts a path to a real MP3 fixture. Native WPF overlay and playback require Windows testing. Run `node scripts/interface-checks.cjs` for language roundtrip, stable source deletion during refresh, fixed navigation, nickname protection and quality-of-life actions.

The canonical configuration is `data/user-boss-list.txt`; `data/boss-catalogue.json` and the embedded UI catalogue are generated from it. The earlier research catalogue is retained for migration metadata. No live spawn rules were independently verified during this UI change.

Core client checks: run `dotnet run --project scripts/native-checks/NativeChecks.csproj -c Release`. These cover the retained monster observer, explicit death state machine, active-view gating, player/opponent observations, equipment, buffs, server parsing and notifications.

For 0.10.0 gear and server/audio flows, also run `node scripts/equipment-ui-checks.cjs` and `node scripts/server-audio-ui-checks.cjs`.

Run `node scripts/compact-ui-checks.cjs` for the 0.10.1 compact layout, directly visible imports and persistent server badge.

Run `node scripts/menu-preview-checks.cjs` for the 0.11.0 reference-style menu and 3D preview: search navigation, saved accent, opacity dials, orbit/zoom, draggable panel, class selection, local OBJ validation, reduced motion and compact/Russian layouts.
