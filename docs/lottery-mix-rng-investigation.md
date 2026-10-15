# Lottery, Chaos Machine and RNG investigation — 15 October 2026

Inspected the installed files under `C:\Games\Bless Reforged`, targeted disassembly of the saved October 13 executable, decoded local data tables, and two existing decoded traffic recordings. No new game attachment, live capture, lottery purchase, crafting attempt or server probe was performed for this investigation. The quest work remains separate and unchanged.

The executable still matches SHA-256 `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`. This is targeted native disassembly, not recovered complete Bless source or possession of their game-server files.

## Findings

| Area | Evidence found | What it establishes |
| --- | --- | --- |
| Lottery status | A saved inbound `C1/0D` notice contains tickets and feeding values | MuTimer can potentially track the server-reported values without knowing the RNG |
| Lottery rules | Official wiki describes six reward groups and cumulative feeding | Published behavior; no numeric base weights, increment or reset implementation recovered |
| Chaos Machine | Local `mix.bmd`: 164 recipes in 14 categories | Ingredient requirements, formula tokens, base caps and cost parameters are available for a preview calculator |
| Server rate override | `FB/0C`, byte 4, stored at `009e3c0c` | The client can replace its locally calculated displayed rate with a received positive value |
| Client PRNG | MSVC-style generator at `0086935e` | A local PRNG exists; no demonstrated link to authoritative lottery, crafting or boss-loot outcomes |
| Boss drops | Models, item definitions and received drop observations | No authoritative boss item-bag probability table located in the inspected installation |

## Lottery: concrete packet evidence

The previously supplied `bless-test.pcapng` decoded recording contains this inbound notice at **2026-10-14 21:49:39.434 Europe/Riga**, approximately four seconds after that stream's character-session join response:

```text
Lottery tickets: 0 | Feeding the lottery: 303
```

```text
C13B0D011000000000000000004C6F7474657279207469636B6574733A2030207C2046656564696E6720746865206C6F74746572793A2033303300
```

This is a 59-byte C1 frame, opcode `0D`, notice type `01`. Message text starts at byte offset 13. **303 is the reported feeding value, not an established percentage, ticket count, RNG seed, or prediction of the next reward.** It is a historical reading, not the current account balance. A single observation cannot establish the feeding increment, a denominator, whether changes are account- or character-scoped, or a reset curve.

The [official new-server lottery description](https://wiki.bless.gs/index.php?title=Lottery_-_new_servers) says tickets are purchased through the website and used through `/lottery`. It describes six reward groups, including a 500-ticket jackpot, with rarer top rewards. Feeding improves the chance of the two leading groups; a top win resets that improvement. The page does not give the numeric weights or the feeding formula. The [services overview](https://wiki.bless.gs/index.php?title=Services_overview%2Fen) also describes weekly resilience rewards and daily ticket-use rankings. These published descriptions are not a reconstruction of the live server implementation.

The executable contains the label `Lottery Tickets` at `008b1af4`, referenced near `00510bc6` and `00511075`. One inspected use selects a currency label for display. No ASCII or UTF-16 literal `/lottery` was located in Main.exe, and no lottery text was found among the decoded Text.bmd records. This limited negative result does not prove the feature is absent: server-handled text commands need not have a dedicated client implementation.

## Local Chaos Machine data

`Data/Local/mix.bmd` is **107,640 bytes**, SHA-256 `a07d21deb0716e70b3029397467b7e6b2053430fb401bc08360447293e2f6ca8`. The native loader at `004b6270` reads a 56-byte header, then 656-byte recipe records. Each block restarts the `FC CF AB` XOR cycle. The 14 header counts are:

```text
139, 1, 1, 2, 2, 2, 4, 1, 4, 3, 1, 1, 2, 1
```

They sum to **164** and consume the entire file exactly: `56 + 164 × 656 = 107640`. All records pass bounds checks for at most 32 formula tokens and 8 ingredient rules. There are 664 ingredient rules in total and no unknown operation codes in this file. Text.bmd also decodes completely into **2,916 records**, allowing recipe names and help-text IDs to be resolved.

Important recipe record fields:

| Offset (hex) | Meaning |
| --- | --- |
| `00`, `04` | Recipe index and mix ID |
| `08`, `14`, `20` | Three name, description and advice text IDs each |
| `2c`, `30`, `34` | Width, height and required level |
| `38`, `3c` | Zen calculation type and parameter |
| `40`, `44` | Formula token count and up to 32 operation/float pairs |
| `144` | Base rate cap |
| `148`, `149`, `14a` | Mix/charm option bytes |
| `14c` | Up to eight 40-byte ingredient constraints |
| `28c` | Ingredient constraint count |

The layout resembles the [reference MU client MixMgr structures](https://github.com/oXaa/muonline-client-sources/blob/master/MixMgr.h). It is independently supported here by the exact executable loader, evaluator offsets, decoded records, text lookups and complete file consumption. Reference source is not proof that Bless runs that repository's server code.

Examples **from the installed client table**:

| Recipe | Local formula / cap before charm and override |
| --- | --- |
| +10 / +11 common variants | `50 + LUCK_BONUS`, cap 75%; other variants also exist |
| +12 / +13 common variants | `45 + LUCK_BONUS`, cap 70%; other variants also exist |
| +14 / +15 | Multiple ingredient-specific variants; base caps range from 30% to 65% |
| First wings | `ITEM_VALUE / 20000`, cap 100% |
| Second wings | Value-based formula using wings and excellent items, cap 90% |
| Condor feather | Set-item-value formula, cap 60%; variants use different divisors |
| Third wings | `EXCELLENT_VALUE / 600000 + 1`, cap 40% |
| Fourth wings | Initial mix cap 90%; a separately named upgrade recipe has cap 100% |
| Fifth-wing recipes inspected | Base-cap token, cap 100% |
| Piece / fragment of horn | Base-cap token, 70% |
| Broken horn | Base-cap token, 50% |
| Horn of Fenrir | Base-cap token, 30% |
| Black / blue Fenrir | Equipment-value formula, cap 100% |
| Violet Fenrir | Base-cap token, cap 90% |

Do not apply a row to every item of that name: multiple recipes have different ingredient ranges, flags and rates. Recipe text includes historical names and generic UI descriptions. These values are client preview data, not a guarantee that the current realm's server uses identical outcome odds. The [official pet crafting guide](https://wiki.bless.gs/index.php?title=Pets%2Fen) independently publishes 70/50/30% for the three red-Fenrir stages.

### Native calculation and received override

The inspected flow at `004b462d–004b46ef`:

1. Evaluates the selected recipe's token formula through `004b5f60` and converts the result to an integer.
2. Clamps it to the recipe's `+144` base cap.
3. Adds the charm bonus when recipe `+149` is `A`.
4. Caps that result at 100.
5. If global `009e3c0c` is positive, **replaces that result with the global value**.

The luck operand returns 25 or 0 at `004b60ef`, depending on the tested option flag. The override's setter at `00655737` copies received byte `packet[4]` into that global. Dispatch tables map the path to **opcode FB, subcode 0C**. This packet carries a displayed-rate input, not a recovered RNG state. No such override frame was found in the two inspected saved recordings; the packet meaning is statically traced rather than validated by a crafting session. No crafting session was initiated.

## RNG and boss drops

At `0086935e`, the executable contains the usual MSVC-style local PRNG recurrence:

```text
state = state * 214013 + 2531011  (32-bit wraparound)
result = (state >> 16) & 32767
```

The state is fetched through a per-thread runtime structure. Finding this function does **not** identify the server's generator, seed, weighting or selection algorithm. No inspected lottery or boss-drop result was demonstrated to be selected by this local routine. Cryptographic-library RNG strings also exist in the executable; their presence is not evidence of lottery logic.

`Data/Custom/Config/Monster.dat` explicitly defines monster models, scaling, folders and animation/sound names, not item-bag probabilities. `ServerRates.ini` contains **experience multipliers only**. Item.bmd defines items, while MonsterSkill.bmd concerns monster skills. No authoritative server-side drop-bag files or lottery weight configuration were located in the inspected installation. Receiving an item or observing a drop establishes an outcome, not the probability that generated it.

A valid crafting calculator can use a known effective success probability to show expected attempts or failure risk. Lottery feeding needs its per-attempt probabilities or a verified feeding curve: a fixed-probability calculator would omit the documented changing odds. Neither approach predicts a particular next outcome from the currently available evidence.

## Artifacts and reproducibility

Generated files are in ignored `artifacts/economy-research/`:

- `manifest.json`: file sizes, hashes, PE sections and complete Text.bmd parse bounds.
- `mix-recipes.json`: all 164 recipes, formulas, caps, costs and ingredient constraints.
- `mix-rate-summary.json`: selected crafting rates, with variants preserved.
- `text-records.json`, `exe-strings.json`: relevant text and binary references.
- `binary-evidence.json`: targeted exact-build disassembly and override routing.
- `saved-capture-search.json`: the lottery notice and counts from **2,382 + 9,060 = 11,442 saved frames**. No rate-override frame was found in those recordings.

```powershell
node scripts/research/inspect-economy.cjs 'C:/Games/Bless Reforged'
node scripts/research/search-economy-captures.cjs artifacts/packet-diagnostics/bless-test-wire-2/decoded.jsonl artifacts/packet-diagnostics/hour-27652-full/frames.jsonl
python scripts/research/inspect-economy-code.py 'C:/Games/Bless Reforged/Main.exe' artifacts/economy-research/binary-evidence.json PATH_TO_CAPSTONE_MODULE
```

These are research tools and documentation. No new lottery automation, rate predictor, capture service or RNG calculator was added to the app in this task.

## Follow-up: implementation access

The user reported authorization to investigate changing the lottery odds, but could not identify an authorized repository, server-files location or test host. A follow-up search of the available workspace and installed Bless game files did not locate a game-server executable, lottery configuration, source project or item-bag configuration. Public searches did not locate a server-side lottery implementation demonstrably belonging to Bless Reforged.

Generic MU emulator repositories include lottery-related settings, such as [this separate emulator's Custom.dat](https://github.com/LouisEmulator/Main5.2/blob/main/MuServer_Season_5_Update_15/GameServer/DATA/GameServerInfo%20-%20Custom.dat). There is no established connection between that implementation and Bless's personal lottery or feeding curve; its settings cannot be treated as Bless's odds.

The remaining prerequisite is an access path supplied by the operator: an accessible repository, a local server-files backup, or an authorized test host with a configured account and defined test scope. The operator does not need to locate the lottery functions first; those can be identified after access exists. No lottery probabilities have been modified, and no production-server access or probing was attempted in this follow-up.
