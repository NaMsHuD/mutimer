# MuTimer 0.12.1 delivery

Review update to the 0.12.0 overhaul. The published 0.11.0 release is unchanged.

## Changes and evidence

- Removed the built-in-picker toggle blocker at every pickup action gate. The supplied foreground history repeatedly hit this condition before target selection, explaining null targets/zero attempts during those samples. Target/rejection diagnostics now remain visible while action guards pause; pending requests and bounded retries prevent conflicting/endless actions.
- Replaced the default mannequin with a local WebGL asset renderer. The app discovers the connected client folder, reads standard BMD 10/12 and OZJ/OZT textures, matches observed gear against name-checked source mappings, and rebuilds when equipment/character changes. A compatible full GLB export remains supported. Nicknames come from the observed player and are projected above the head. Actual reference armor, weapon, shield and wings were decoded and rendered; no replacement game assets are bundled.
- Renamed the toggle to Player Names; added received-player distance/columns, own observed class/level summary, overlay scale/colors/blur request and native Ctrl+Alt+D. Concealment flags invalidate cached names. Monster DPS remains separate from unavailable attributed player damage.
- Added Enemy Character Details, initially collapsed, with selected-player overview and nested equipment/combat/details sections. Unknown gear stays unavailable. Optional estimates require genuinely received attributes. Table updates preserve unchanged buttons during periodic refresh, and stale selections/character visuals clear.

## Packages and validation

Windows package: `downloads/MuTimer-0.12.1-windows-x64.zip`.
Source package: `downloads/MuTimer-0.12.1-source.zip`.
Checksums: `downloads/SHA256SUMS.txt`.

Windows x64 cross-publish passed. 210 counted observer/storage/combat/feature/modernization/helper checks, six portable BMD checks and three actual reference BMD decoding checks passed (219 counted checks), plus build-model checks and twelve browser suites. Injected input executes with built-in picker ON/OFF; concurrency and pending-request races release/avoid keys correctly. A browser test renders actual textured reference BMD armor, weapon, shield and wings with a supplied idle pose, and clears them on a character change. GLB embedded-texture/animation and UI persistence/selection/concealment checks also passed. These are automated/reference tests, not gameplay claims.

Quit the older app from the tray. Extract the **entire** Windows ZIP and run `MuTimer.exe`; .NET is bundled and Edge WebView2 Runtime is required. Start watching the same supported Bless client. The character window then looks beside that Main.exe for its Data folder. Use Game files for direct loading, or GLB pack for your authorized exports. Existing settings/data are migrated and retained.

## Outstanding live verification

Actual inventory acquisition has not been verified: the supplied original report contains zero attempts and no inventory confirmation. Native Windows input acceptance, foreground/elevation, overlay blur/click-through/hotkeys, docking/DPI and long-session overhead require Windows testing. Confirmed pickup count remains unavailable; disappearance is not proof of acquisition.

Exact Bless character appearance is not yet verified against your installed assets. Standard geometry/textures and asset idle animation are supported, but custom mappings, evolution/costume overrides, game orientation, enhancement shaders, cloth/aura/particle rules and special attachment transforms can remain unavailable. Intentionally concealed identities and the game’s own DPS board are unchanged. Opponent class/level/equipment/attributed damage are not exposed by the current validated observer, so those fields are unavailable.

Diagnosis, asset source/format details, usage, live test procedure and build instructions: [follow-up guide](followup-0.12.1.md).

## Screenshot

[Real reference BMD assembly](screenshots/reference-bmd-character.png). This is the actual local renderer displaying assets obtained from the pinned MuMain reference repository, with an explicitly labeled test character. It is not a live screenshot of your Bless character or native Windows docking.

## Modified files

- `README.md`
- `data/classic-character-models.json`
- `docs/followup-0.12.1.md`
- `docs/followup-delivery.md`
- `docs/screenshots/reference-bmd-character.png`
- `downloads/README.md`
- `scripts/bmd-checks/BmdChecks.csproj`
- `scripts/bmd-checks/Program.cs`
- `scripts/combat-ui-checks.cjs`
- `scripts/compact-ui-checks.cjs`
- `scripts/desktop-bridge-checks.cjs`
- `scripts/events-ui-checks.cjs`
- `scripts/followup-ui-checks.cjs`
- `scripts/helpers-ui-checks.cjs`
- `scripts/interface-checks.cjs`
- `scripts/modern-checks/Program.cs`
- `scripts/modern-ui-checks.cjs`
- `scripts/native-checks/Program.cs`
- `scripts/observer-ui-checks.cjs`
- `scripts/renderer/entry.js`
- `scripts/renderer/package-lock.json`
- `scripts/renderer/package.json`
- `scripts/ui-checks.cjs`
- `src/MuTimer.Desktop/BlessProcessClient.cs`
- `src/MuTimer.Desktop/BmdAssets.cs`
- `src/MuTimer.Desktop/CharacterAssets.cs`
- `src/MuTimer.Desktop/CompanionConfig.cs`
- `src/MuTimer.Desktop/DesktopCompanions.cs`
- `src/MuTimer.Desktop/GlobalShortcuts.cs`
- `src/MuTimer.Desktop/MuTimer.Desktop.csproj`
- `src/MuTimer.Desktop/OpponentObservation.cs`
- `src/MuTimer.Desktop/PickupSession.cs`
- `src/MuTimer.Desktop/Program.cs`
- `src/MuTimer.Desktop/StationaryPickup.cs`
- `src/MuTimer.Desktop/Web/app.js`
- `src/MuTimer.Desktop/Web/bmd-viewer.js`
- `src/MuTimer.Desktop/Web/character-assets.js`
- `src/MuTimer.Desktop/Web/character-host.js`
- `src/MuTimer.Desktop/Web/character-viewer.js`
- `src/MuTimer.Desktop/Web/character.html`
- `src/MuTimer.Desktop/Web/combat-ui.js`
- `src/MuTimer.Desktop/Web/helpers-ui.js`
- `src/MuTimer.Desktop/Web/i18n.js`
- `src/MuTimer.Desktop/Web/index.html`
- `src/MuTimer.Desktop/Web/index.template.html`
- `src/MuTimer.Desktop/Web/player-table.js`
- `src/MuTimer.Desktop/Web/premium-model.js`
- `src/MuTimer.Desktop/Web/premium-ui.js`
- `src/MuTimer.Desktop/Web/premium.css`
- `src/MuTimer.Desktop/Web/three-LICENSE.txt`
- `src/MuTimer.Desktop/Web/three-renderer.js`
- `src/MuTimer.Desktop/WorldObservation.cs`
- `src/MuTimer.Desktop/XpOverlay.cs`
- `src/MuTimer.Desktop/app.manifest`
- `downloads/MuTimer-0.12.1-windows-x64.zip`
- `downloads/MuTimer-0.12.1-source.zip`
- `downloads/SHA256SUMS.txt`
