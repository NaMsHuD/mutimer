> Historical 0.9.0 documentation. Quest Helper was removed in 0.9.1; see [current loot/minimap instructions](loot-and-minimap.md).

# Loot, quests and minimap · 0.9.0

The new **Loot**, **Quests** and **Minimap** tabs retain English/Russian controls and the namshud watermark. Existing timer and build settings migrate without reset.

## Stationary pickup

Start watching the supported Main.exe, turn **off its built-in pickup setting**, leave its attack/autoclicker settings as needed, then enable **filtered Space pickup** in Loot. Return to the game. Arming is for this connection only and is not restored on restart/reconnect. Individual filters are saved. The tray menu also has **Stop pickup**.

The 23 filters cover the wiki-listed jewels and Gemstone, Satan/Imp, Devil's Eye +5/+6, Devil's Key +5/+6, Scroll of Archangel +5/+6, Blood Bone +6/+7, Splinter of Armor, Blessing/Bless of Guardian and Claw of Beast. Every item and each requested ingredient level has its own toggle. Names come from the loaded client's item-name table; custom item IDs are not guessed. Unknown names and other levels are excluded. Jewel bundles and unlisted jewel types are not inferred from similar names.

The exact uploaded build's `00533fd0` scans live/visible dropped items by **slot order** and chooses the first one within **300 world units** (3 tiles), using full XYZ distance. Its Space branch sets `0859dacf = 1` and calls `007643c0`; that branch bypasses the walking/reach check at `00764fea`. The app uses only normal Windows Space key down/up input. It sends no clicks, mouse motion, movement keys, packets, remote calls or game-memory writes.

The app's conservative request cap is **150 world units / 1.5 tiles**. If the first Space target is unselected, unrecognized, the wrong level or outside that cap, the app waits and shows the blocker. It never presses Space intending to skip an earlier item. **Space cannot selectively jump over ordinary loot**; filtered pickup will be blocked in that situation. A changed drop order between observation and the game's processing of input can still select a different item; normal keyboard input is not an atomic item-specific API.

Additional gates require a current stable hero position, at least 800 ms stationary, the exact foreground game window (HWND at **05ae31d8**), no chat focus, no held Space/modifier, a disabled native picker, and no pending pickup response. The entire relevant ground-item table is read twice and rejected on changing identities/coordinates/visibility. Immediately before input, it is read again, along with the hero, settings and context. Loaded Space/no-walk code is compared with exact-build instruction proofs. Pulse attempts are no more frequent than every 800 ms; Space is released in a finally block on cancellation. Input failure disarms pickup. “Space sent” is **not** confirmation of inventory acquisition: the game/server handles ownership, inventory capacity and acceptance.

Exact-build evidence: dropped items start at **085e1fd8**, 1000 records of **2d0h** bytes; type is `+2`, encoded level `+4` (`>>3 & 15`), live `+70h`, visible `+78h`, world XYZ `+174h/+178h/+17ch`. `007d60c0` writes these fields. `007c2940` formats names from the pointer **084b9954** with **54h**-byte entries. The UI root is **00a71a68**, its autoclicker pointer is `+b4h`, and picker flag is `+139h` (verified getters/config reader `00592a30` / `004bc2b0`). Chat controls use the chat pointer `+1ch`, child controls `+24h/+28h`, and edit HWND `+70h`; the guard compares Windows GUI thread focus. Pending pickup is **009e97f8**.

## Quest helper

Choose Quest Master or Random daily quest and enter the current target/objective. Killing and quest-drop collection are supported as scenarios; item collection needs an explicitly entered drop chance. The exact task list and monster HP/defense are not present in the supplied executables as a verified Asgard quest catalogue. Enter values for the actual target. There is no invented task number mapping or inferred drop probability.

You can paste `[RQuest] Killed Iron Wheels [166/635]` or an equivalent `[Quest]` progress line. The helper imports the target and confirmed count into the corresponding profile. It does not read guild/ordinary chat or automatically treat nearby deaths as quest credit. Observed matching deaths are shown separately. The known Iron Wheels quest label can match the client's Iron Wheel name. A new target clears the previous enemy stats and manual combat benchmarks.

Timing uses entered target DPS or the live current-target meter after **solo-attacker confirmation**, a matching target name and enough current observation (at least 3 seconds). The meter contains all observed attackers; ownership is not decoded. Actual measured damage incorporates rendered procs without inventing their independent chances. Confirm manual DPS and incoming damage for the current target/build; changes to observed/configured build or target invalidate that benchmark. Buff sources follow the existing PvE ledger's per-session activity confirmations and context exclusions. No full inventory/equipment decoding is added.

For kill objectives, time is remaining count × HP/DPS, plus entered waits between kills and travel/setup. For collection objectives, expected kills are remaining items / entered drop probability, rounded up; this assumes independent drops and collection of every quest drop. It is an expectation, not a deadline or probability guarantee.

Survival uses maximum/current-build HP as a **full-HP starting assumption**, measured post-defense incoming DPS minus sustained entered healing. An optional ordinary-hit model uses entered enemy min/max damage, hit frequency, the known stat/configured gear defense component and entered damage reduction. It excludes enemy critical/excellent/ignore/elemental rules and unknown hit chances. Time per kill at or beyond survival time is flagged as risky. This compares one uninterrupted fight, not guaranteed survival through the entire quest.

When at risk, the helper recommends improving HP, damage reduction, healing or gear and links to the PvE build comparison. It selects an HP comparison goal; it does not execute stat resets or equip items. The existing build advisor enforces creation/gear minima for reset proposals and reports missing requirements.

A stats-only completion success percentage cannot be established from the retained fields. **Recorded success rate** instead uses user-recorded wins/failures for the same target, objective and observed/configured build, with a Wilson 95% interval. Changes isolate comparisons. Missing inputs leave estimates blank. Recorded attempts and profiles are persisted; transient nearby deaths are not.

Official rules checked 12 October 2026:

- [Quest Master](https://wiki.bless.gs/index.php?title=Quests&oldid=25758): NPC in Arkania, `/quest` hints, permanent stat rewards, one completion per main quest. Level-reward quests: 74, 89, 105, 124, 143, 163, 181, 199, 229, 259, 299; the wiki recommends completing below level 300.
- [Random quests](https://wiki.bless.gs/index.php?title=Random_quests&oldid=27745): main quest 50 unlock, 10 per day, `/skipquest` once per day and a 2500 permanent quest-point cap. Verify current Asgard rules. The optional entered daily count rolls over on the app's Europe/Riga date; it is not read from the server.
- [Jewels](https://wiki.bless.gs/index.php?title=Jewels): documented jewel names used by the filter list. Wiki reward chances are not treated as combat completion chances.

## Desktop minimap

The map preview and optional separate desktop overlay show loaded terrain geometry, your current position, observed mobs and named valuables. Enable it in Minimap; drag its header, hide it, lock for click-through, change size (200–400 logical pixels), opacity or zoom (1/2/4/8×). Position and visibility persist. XP/DPS overlays remain independent. A desktop overlay works best with a windowed/borderless game.

The exact terrain loader `007d21b0` populates **089b2490**, a 256×256 WORD array. The reader compares two buffers, validates flags and context, and retains no-move/no-ground/safe-zone flags. The view draws collision geometry, not a fabricated texture map. Hero XYZ at `+40ch/+410h/+414h` is verified against tile fields and converted at 100 world units per tile. X increases right; Y increases upward. Markers cover only what this client receives; no player/account markers or map-wide spawn claims are added. Unreadable terrain produces a coordinate grid with an explicit status; stale/disconnected observations clear markers. This geometry still does not label Bless's unverified Dungeon 1/2 timer boundary.

## Validation and limits

Native parser/policy fixtures test all gates, slot blocking, ingredient levels, torn reads and loaded terrain. Pure helper models test timing, healing, build invalidation, explicit drop rates, progress parsing, empirical uncertainty and projection. Browser/bridge checks test filters, connection-only arming, quest profiles, map settings/close/move callbacks, language and saved-state migration. Windows cross-builds check packaged assets. **Live Windows/Bless reads, normal Space input, actual pickup acceptance and native overlay dragging remain untested in Linux.** The exact executable version guard remains; no game binaries are executed or bundled.
