# MuTimer 0.13.0 delivery evidence

Review build on draft PR [#2](https://github.com/NaMsHuD/mutimer/pull/2). The published 0.11.0 release and main branch remain unchanged. Windows/source review packages are stored in downloads; use **Download raw file** on their GitHub pages.

## What changed

- Replaced the old pickup controller/session with a target/request state machine; preserved filters/settings, added consecutive-sample qualification, durable retry identities, modal guards and visibility-getter diagnostics.
- Read received class/visual gear, included concealed records as Unknown, separated own gear sampling from stat availability, and reported read failures.
- Matched original installed models through observed native identities, accepted valid BMD exporter footers/signatures, cached native action clips and applied observed animation frames. Removed visible equipment/statistics from the separate preview and corrected its camera fit for wide wings.
- Added shared 5/10/15/20/Unlimited limits and distance/attributed-DPS sorting, saved collapsible Enemy Info and Desktop Notifications.
- Added strict confirmed-event PvP history (last five), restart persistence, clearing, saved popup controls and a separate native detail window. Unclassified self-deaths are detected but never recorded as PvP.

## Validation

| Check group | Result |
| --- | --- |
| Native observer/pickup models | 74/74 |
| Atomic desktop storage | 14/14 |
| Combat/audio models | 48/48 |
| Feature/event models | 24/24 |
| Pickup, class/render/pose/death/storage/asset models | 66/66 |
| Helper settings | 5/5 |
| Portable BMD and five actual supplied model files | 12/12 |
| Counted checks above | **243/243** |
| Browser suites | **13 passed** |
| Legacy socket transport | Passed |
| Build advisor/equipment models | Passed |
| Supplied data audit | 1,115 geometry files decoded, 2 rejected, 32 data tables excluded |
| Actual supplied-assets WebGL assembly | Eight parts rendered; different asset action/frame applied in an explicit fixture |
| Windows x64 cross-publish | Passed; self-contained .NET 10 Windows x64 package |

Browser suites: interface, compact, desktop bridge, observer, general UI, events/XP, combat, equipment, server/audio, helpers, modernization, follow-up, and rebuild. The new suite verifies limits in both UI and overlay payloads, sorting without fabricated DPS, collapse/restart behavior, rejected unclassified/non-self/duplicate deaths, rolling five records, Unknown fields and popup requests/position. Native tests also verify actual atomic history persistence. Test game data and death events are explicit fixtures, never seeded into the shipped application.

The legacy socket test project had omitted the shared configuration validator dependency; its project includes were repaired and the transport suite passed. A transient tool transport failure required retrying a command and did not change the final code or results.

Screenshot: [original client assets, fixture equipment](screenshots/supplied-client-character-0.13.0.png). This is actual browser rendering of supplied geometry/textures, not a Windows/live-character screenshot.

## Practical limits

**Actual inventory pickup remains unverified**, and confirmed collection counts are unavailable. Ordinary Space still follows the native first-slot policy, so filters cannot skip an unwanted first item. **Automatic PvP classification/kill attribution is unsupported** by the verified feed; ordinary/unclassified deaths do not populate its history. Enemy level/build attributes and attributed damage remain unavailable. Native upgrade/cloth/aura/particle shaders and exact appearance are not fully reproduced. Native Windows popup/overlay/docking/click-through/DPI/focus and long-session performance need testing on the running game.

Read the [client audit, feature details and Windows test/build instructions](client-0.13.0.md). No game executable, private configuration, crash dump or model/texture asset is bundled. MuTimer discovers and reads the connected client's installed Data folder.

## Packages

- `downloads/MuTimer-0.13.0-windows-x64.zip`
- `downloads/MuTimer-0.13.0-source.zip`
- SHA-256 values are in [the checksum file](../downloads/SHA256SUMS.txt).

Both ZIPs undergo CRC and content checks. The Windows build includes `death-log.js`, the generated offline renderer and all matching source Web files. The source ZIP excludes downloads, build output, dependencies and game files.

## Changed files

- `README.md`
- `docs/client-0.13.0.md`
- `docs/delivery-0.13.0.md`
- `docs/screenshots/supplied-client-character-0.13.0.png`
- `downloads/MuTimer-0.13.0-source.zip`
- `downloads/MuTimer-0.13.0-windows-x64.zip`
- `downloads/README.md`
- `downloads/SHA256SUMS.txt`
- `scripts/bmd-checks/BmdChecks.csproj`
- `scripts/bmd-checks/Program.cs`
- `scripts/compact-ui-checks.cjs`
- `scripts/followup-ui-checks.cjs`
- `scripts/modern-checks/Program.cs`
- `scripts/modern-ui-checks.cjs`
- `scripts/native-checks/NativeChecks.csproj`
- `scripts/native-checks/Program.cs`
- `scripts/observer-checks/ObserverChecks.csproj`
- `scripts/rebuild-ui-checks.cjs`
- `src/MuTimer.Desktop/BlessProcessClient.cs`
- `src/MuTimer.Desktop/BmdAssets.cs`
- `src/MuTimer.Desktop/CompanionConfig.cs`
- `src/MuTimer.Desktop/DesktopCompanions.cs`
- `src/MuTimer.Desktop/MuTimer.Desktop.csproj`
- `src/MuTimer.Desktop/OpponentObservation.cs`
- `src/MuTimer.Desktop/PickupEngine.cs`
- `src/MuTimer.Desktop/PickupSession.cs`
- `src/MuTimer.Desktop/PickupViewport.cs`
- `src/MuTimer.Desktop/Program.cs`
- `src/MuTimer.Desktop/RenderModelObservation.cs`
- `src/MuTimer.Desktop/Web/app.js`
- `src/MuTimer.Desktop/Web/bmd-viewer.js`
- `src/MuTimer.Desktop/Web/character-host.js`
- `src/MuTimer.Desktop/Web/character-viewer.js`
- `src/MuTimer.Desktop/Web/character.html`
- `src/MuTimer.Desktop/Web/death-log.js`
- `src/MuTimer.Desktop/Web/helpers-ui.js`
- `src/MuTimer.Desktop/Web/i18n.js`
- `src/MuTimer.Desktop/Web/index.html`
- `src/MuTimer.Desktop/Web/index.template.html`
- `src/MuTimer.Desktop/Web/player-table.js`
- `src/MuTimer.Desktop/Web/premium-model.js`
- `src/MuTimer.Desktop/Web/premium-ui.js`
- `src/MuTimer.Desktop/Web/premium.css`
- `src/MuTimer.Desktop/WorldObservation.cs`
- `src/MuTimer.Desktop/XpOverlay.cs`
