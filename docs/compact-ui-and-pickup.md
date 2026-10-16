# Compact violet interface and stationary pickup · 0.10.1

## Install the current app

The supplied screenshot and diagnostic report identify **0.9.1**. That version predates per-type sound imports and selected-server observation. Quit it from the tray, extract the **whole 0.10.1 ZIP** into a new folder, and open that folder's MuTimer.exe. Confirm **0.10.1** in the app's sidebar/title bar. Merely downloading/extracting a new version while the older tray instance remains running does not update the running process. Existing local timers/settings remain; older timers without server evidence stay Unassigned.

The app defaults to a compact **1080 × 760** window, with 49-pixel mob rows, denser event/stat/settings panels, dark-violet surfaces, restrained glow/fade transitions and fixed navigation. Decorative subtitles, repeated background notes and wiki-like prose are out of the default view; advanced formulas/diagnostics remain expandable. Essential uncertainty, missing-data and pickup blockers still show. Reduce motion and the OS preference suppress animations. Created by namshud stays at the bottom of fixed navigation.

The Windows host replaces the white system caption with a dark custom frame, retaining dragging, resizing, minimize, maximize/restore and close-to-tray. It uses WPF WindowChrome and Windows 11 dark/border attributes; the embedded view also starts with a dark background. The native frame and title-button behavior require live Windows testing.

## Find custom sounds and the connected server

**Settings → Sounds by alert type** is expanded by default. All four rows have a directly visible **Import WAV / MP3** button, a preview, a built-in selection and a reset. These invoke the native file picker for each alert type and retain separate app-owned file IDs. Selecting a file does not enable its corresponding audio toggle. Custom sounds are limited to 30 seconds/10 MB and copied into local MuTimer storage; legacy shared sounds retain the migration introduced in 0.10.0.

The sidebar displays the **connected realm/server on every page**. The native dark caption also shows it. Mobs keeps the separate timer-view selector; it is independent of a manually chosen view of another server. A missing observation says Not connected/Server unreadable rather than guessing Main. Main/Sub12/Sub13 detection and scoped timers remain as documented in [automatic gear and pickup](automatic-gear-and-pickup.md).

## Pickup: attack animation is not walking

The newest supplied 0.9.1 report has `status: moving`, no attempted input and no visible drops in its exported snapshot. It does not prove a pickup request was rejected. In 0.9.1, the stationary hero reader required all three world-position components to remain byte-identical. A vertical change made that reader return null; ground items were then not sampled, so `drops: []` could reflect the blocked hero read rather than the absence of loot.

0.10.1 checks horizontal X/Y and tile stability for stationary eligibility and uses horizontal displacement for the 800-ms stationary interval. A changing Z coordinate alone no longer resets it. Actual horizontal movement still blocks pickup. The client's full XYZ distance **<300 world units /3 tiles** still selects the first Space target, so this does not widen the native loot radius or introduce walking. Readable moving positions can also populate the ground report without authorizing input.

The report now includes readable-position status, world X/Y/Z and stationary duration, plus the retained foreground history added in 0.10.0. The version-specific panel-dependent viewport, no-walk proof, disabled built-in pickup, foreground, chat/key/pending-request and preflight gates remain. The app does not move the mouse or skip ordinary first drops.

To test, leave the built-in attack running with its pickup **OFF**, arm MuTimer pickup and return to the game. When a selected valuable appears in the native range, watch the result, then copy **Loot → Copy pickup diagnostics**. It should identify itself as 0.10.1. The current app corrects a reproducible eligibility bug; Windows/Bless input and inventory acceptance are still untested here. Ordinary/unselected first drops can still block a later valuable.

## King Ring / Colosseum names, HP and SD

Static analysis of the exact uploaded executable found:

- The dispatcher at `0066cfc0`, opcode `12`, calls the player viewport receive path `0064ec80`. It marks player Kind=1 and copies ten **received** name bytes from viewport entry `+16h` to character `+4ah`, followed by a terminator. No alternate original-name store was established by this path.
- The custom `f7` receive branches write character `+8ch/+90h`. For the hero, these also write attribute `+28h/+30h`, establishing HP and **mana**, not SD. These cached words do not prove packet freshness, completeness, maximum values or visibility of every opponent.
- Damage handler `00648ad0` uses the hero's `+38h` shield field for received SD damage; that does not establish a complete current SD counter for every opponent. Visual damage also cannot reconstruct unknown starting HP/SD or heals.
- Several literal Unknown references resolve to unrelated labels (server/CPU/tool strings). Their presence is not evidence of a local event nickname mask that can simply be disabled.

The app therefore does **not** claim a working real-name/HP/SD bypass or draw fabricated enemy bars. If an event's server sent only Unknown, observing that field cannot recover the omitted identity. If it sent a real name and the game hid only its nameplate, a read-only overlay may be possible, but the event-specific behavior and screen projection still need validation.

A closed **Settings → Game observations → Opponent data check** section has **Copy opponent data check**. While watching inside King Ring/Colosseum, this explicitly copies a bounded, in-memory snapshot of visible non-hero player object keys, received names, coordinates and paired raw `8c/90` words. It marks resource freshness and SD as unverified. Changed names/resources are omitted; duplicate object identities are excluded. Account names/chat and guessed SD are absent, and the report is not stored in timer state. The receiver discards it on disconnect and rejects old snapshots. This is diagnostic evidence, not an enemy-resource overlay.

The report can establish whether the event client receives real names or Unknown and whether cached resource fields are populated. It cannot alone prove how fresh those fields are or identify a hidden player's original name. No game binary patching, injection, packet modification, protection bypass or game-memory write is added.

## Validation

The 74 native fixtures include vertical-animation versus horizontal-motion eligibility, unchanged full XYZ range and opponent report stability/exclusions. Browser checks exercise compact layouts at 1080×728 and 740×520, violet palette, persistent version/server status, fixed navigation, four visible import actions, Russian, reduced motion, optional diagnostic routing and retained timers/events/gear/loot/storage controls. The Windows cross-build/package checks validate delivery. Live native window frame, game reads/input, opponent data and audible playback require Windows testing.
