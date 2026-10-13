# Verification report

This file is updated by the delivery build. Verification levels are intentionally distinct:

- **Static client:** hashes, PE layout, and proof bytes checked against supplied files without executing them.
- **Fixture:** domain parsers and state machines exercised with deterministic memory/data fixtures.
- **Browser:** the real shipped HTML/CSS/JavaScript exercised in Chromium at desktop, compact, and high-DPI viewports.
- **Build:** release and self-contained Windows publish completed.
- **Windows:** native executable/window behavior tested on Windows.
- **Live game:** behavior observed with the supplied game client while connected.

The current environment can complete the first four levels. Windows and live-game rows remain pending until the package runs on the user's Windows PC.

## China#1 0.1.0 results

Run date: 2026-10-13.

| Check | Result | Scope |
|---|---:|---|
| Release solution build | Passed, 0 warnings / 0 errors | All four projects; 2.38 s MSBuild time on the managed Linux runner. |
| Core/integration checks | 34 / 34 passed | Stable/torn identity and stats, equipment records, nearby received fields, damage palette, loot, pickup policy, settings, combat session, event reminders, and both supplied PE files. The run took 3.31 s including host startup and hashing both executables. |
| Static supplied-client checks | 6 / 6 passed | SHA-256 recognition, PE image size, and death-handler proof for the original and 2026-10-13 update. The files were inspected; they were not executed. |
| Browser checks | 14 / 14 passed | Real shipped UI at desktop and compact widths, Enemy Info, capability labels, resource-age disclosure, limits/sorting/name toggle, collapsible notifications, settings bridge, character unavailable state, and reduced motion. Chromium run: 4.80 s. |
| Windows self-contained publish | Passed | PE32+ x64 GUI executable plus local WebView assets; no game executable or extracted client asset is included. |
| Windows launch/window tests | Pending | The managed environment is Linux and cannot execute the WPF/WebView2 package. |
| Live game observation | Pending | Requires the user's updated client on Windows. No claim is made for live stat, gear, overlay, or performance behavior. |

The polling design uses a 100 ms game snapshot interval and a 500 ms ground-item interval. Idle CPU, working-set stability, multi-monitor behavior, and long-session resource use require Windows profiling; build and fixture timings are not substitutes for those measurements.

## Screenshots

The screenshots under `artifacts/` use a deterministic browser fixture and display a visible **Fixture preview** badge. They demonstrate the shipped interface, responsive behavior, and unavailable-state treatment; they are not evidence of a live game session.

- `china1-overview.png`
- `china1-enemy-info.png`
- `china1-character.png`
- `china1-settings.png`
