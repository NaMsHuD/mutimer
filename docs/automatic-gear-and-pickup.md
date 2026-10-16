# Automatic gear, pickup and server timers · 0.10.0

Quit the older MuTimer from its tray, extract the entire new ZIP into a separate folder and open MuTimer.exe. Existing local state is retained. Keep a backup before changing versions. The updated native x86 `Main.exe` hash is `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`; the core watcher profile is statically checked, but pickup, terrain, equipment, and some server-specific reads have not been revalidated for this build. Keep Space pickup off. The newer MuMain repository is reference material, not its exact source. Uploaded game executables are not executed or included in the package.

## Gear and stat recommendations

Start watching your client, open **Stats / builds** and leave **Use detected equipment** and **Use detected buff activity** enabled. Character nickname, class, level and allocated stats come from observations. PvE and PvP retain independent goals, scenarios and extra manual sources.

The equipped-item table reads all 12 equipment slots: weapons, armor, wings, pet, pendant and rings. It shows item names/grades, excellent and ancient markers, skill/luck, durability, 380/Harmony/socket metadata and item requirements. The diagnostic report additionally retains the raw option codes/values. The active ancient table supplies set names, piece counts, full-set thresholds and current option contributions, including double damage and ignore defense. Unsupported effects are not converted into invented totals.

Recommendations use **allocated stats plus currently available points** as the spendable budget. Native added stats are separate and do not become points you can redistribute. Equipment requirements set conservative lower bounds, with current level checked as well. The bounds use the maximum raw requirement of each equipped item; they do not solve self-granted bonuses, conditional equip rules or equip order. A reset proposal can therefore be conservative or infeasible. The maximum stat cap is respected, including leaving points unused when every eligible stat is capped; the Magic Gladiator all-max/unused-points rule retains those unused points.

Automatically modeled inputs include native added stats, durable item defense, the verified ancient defense contribution and a single physical weapon's grade-derived minimum/maximum attack plus verified ancient contributions. Native physical/magic speed anchors the current estimate; proposed agility changes use the linked Bless formula. This speed counter is not a measured attack frequency. Observed HP/mana/AG remain separate from cached/manual resource effects to prevent counting current buffs twice.

The observer now walks the character's actual active-buff collection. Supported Power, Set, Guild, Creep, Two-handed, Siege and the existing secondary buff source can be included automatically when their activity is readable. Their amounts still come from the supported tooltip-value slots; cached values may lag a change. Guild/Chaos Castle/Duel/TDM exclusions remain. If activity is unreadable, use the existing session confirmation controls rather than treating cached values as active. Disable/remove duplicate manual sources that reproduce observed effects.

**The combat model remains partial.** Dual-weapon combination rules, staff power/spell multipliers, all socket/Harmony/380 effects, wings/pet conditional effects, skill/mastery formulas, server stacking and complete item/set proc totals are not fully decoded. Excellent/critical/double/ignore total chances remain blank unless explicitly configured. Ancient percentages are labeled contributions. PvE/PvP suggestions are comparisons under the displayed formulas and assumptions, not proof of the globally best gear/stat reset. Nearby DPS still cannot distinguish attackers or prove personal proc rates. Use **Copy equipment diagnostics** after a gear/buff change for bounded evidence; no account credentials or chat are included.

## Automatic valuable pickup

1. Keep the game's built-in attack/autoclicker running, with its **auto pickup OFF**. That collector picks everything and MuTimer cannot filter its independent requests.
2. In MuTimer → Loot, choose filters and enable pickup for this connection.
3. Return to the game and keep the pointer over its playable world. The app sends ordinary Space automatically while stationary; no keypress per item is required.
4. If it fails, allow a selected drop to appear in range, then return to MuTimer and choose **Copy pickup diagnostics**. The report now retains the last foreground observation and recent foreground status changes, so opening MuTimer no longer hides useful evidence behind `background`.

The supplied 0.9.1 report showed no drops, no attempt and `background`. It did not establish an attempted pickup failure. The user confirmed that manually pressing Space collects an item while built-in attack is running with the game's pickup off.

Two app gates were unnecessarily strict: a fixed 260-pixel mouse rectangle and an extra 1.5-tile distance cap. The update reproduces native panel-dependent playable widths **640 / 450 / 260** at `007b3160`, using the verified UI visibility tree/getter; unknown layouts conservatively use 260. Mouse coordinates are logical client coordinates, with the existing Y < 429 HUD boundary. Requests now follow the exact native Space selection distance **less than 300 world units / 3 tiles**, including Z. The loaded no-walk instruction checks, stationary/foreground/chat/modifier/pending-request gates, first-slot selection and final preflight checks remain. Space always releases in `finally`; pickup is disarmed on disconnect/restart.

**Space targets the first eligible native drop, not a requested item ID.** An ordinary/unselected first drop blocks the app's filtered action. The app does not press Space hoping it will skip that drop. Timing races and server ownership/inventory rules can still affect acceptance. Windows input accepted, client key observed, request observed and inventory acquisition are distinct; acquisition is not confirmed. This update corrects reproducible app restrictions, but live acceptance still needs Windows/Bless testing.

### Panda findings

Reference Panda is item `13*512+80` / model `0x208f`. Exact-client collector functions `0083e550`, `0083f4d0` and `008417b0` scan the ground table within 300 units and can issue an internal item-slot-specific request without moving the hero. The recovered selector bodies explicitly include Zen type `0x1c0f`; the screenshot's extra jewel/excellent behavior is not completely explained by those bodies. These internal requests are not an external socket or supported timer API. MuTimer does not inject those routines, alter pet equip/life state, write game memory or send game packets. Inspecting Panda explains why its item-specific collector differs from the ordinary Space action; it does not supply a fully selective external collector.

## Main, Sub12 and Sub13

The exact native selection handler `005af8b0` stores realm/group at `009ea170` and a one-based selected server at `009ea2d4`; names come from `08b1eb30` with stride `0x21e`. It computes the selected slot as connection code modulo 20 plus 1. Live verification established Asgard slots **1 / 12 / 13** as **Main / Sub12 / Sub13**. MuTimer retains its existing `main` / `sub1` / `sub2` storage keys so saved timers migrate without duplication. A missing, unused or other-realm slot cannot silently become an Asgard timer scope.

Mobs displays the connected server and a server selector. Observed supported server changes select its timer view automatically. Manual records use the chosen view; automatic records retain the observed server, including when a pending Dungeon death is resolved after switching servers. Timers/history/undo are independent for the same boss and location on each server. Reminders include the scope, e.g. **Dungeon 1 (Main) · Ancient Lord (E)**. This applies to all mob timers, including all Ancient Lord grades and Relics of Kundun.

Older records lack server evidence and remain under **Unassigned / older timers**, without reset or guessed reassignment. An unreadable server observation also retains an unassigned record. Public announcements carry the receiving client's server context; the parser cannot identify an unstated cross-server origin. A notice's scope is not proof that a broadcast came only from that server.

The Bless Dungeon 1/2 boundary remains unverified; the user explicitly said it differs from reference warp destinations. Server separation does not infer the part. Observed Dungeon E/D deaths preserve their timestamp/server in History until a part is selected.

## Minimap and alert sounds

Minimap geometry clears on map, character, selected-server or connection context change. The reader waits 800 ms after a new context before sampling terrain, then checks paired terrain buffers each second and publishes changed geometry. This avoids permanently caching the previous terrain during a load; loading briefly shows coordinates only. Position updates still target 100 ms. Exact custom/event labels now cover VIP/Endless Tower/Colosseum and BC7/DS6 variants; ordinary localized labels are read twice before caching. Native process reads/UI scheduling can reduce cadence. Terrain collision contours are not a textured map or Dungeon region definition.

In **Settings → Sounds by alert type**, select independent WAV/MP3 sounds or built-in Chime/Bell/Beep/Pulse for:

- Mob spawn alerts: existing estimated respawn reminders and matching public boss notices. An expired timer is not a confirmed spawn.
- Event alerts: schedule reminders and observed event announcements.
- Beep for favorites: audio on a favorite's observed alive appearance, independent of notification display.
- Favorite sighting notifications: optional notification audio, controlled by **Sound for sighting notifications**.

Use each row's preview/reset controls. Imported sounds are validated, copied to app-owned storage and limited to 30 seconds/10 MB. Earlier shared custom sounds migrate to all four choices. Audio enable switches and global mute remain separate from choosing a file. If both favorite audio modes are enabled, notification audio follows the beep's validated duration, unless a newer alert supersedes it. No sighting is treated as a confirmed new spawn.

## Validation

Native/model fixtures cover item/ancient layouts, changing gear, active-buff trees, available budgets, viewport rules, first-slot pickup, terrain and server selection. Browser checks exercise equipment changes, unreadable/manual fallback, buff expiration, PvE/PvP budgets, server switching/review/undo/migration, independent custom sounds/previews/toggles, Russian, minimap context changes and storage. Windows cross-publish verifies build/package structure. **Live Windows process reads, input acceptance, audible playback and native overlays remain untested here.**
