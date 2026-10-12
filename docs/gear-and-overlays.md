# Gear sources, farming DPS and overlays — 0.7.0

Quit the old app from its tray, extract the entire new ZIP into a separate folder, and open MuTimer.exe. Valid saved timers, favorites, schedules, sound selections, build profiles and XP overlay position are retained. Do not run two versions at once: they share local storage.

## XP and DPS overlays

XP / hour and Target DPS each have **Show overlay / Hide overlay**. Drag an unlocked overlay by its header to move it anywhere in the Windows virtual desktop. Each overlay independently saves visibility, position, opacity and click-through lock. Unlock it from the corresponding page to move it again. **Reset overlay position** brings it back to the primary monitor. The × hides that overlay; quitting closes both. Closing the main window to its tray leaves them available.

These are ordinary topmost WPF windows for windowed or borderless play. Exclusive fullscreen may cover them. No game injection or graphics hook is used. Native movement, click-through, multiple monitors and DPI behavior still require Windows testing; Linux browser checks verify the controls and persistence, not native window behavior.

The DPS overlay shows recent 30-second DPS, session DPS, observed damage, sampled time, next-hour damage projection, category shares, complete double visual patterns and the attribution limitation. XP retains its existing rate, resource, gain/loss, projection and ETA fields.

## Farming across mobs

In **Target DPS → Target**, select **Farming · visible monsters**. The counter totals readable damage numbers associated with currently visible, alive monsters, and the expanded **Damage by monster** table groups them by monster type. A selected monster and Auto · Arkania Worm remain available for controlled trials. Changing mode, target or native session/map context starts a new measurement; reset it manually for a fresh test.

The same point baseline and double-stack deduplication apply to all mobs. Numbers must be within three world-position units on each axis of exactly one eligible monster. Ambiguous overlaps are skipped. A gap over one second re-primes the native point baseline; UI measurement gaps over five seconds are excluded. An observable farming world with no hits contributes idle time. Recovered animation numbers can be missed, recycled or confused with other effects, so totals and rates are estimates.

**Attacker identity is unavailable.** This includes visible damage from nearby players; it is not guaranteed personal DPS. Normal, perfect/cyan, excellent, critical, reflect, poison and DoT categories are retained. Complete classic double stacks count once; alternate-format doubles can split into fragments. Ignore-defense and independent proc probability cannot be established from these retained visual fields. No possible proc is invented when the client lacks evidence. The next-hour projection is recent DPS × 3600, not a prediction of future targets, uptime or drops.

## Live bonus breakdown

Connect the supported exact Main.exe, then expand **Stats / builds → Gear, sets and active buffs**. The app reads server-supplied tooltip fields for:

| Source | Recovered amounts |
| --- | --- |
| Power Buff | Buff level, damage/defense %, flat excellent/critical damage, flat maximum HP |
| Set Bonus | Set points, physical/wizardry damage %, defense %, flat critical damage and HP |
| Guild Buff | Guild power, flat defense, excellent/critical damage, true PvP damage, HP, XP % |
| Buff 130 | Defense, physical/wizardry %, excellent/critical damage; the buff's human name is unverified |
| Creep / TDM | Creep points, flat defense/physical/wizardry/HP amounts; included only on a map identified as TDM |
| Two-handed / ranged / Raven | Class-specific physical or wizardry %; MG has separate values, Elf uses bow/crossbow, DL Raven is recorded separately |
| Siege Buff | Damage %, absorb %, true PvP damage and HP |

Physical and magic **client animation speed counters** are shown separately. These units are not landed hits per second. They are not treated as proof of a server speed cap or used to invent an animation-to-DPS conversion. The calculated speed comparison still uses the class's Agility formula plus configured speed contributions.

These fields are **cached tooltip values, not verified current buff activity**. Nonzero values are shown automatically, but their calculation checkbox starts off and must be confirmed for each character/connection session and profile. The interface clears confirmation on a changed hero session/class or disconnect; it cannot automatically detect every expiration or same-ID cache replacement. Disable a source when it expires. Guild Buff is excluded on known Chaos Castle / Duel Arena maps, and its live inclusion is also blocked when the map name is unavailable. Creep inclusion requires a recognizable TDM map. Other activity/context checks remain your confirmation.

Guild role scaling is already reflected in the server's tooltip amount; the app does not multiply it again. Excellent/critical **damage amounts** are distinct from excellent/critical **proc chances**. No inventory option or independent proc rate is inferred from a tooltip damage bonus.

## Equipment and manual sources

Add named sources for each weapon, armor piece, ancient set option, wings, pet, Harmony, socket, party/skill buff, consumable or other effect. Sources can be enabled/disabled, edited, removed and limited to PvE, PvP or both inside the separate saved profiles. These inputs retain individual stat additions, flat and percentage physical/wizardry damage, defense, HP/mana, speed, proc chances, damage reduction, true PvP damage and XP. Reflect/SD-ignore chances and Raven % are recorded for reference; their full combat effects are not folded into expected player damage.

The exact client inventory/item-grade tables, option catalogues, active buff collection, player-set requirements, all server rules and hidden bonuses have not been decoded. Manual entries are therefore required for these sources. This feature does **not** claim automatic capture of all equipment or final server stats. Unknown fields remain marked unknown. A source ledger makes a partial calculation inspectable rather than disguising it as complete.

Existing gear/proc fields are **residual contributions**: exclude any effects already listed in manual or enabled live sources. Do not enter the same Set/Guild/Power bonus twice. Maximum HP/mana read from the client already include current effects, so the ledger never adds its flat/percentage resource effects to those live totals again. In a manual scenario, enter unboosted maximum resources before the listed resource effects.

The comparison sums configured percentage points and percentages, applies damage/defense percentages to the modeled subtotal, and bounds proc/reduction percentages to 100%. This stacking/rounding/cap model remains an **assumption**, not a verified Bless server calculation. Source chance additions do not turn an unknown base chance into a complete chance: explicitly enter a known residual, including zero, before using expected damage. Expected hit/DPS remains the opt-in target/proc scenario from 0.6. Recommendations optimize only those formula components and cannot guarantee the best real PvE or PvP build.

## Research

Official pages checked on **12 October 2026**:

- [Set Bonus](https://wiki.bless.gs/index.php?title=Set_Bonus), revision 27595: seven equipment slots; `(10 × Luck count + summed levels + grade / 2 + 10 × excellent option count) × class factor`. Factors DW 1.01, DK 1.05, Elf 1.10, MG 1.20, DL 1.03. Damage/defense % = set points × 0.03. The example at 500 points has 15%, 4500 HP and 375 flat critical damage; the page does not establish a universal HP/critical formula from that one example.
- [Special Guild Abilities](https://wiki.bless.gs/index.php?title=Special_Guild_Abilities), revision 25311: GM 100%, Assistant 80%, Battle Master 60%, member 40%; updated hourly; excluded in Chaos Castle and Duel Arena. It does not publish a full point-to-each-stat formula.
- [Guild Debuff](https://wiki.bless.gs/index.php?title=Guild_Debuff), revision 25316: siege and membership conditions affect guild effects. Do not assume the strongest unconditional guild buff.
- [Guild Tribute](https://wiki.bless.gs/index.php?title=Guild_Tribute), revision 27618: tribute/event participation contributes to guild power.
- [Harmony Options](https://wiki.bless.gs/index.php?title=Jewel_of_Harmony_and_Harmony_Options): armor defense, HP/AG, recovery, PvP blocking, damage decrement and SD ratio; weapon/staff options depend on item level. Record the actual tooltip option amount, not an assumed maximum.
- [Wings](https://wiki.bless.gs/index.php?title=Wings): item-generation families and upgrade requirements; use individual equipped-wing tooltip amounts.
- [Power Buff](https://wiki.bless.gs/index.php?title=Power_Buff), revision 8815: the retrieved English page provides no usable numeric formula. Current server-supplied client amounts are used instead.

## Binary evidence and validation

For the supported hash in `docs/binary-analysis.md`, **00824ca0** returns the bonus storage pointer at `*( *(uint*)08b22fe4 + 14h )`. **0066cfc0**, opcode FD, copies server bonus data into slots beginning at `0ch/24h/3ch/54h/6ch/84h/a0h`. **008291f0** labels them with literal strings including “Your Power Buff Level,” “Your set bonus,” “Your Guild Power,” and distinct damage/HP fields. **007975f0** consumes the WORD animation speed fields at attribute `78h` (physical) and `84h` (magic). All reads are bounded and repeated; changing pointers, torn sources and invalid values are discarded. Optional bonus read failures leave the ordinary watcher available. The adapter never writes game memory, requests debugger access or executes uploaded binaries.

Native fixtures cover stable/torn/empty bonus fields, class branches, speed fields and multi-monster matching/deduplication. Formula checks cover source validation, known subtotals, missing proc chances, 3% + 7% ignore, distinct magic/Raven effects and resource double-count prevention. Browser checks cover source confirmation/context exclusions/editing/reload, farming grouping/projection and independent overlay visibility/position/lock/reset persistence. Live Windows/Bless accuracy and overlay behavior remain untested.
