# MuTimer 0.12.0 delivery report

A review build on the existing 0.11.0 codebase. Existing schema-2 state and working timer, event, XP/DPS, gear, sound and minimap features remain.

## Implemented

- Persistent Appearance presets, custom colors, scaling, separate effects, reduced motion and live controls; searchable settings, boss context menus and optional global shortcuts.
- Stable pickup policies, independent asynchronous/gated key pulses, configurable interval/backoff/radius/filters, bounded diagnostics and honest request-level statistics. Cancellation releases Space and observer shutdown waits for release.
- A separate dockable, resizable native character window with saved placement, optional topmost behavior, camera/light/background/preview effects, authorized persistent OBJ import and real equipped-item metadata.
- Persistent DPS received-name resolution with short-lived same-context cache, explicit concealment protection and visible availability status.
- Native non-activating desktop popups, monitor/position/drag settings, opacity/size/colors/duration, stacking, multiple warning times, bounded repeats, quiet hours, custom messages and durable delivery identities.
- Serialized game connections, duplicate-instance guard, display-change handling and expired delivery-key pruning.

## Validation and packages

Windows x64 build/cross-publish succeeded. Regression checks passed: 74 native observer/pickup fixtures, 14 storage checks, 48 combat/audio checks, 24 event/feature checks, 29 modernization checks and 5 companion settings checks (194 checks with reported counts), plus build-model checks and 11 browser suites. Windows input fixtures use an explicitly injected test adapter; they do not claim live game pickup. ZIP integrity, version labels and packaged assets were checked.

Windows package: `downloads/MuTimer-0.12.0-windows-x64.zip`.
Source package: `downloads/MuTimer-0.12.0-source.zip`.
Quit the previous tray instance, extract the full Windows ZIP, then run `MuTimer.exe`. Edge WebView2 Runtime is required; .NET is bundled.

Build instructions and usage: [modernization guide](modernization-guide.md). Audit/dependencies: [audit](modernization-audit.md).

## Real limitations

- Live Windows/Bless acquisition, input/elevation acceptance, DPI/focus/docking, hotkeys, audio and long-session game overhead require Windows testing.
- The native Space handler cannot skip an unwanted first item with filters on. Disabling filters explicitly allows ordinary loot. No item-specific game collector API was verified.
- The default character is labeled an illustrative class reference. Exact MU models, equipped geometry/textures and skeletal animations need compatible authorized assets. Imported OBJ geometry is static and equipment metadata is shown separately.
- Explicitly concealed names stay Unknown. The game's own DPS board is unchanged; no supported extension mechanism was verified. The implemented alternative is MuTimer-side received-name display.
- Glass effects are internal panel effects. Extremely small or maximized work areas may cause companion overlap; restore/compact the main window or undock if necessary.

## Screenshots

These show the actual local UI rendered in Chromium, not native Windows docking or verified gameplay.

- [Appearance](screenshots/modern-appearance.png)
- [Character companion document](screenshots/modern-character-companion.png): the model is explicitly an illustrative class reference.
- [Notification settings/preview](screenshots/modern-notifications.png): example notification text is labeled as a preview.

## Modified files

- `README.md`
- `docs/modernization-audit.md`
- `docs/modernization-guide.md`
- `docs/screenshots/modern-appearance.png`
- `docs/screenshots/modern-character-companion.png`
- `docs/screenshots/modern-notifications.png`
- `scripts/combat-ui-checks.cjs`
- `scripts/compact-ui-checks.cjs`
- `scripts/desktop-bridge-checks.cjs`
- `scripts/events-ui-checks.cjs`
- `scripts/interface-checks.cjs`
- `scripts/menu-preview-checks.cjs`
- `scripts/modern-checks/ModernChecks.csproj`
- `scripts/modern-checks/Program.cs`
- `scripts/modern-ui-checks.cjs`
- `scripts/native-checks/NativeChecks.csproj`
- `scripts/observer-ui-checks.cjs`
- `scripts/state-checks/StateChecks.csproj`
- `scripts/ui-checks.cjs`
- `src/MuTimer.Desktop/BlessProcessClient.cs`
- `src/MuTimer.Desktop/CompanionConfig.cs`
- `src/MuTimer.Desktop/DesktopCompanions.cs`
- `src/MuTimer.Desktop/EventSchedule.cs`
- `src/MuTimer.Desktop/GlobalShortcuts.cs`
- `src/MuTimer.Desktop/MuTimer.Desktop.csproj`
- `src/MuTimer.Desktop/PickupSession.cs`
- `src/MuTimer.Desktop/Program.cs`
- `src/MuTimer.Desktop/StationaryPickup.cs`
- `src/MuTimer.Desktop/Storage.cs`
- `src/MuTimer.Desktop/Web/app.js`
- `src/MuTimer.Desktop/Web/character-host.js`
- `src/MuTimer.Desktop/Web/character-viewer.js`
- `src/MuTimer.Desktop/Web/character.html`
- `src/MuTimer.Desktop/Web/helper-model.js`
- `src/MuTimer.Desktop/Web/helpers-ui.js`
- `src/MuTimer.Desktop/Web/i18n.js`
- `src/MuTimer.Desktop/Web/index.html`
- `src/MuTimer.Desktop/Web/index.template.html`
- `src/MuTimer.Desktop/Web/premium-model.js`
- `src/MuTimer.Desktop/Web/premium-ui.js`
- `src/MuTimer.Desktop/Web/premium.css`
- `src/MuTimer.Desktop/Web/ui-effects.js`
- `src/MuTimer.Desktop/WorldObservation.cs`
- `src/MuTimer.Desktop/app.manifest`
