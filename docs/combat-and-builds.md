# Compact XP, overlay, target DPS and builds — MuTimer 0.6

## Update and XP overlay

Quit the previous app from its tray, extract the complete new ZIP into a separate folder, and open MuTimer.exe. Existing valid timers, favorites, event schedules and WAV selections are retained. The storage verification and archival recovery introduced in 0.4.1 remain enabled.

The XP page now uses a compact two-column table. It retains recent XP/hour, next-hour projection, session net gains/losses, average XP/hour, sampled time, current/next-level counters and ETA. **Show overlay** opens a separate 326-pixel-wide WPF window with the same statistics. Drag its title to move it. Expand **Overlay controls and measurement notes** to lock it and pass clicks through to the game, or adjust opacity. Its visibility, position, lock and opacity are saved. Close its × button or use **Hide overlay** to dismiss it; unlock from the main app before moving it again.

This is an ordinary topmost desktop window for windowed/borderless gameplay. Exclusive fullscreen may obscure it. It uses no game injection or graphics hook. Native overlay behavior and multiple-monitor/DPI handling still need live Windows testing. Closing MuTimer to its tray leaves the overlay available; quitting closes it.

## Target damage estimator

Connect the supported Main.exe in Settings, then open **Target DPS**. The app automatically chooses an Arkania Worm if exactly one eligible Worm or numeric DPS-label monster is visible. Otherwise choose a monster from the target list. Use **Reset test** before a controlled trial. Target/context changes start a new measurement; unavailable targets pause it. The counter shows a recent 30-second estimate, test-average estimate, summed observed numbers and sampled time. At least three sampled seconds are needed for a rate. Idle time while that target remains observable contributes to the average; observation gaps over five seconds do not.

**This counts visible damage on the selected monster from all attackers. It is not an attributed personal combat log.** Use an isolated, stationary Worm to approximate your own performance. It does not establish duel DPS against a player. PvE and PvP build profiles are separate from the counter's monster-target coverage.

The supplied client's damage packet handler has normal, perfect/cyan, excellent, critical, reflect, poison and damage-over-time categories. Its render-number records retain amount, position, color, scale and animation state, but **no attacker ID or original category flags**. The watcher matches newly observed numbers to a nearby selected monster's world position and classifies their colors using the recovered palette. Other visual effects may share colors, and position matching cannot distinguish overlapping targets.

The reader excludes red incoming numbers, the known SD palette, nonpositive/invalid values and known shadow copies. A complete normal-format double visual pattern is collapsed into one amount and recorded as a matching double pattern. The game's compact-number path can split one double hit into two numeric fragments; their amounts are summed, but double-proc attribution is not guessed. Missing fragments, missed samples, disabled/hidden numbers, slot reuse, render changes and other nearby attackers can bias the result in either direction. Initial/context/gap baselines discard existing numbers rather than replay them.

**Observed shares describe captured visual samples, not independent attack attempts or true proc probabilities.** Misses are excluded, compact fragments can duplicate an attempt, simultaneous procs can be represented by a single category, and server ordering is unknown. Perfect/cyan is not asserted to mean ignore-defense: the server-side meaning of that category has not been proven. The ignore row therefore remains **Not established**. Double patterns are a partial visual measure, not a complete proc rate. The interface does not invent confidence intervals or infer configured gear chances from total DPS.

An exact personal counter would need a feed containing attacker and target identity, actual HP/SD damage, type/overlap flags, sequence/timestamps and successful/eligible attack attempts. The supplied client retains insufficient information for that guarantee. MuTimer continues to use read-only process access; it does not patch, debug, inject into or write to the game.

### Worm's reported result

The supplied example **2140K DPS** converts to **2,140,000**. The app recognizes a numeric `DPS` label in a visible Arkania monster name, or an exact matching public gold notice, when one is present in those supported fields. It displays the last observed label separately as **aggregate only**. This does not recover the missing hit breakdown or identify its owner. If Bless draws the result through a different UI channel, it will not be read by this adapter; live testing is required to establish where this client's Worm result appears.

## Class detection and build comparison

**Stats / builds** defaults to automatic class detection from the same guarded client field used for event entry brackets. Evolved classes map to their base family. Live mode reads base Strength, Agility, Vitality, Energy, Command and maximum HP/mana/AG. Disable live mode to enter a manual scenario. Formulas are supplied for the five requested classes; other observed classes are labeled unsupported rather than assigned guessed formulas.

The **PvE** and **PvP** profiles retain separate manual bonuses, gear minimums, objective, proc rates, resource assumptions and target assumptions. Their default objectives are damage component and HP respectively; either can be changed. Gear/set bonuses and configured chances are **manual**, not extracted from inventory. Blank chances mean unknown; zero stat/weapon bonuses mean none configured. A configured 3% ignore rate and a 10% rate stay distinct and are never deduced from a cyan number or a Worm total.

The comparison shows current/proposed damage components, defense, HP, mana, speed contribution, combo component and marginal effects of up to 100 points in each stat. Command contributes only to Dark Lord. Resource-dependent formulas remain unknown when their required input is missing. Agility speed is a stat-derived contribution plus any configured gear speed; a manually supplied cap can suppress further increases. Speed is not automatically translated into attacks per second.

Proposed allocations show whether they require extra points or leave points unallocated. **Suggest redistribution for comparison** requires you to enter and confirm minimum base stats needed to retain your equipment. It keeps the current stat budget, class creation minimums and this tool's 32,767 comparison cap. The MG page establishes its all-32767 rule; exact server caps for every class remain unverified. A class change clears that confirmation. It searches in 100-point steps for the selected formula objective; this is not a global optimizer of the live server's damage or survival. It only fills the proposal. **It never resets or assigns stats in the game.** Check gear eligibility, weapon/skill performance, speed breakpoints, buffs, proc/SD/reflect interactions and a controlled trial before deciding to reset.

### Published formulas

The five linked official Wiki pages were read on **2026-10-12**. The coefficient catalogue is [class-formulas.json](../data/class-formulas.json). Source formulas use STR, AGI, VIT, ENE and COM below.

| Class | Damage components | Defense | Other included terms |
| --- | --- | --- | --- |
| [Dark Wizard](https://wiki.bless.gs/index.php?title=Dark_Wizard) | Min STR/24 + ENE/9 + MANA/70; max STR/12 + ENE/4 + MANA/60 | AGI/4 | Skill 200 + ENE/10%; combo ENE + MaxMana/2; Mana Shield ENE/4000 + MANA/2500%; Nova charge factors 1,4,8,20 |
| [Dark Knight](https://wiki.bless.gs/index.php?title=Dark_Knight) | Min STR/8; max STR/5 | AGI/4 | Skill 200 + ENE/10%; combo STR×1.3 + MaxHP/55; Fortitude VIT/150 + ENE/300% |
| [Fairy Elf](https://wiki.bless.gs/index.php?title=Fairy_Elf) | Min (STR+AGI)/6 + VIT/8 + ENE/4; max (STR+AGI)/4 + VIT/4 + ENE/2 | AGI/8 + VIT/10 | Combo .25STR + .25AGI + .35ENE + 3.5 defense rate; Heal/Defense/Damage/SD buffs from ENE and mana |
| [Magic Gladiator](https://wiki.bless.gs/index.php?title=Magic_Gladiator) | Battle: min STR/6 + VIT/14 + ENE/12; max STR/4 + VIT/7 + ENE/6. Energy: Wizard damage components | AGI/4 + VIT/14 | Combo STR + ENE + MaxMana/4 + MaxHP/50; first-strike formula STR/175 + ENE/75%, with published 125–700% bounds and 10-second condition |
| [Dark Lord](https://wiki.bless.gs/index.php?title=Dark_Lord) | Min STR/17 + ENE/35; max STR/8 + ENE/27 | AGI/5 | Skill 200 + ENE/10%; combo STR + ENE/2 + COM/2 + AG/2; critical buff COM/10 + ENE/30; illustrative Electric Spike HP term |

Magic Gladiator's additional rule is active only when all four base stats equal **32767**: unused points add defense `/2`, HP `/1`, min physical damage `/8` and max `/4`. The comparison avoids adding an already-active HP bonus twice when its observed maximum HP is the baseline. The first-strike raw formula is labeled before bounds; it is not used as a continuous multiplier in the ordinary damage proxy.

Maximum mana is used as the model's input to bare `MANA` terms, and maximum HP to the illustrative bare `HP` term. The pages do not fully establish whether every such term uses current or maximum resources, server rounding or caps. Dark Lord's bare `AG` combo term is undefined by its page; it is a separate manual input and is **not automatically equated to Agility or the AG gauge**. Nearby party mana for Electric Spike is unavailable. Mana stays fixed during Energy comparisons unless you enter its gain per point. Added HP uses the Wiki's 3 HP/VIT for Knight, 2 for the other classes, and any entered bonus; additional server modifiers remain unverified.

### Optional proc/target scenario

The extra scenario is **off by default**. It requires configured critical, excellent, double and ignore chances, target flat defense and target reduction. It assumes critical/excellent outcomes are mutually exclusive; their sum must be at most 100%. Ignore/double are assumed independent. Critical uses maximum modeled damage plus its entered bonus; excellent uses the maximum times an entered multiplier plus its bonus. Defaults **1.2× excellent** and **2× double** are editable assumptions, not verified Bless rules. Armor is modeled as a flat subtraction, bypassed on ignore outcomes. Target reduction is applied afterward. An entered landed-hit rate can turn expected damage into a scenario DPS.

This illustrates how, for example, changing 3% ignore to 10% can change the outcome against the same assumed armor. It does not establish the server's actual roll order, eligibility, interactions or coefficients. Combo triggers, SD, reflect, true PvP damage and caps are not folded into that damage estimate. True PvP bonus is recorded as an assumption for reference. Player damage reduction is used separately for an illustrative `HP/(1-reduction)` value against reducible damage; it is not a complete PvP survival calculation. Unknown/mutually incompatible inputs leave the estimate blank.

## MP3 alerts

Settings → **Choose sound** now accepts PCM WAV and standard MPEG Layer III MP3 files, up to **30 seconds / 10 MB**. MP3 frame headers, metadata bounds, supported rates and duration are checked before copying into `%LOCALAPPDATA%\MuTimer\Sounds` under a content hash plus `.mp3`. WAV selections from earlier versions still work. MP3 uses Windows media playback; a decoder or duration failure reports a sound error and falls back to the built-in sound, without blocking storage or the watcher.

ID3v2 metadata and trailing ID3v1 tags are supported. Free-format or non-Layer-III audio and some unusual tag layouts are rejected. Use **Play preview** and enable the desired timer/event/favorite audio switches. Actual Windows decoder/output-device behavior remains untested in this Linux environment.

## Validation and scope

Native fixtures cover actual-build stat offsets, point stability, category palettes, exclusion of incoming/SD numbers, baseline/gap/slot handling, target-position filtering, double visual deduplication, compact fragments and MP3 structure/duration. An encoder-generated VBR MP3 passed the validator. Formula tests cover all five classes, the MG 32K rule, missing inputs, priorities, speed caps, constrained same-budget proposals and different ignore scenarios. Browser checks cover compact XP, overlay messages/settings, live class/base stats, editing during observations, PvE/PvP separation, target damage, reported Worm labels, scenario inputs, MP3 state and reload. Storage, event and timer regressions remain enabled.

Live Windows/Bless reads, rendering conventions, personal damage accuracy, overlay/fullscreen/DPI behavior and audible playback are **not validated here**. Treat this as a preview integration and a formula comparison tool.
