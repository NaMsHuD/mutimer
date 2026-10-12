# Interface, language and damage evidence — 0.8.0

Quit the old app from the tray, extract the complete new Windows ZIP into a separate directory and open MuTimer.exe. Both versions use the same local storage, so do not run them together. Valid timers, favorites, schedules, sounds, bonus profiles and overlay settings are retained.

## Simpler layout and Russian

The Workspace / Asgard / page breadcrumb and the old Your Profile card are removed. Left navigation has its own fixed-height column; the right content area scrolls independently, so tabs remain available. The interface uses compact panels and restrained colors. On narrow windows the navigation uses icons and translated tooltips. The existing app icon and namshud footer watermark remain.

The **Language** selector at the bottom of navigation switches between **English** and **Русский** and saves the selection. Navigation, controls, measurement notes, event rules and overlay captions are localized. Game monster/map names, character nicknames, user-entered source names and canonical data remain unchanged. Low-level OS/game error details and some formula/source terminology may remain in their original language. Language switching changes presentation, never timer timestamps, record IDs, event schedules or calculation values; schedule times still use Europe/Riga.

Character identity displays **nickname · class · level** on XP, Events and the light sidebar status, and nickname before class in Stats / builds. The native adapter reads only the already-sampled hero display-name field, bounded to 11 bytes, and requires stable, terminated printable ASCII. This exact English-client profile does not yet decode non-ASCII character nicknames; unavailable names are omitted. The nickname is ephemeral, not written into timer state. Account identity is not read or saved. Source names and nickname text are escaped and excluded from translation.

## Source deletion

Every manual source row has an explicit **Delete** action beside **Edit**. The editor also retains **Remove source**. Deleting the currently edited source closes the editor, recalculates contributions and saves the remaining source list. Other sources and the other PvE/PvP profile are preserved.

Previously, the entire source table was regenerated every second. That could replace its controls between mouse-down and mouse-up, interrupting an Edit click and making access to removal unreliable. Rows now refresh only when their source data changes. This remains stable in Russian, during measurement refresh and across save/reload.

## Double damage, ignore-defense and chances

The tracker now shows **Double damage patterns** with their count, summed observed damage and observed share among standard-format direct-damage records. That damage is already included once in total DPS; the double row is an overlapping property of hits, not extra damage to add again. Normal/perfect/excellent/critical standard-format records form the share denominator; compact fragments, reflect, poison and DoT do not form independent direct-attack trials.

Complete native classic triples are recognized by the exact recovered shadow colors, damage amount and Z offsets. Their scale is allowed to have reached the minimum animation floor; the old scale heuristic could otherwise hide an older complete triple. Classic shadow copies are deduplicated. Alternate-format double hits can still split into fragments without retained flags, and missed animations/other attackers affect observation. **Observed pattern share is not a verified personal double-damage proc probability.**

**Ignore enemy defense** cannot currently be identified from the retained fields with sufficient evidence. Cyan remains Perfect rather than being silently relabeled as ignore-defense. Its measured cells stay blank. All **Configured chance** cells in the DPS table stay blank because the adapter does not establish complete configured proc chances. They do not show “Unknown,” a guessed zero or manual model percentages.

Manual double/ignore values and source contributions still participate in the opt-in Stats / builds expected-hit model. Dedicated **Entered double/ignore chance · model %** rows expose those modeled totals; they are blank when the residual chance is unentered. These are explicit model inputs, not recovered measurements. Unknown proc inputs also have blank placeholders. Existing tests distinguish 3% from 10% ignore against the same assumed armor and verify source contributions without inventing rates.

## Small conveniences

- **Hide empty damage categories** keeps the table compact; Double/Ignore rows remain visible with their available evidence. The preference is saved.
- **Copy summary** copies the current target, recent/session DPS, observed total/time and attacker-attribution limitation. Windows uses the app's clipboard bridge; no chat message is sent and no game action is performed.
- **Mute alerts** suspends notification audio while preserving each reminder switch. Event/timer/favorite notifications still display. **Play preview** remains audible so a selected sound can be checked.
- **Alt+1–7** switches tabs in the app. **/** opens Mobs and focuses search. Shortcuts do not fire while editing an input/select or a correction dialog, and are not global game hotkeys.
- XP and DPS overlays remain independently movable, lockable, hideable and resettable. Their captions follow the chosen interface language.

## Validation and remaining scope

The new interface suite checks English/Russian switching and saved language, nickname/source-name protection, navigation visibility during scrolling, deletion while holding the mouse through a timer refresh, direct/editor deletion, blank chance cells, double damage/share, copy summary, mute and shortcuts. Native fixtures cover nickname bounds/stability/termination and aged complete double triples. Existing timer, event/XP, storage, observer and bonus/model checks remain enabled. The Windows cross-build/package is checked here, but real Windows/Bless capture accuracy, clipboard behavior, audible mute/preview and native overlay/DPI/fullscreen behavior still need live verification.
