# MuTimer 0.13.0 — supplied-client review build

This build uses the original installed client archive supplied for this work. `Main.exe` is 6,324,224 bytes with SHA-256 `cb4d0f113c2683409bfde3899beccb35eab21e49d6d65036cbbda2ca771c1bb7`; `Launcher.exe` is 1,367,040 bytes with SHA-256 `a18e98f406f1031fa5b416f5734d55be0a4103df742e4df93fc444ee95050314`. Both match the existing supported profile. Inspection was static; the executables and installer were not executed. Game assets, configuration, crash dumps and the uploaded archive are not included in MuTimer's packages or repository.

## Pickup rebuild

The old `PickupSession` and `PickupController` have been replaced by `PickupEngine`, which owns target qualification, item policy, pending outcomes, bounded retry identities, counters and diagnostic history. Existing filter IDs and saved interval, retry, radius and filtered/unfiltered settings remain compatible. A target must appear in two coherent observations; unreadable samples invalidate qualification. Visibility/name changes do not reset exhausted retries. An unresolved request prevents a new target from replacing its outcome. Context changes clear target/request state while retaining connection counters.

The built-in collector toggle remains telemetry rather than an action gate. Ordinary Windows Space input is the available integration. Native first-slot selection, XYZ range below three tiles, foreground, stationarity, chat/held-key, playable viewport, pending-request and final preflight checks remain enforced. The native modal field at `00a70f6c`, returned by `00535dd0` and checked before Space in `00533fd0`, is also checked. One pulse owns key-down/key-up, including cancellation and request races.

Viewport inspection follows `005929c0 → 00593d10 → 00544a30`: the first function returns the **address** of the global UI object at `00a71a68`, whose first field points to the manager. Its map head is at manager+`c`; node key/object fields are `10`/`14`. Visibility dispatches through vtable+`18`. Besides the original getter at `004ba940`, the reader accepts verified simple `mov al,[ecx+displacement]; ret` implementations and validates their flag. Unsupported getters retain the narrow fallback and expose the failing UI ID/function. An early pointer-depth hypothesis was rejected during disassembly; no extra dereference remains.

Panda research from the earlier exact-client audit remains applicable because the executable hash matches. Its internal routines `0083e550`, `0083f4d0` and `008417b0` can select item slots; they are not a documented external collector interface. The reference MU Helper implementation is not supported by this installed client. No pet routine, game-memory write, injected call, client patch or packet-sending interface is used. See [the Panda findings](automatic-gear-and-pickup.md).

**Pickup collection is not verified.** Accepted Windows input and observed requests are evidence of an attempt, not inventory acquisition. Disappearance is not counted as collection. `confirmed_pickups` remains null because no supported inventory confirmation feed was verified. A filtered first item can still block a later valuable item; the app cannot safely turn ordinary Space into an item-specific API.

## Received character information

Nearby class now comes from stable character byte `17` rather than remaining null. The exact client writes the hero's attribute class to it at `0065b1da`; the received-character path converts a packet class through `00691630` and stores it at `00664fca`. Base family uses its lower three bits.

The received concealed-character path also uses kind `128`, while ordinary player records use kind `1`. Those concealed records can appear in Enemy Info, but their name is explicitly Unknown and cannot reuse a cached identity. This respects the native path that blanks names at `006650f3`.

Rendered gear records at `124`, `144`, `164`, `184`, `1a4`, `1c4`, `1e4`, `204`, and `224` supply visible models, upgrade levels and excellent flags. `006bacf0` establishes standard equipped-item model = item type + `63f` and the level/option fields. Enemy Info labels this as received rendered gear; it has no verified defense, requirements, ancient variant, full inventory, build, official gear score or attack attribution. Unavailable values remain unavailable; estimated gear score requires actual attributes and is not inferred from visible armor.

Own equipment sampling no longer depends on a simultaneous successful base-stat sample. Character/equipment read errors are exposed, and manual build controls remain available. This does not fabricate missing automatic stats. Nearby level, guild, attributes, full combat statistics and per-player damage are still unsupported by the verified feed. Aggregate monster DPS remains separate.

## Original assets and observed animation

The viewer now resolves **native rendered asset identities** from the model table at pointer `05ae35b8`, stride `11c`. Each loaded header provides its stored name and mesh/bone/action counts. The disk catalogue matches those fields to installed BMD data. Ambiguous identities require a proven native default-skin mapping or an exact verified standard-item mapping; otherwise the part is unavailable. This also avoids choosing a generic class body when a coherent native rendered sample is missing.

Evidence includes `007f8310` model indexing, header copies/count assignments at `0068781f–00687849`, equipment model selection in `006bacf0`, and the skin variant calculation in `0069a940`. Default class skin families loaded at `00808cb0` include the Class/Class2/Class3 filename conventions. Standard BMD 10/12 and both supplied `BMD`/`Bmd` signatures are supported. Native version-12 loading at `006876b6` uses the declared payload length; the reader now permits exporter footer bytes beyond that payload, while strictly validating the decoded geometry.

The supplied asset audit decoded **1,115 geometry files**, excluded **32 data-table files** that happen to use `.bmd`, and rejected two models: `Player/HelmMale20.bmd` has invalid UV data; `Item/dark_05.bmd` has invalid coordinates. Those models remain explicitly unavailable. Geometry, textures and bone compatibility are validated; no replacement files from another client are bundled.

Action and frame come from character+`316` and +`398` (object+`16`/+`98`). `00682570` changes the action and resets its frame; `00691650` uses them during animation. The companion follows supported action clips from the installed `player.bmd`, using observed frames instead of naming or inventing an animation state. Pose sampling shares the existing observer cadence; definitions are cached and sent when the action changes. Rendering stops while hidden; pose input uses the current session and freshness checks.

The preview keeps its separate docking/resizing/topmost controls and removes the equipment/statistics panel from its visible layout. Real supplied assets assembled and rendered in the browser test, including armor, weapon, shield and wings; the screenshot uses **explicit fixture equipment**, not a claim about your current character. An observed-frame fixture also applied a different real asset action. [Supplied-assets screenshot](screenshots/supplied-client-character-0.13.0.png) shows labeled fixture equipment, not your current character.

**Exact gameplay appearance remains unverified.** Native enhancement/material shaders, cloth, aura/particle effects, costume transformations, special attachments and orientation are not fully reproduced. These remain explicit limitations even though the archive contains shader files. Unsupported/missing parts are reported. Restart MuTimer after replacing installed game assets so its catalogue refreshes.

## Enemy Info, limits and notifications

Enemy Info replaces the prior DPS Table settings section. It starts collapsed, saves its open state and contains the received-player table, inspector, existing Player Names control and overlay settings. Nearby player limits are **5 (default), 10, 15, 20, Unlimited**. The same filtered/sorted roster feeds the application and native overlay. Unlimited includes all currently received records, up to this client's character-table capacity, rather than a previous eight-row overlay cutoff. The overlay scrolls within a bounded height when unlocked.

Distance is the default sort. DPS sorting uses only attacker-attributed values; otherwise distance determines order. Selecting a player expands the inspector. Stale or limit-excluded selections clear. Existing native overlay scale/color/opacity, click-through and shortcut behavior remains available.

Desktop Notifications starts collapsed and saves its open state. Its main enable/disable toggle remains visible outside the collapsed settings, and existing warnings, placement, duration, audio, animation, quiet hours and event/boss controls remain intact. New controls have Russian translations.

## PvP Death Log and floating detail window

The log implements enable/disable, saved collapsed state, a persistent rolling five records, duplicate rejection and Clear History. Confirmed-event details support killer, class/level, damage type/amount, incoming total, verified attack speed or explicitly estimated observed attacks/second, distance, skill, time/location and evidence source. Missing killer/type/speed fields display Unknown. Automatic display, duration, animation, sound, opacity, scale and saved position controls are implemented. Clicking a record requests a separate topmost, nonactivating native window; dragging its header saves placement. Manual windows remain until closed; automatic windows expire. Existing notification preferences are independent.

**Automatic PvP recording is unavailable for this client.** The exact death handler `00651b30` sets the victim's death state, but the observed fields do not retain a reliable PvP cause, killer or incoming hit sequence. `HeroDeathObserver` detects a stable self alive-to-dead transition, suppresses duplicates/reconnect baselines and publishes it as **unclassified**. Such deaths are not entered in the PvP history. The application never attributes a kill to the nearest player, current target, damage color, skill byte or an animation. Simultaneous attackers/reflection cannot be resolved without attributed events.

The history accepts only confirmed self-PvP events with a source and current timestamp. No such native event producer was verified in the supplied build, and no simulated records or demonstration kills are inserted in the app. Automated tests exercise that data contract and the popup bridge with explicitly labeled fixtures. This is completed log/storage/popup infrastructure, not verified automatic PvP capture. A supported server/client encounter feed is needed to populate it reliably.

## Windows test and build instructions

1. Quit the old MuTimer tray instance, extract the complete 0.13.0 Windows ZIP to a new folder and start MuTimer.exe. Keep Web/Assets beside the executable; install Microsoft Edge WebView2 Runtime if needed.
2. Start your supplied Bless client normally, refresh the client list and Start watching. Open Appearance → character window → Game files. Compare your actual gear, idle/movement/attack/death animations and any missing-part messages with the game.
3. Test pickup with built-in collection OFF, then ON: one nearby selected drop, stationary hero, game foreground, chat closed and cursor in the world. Check actual inventory. Copy Loot diagnostics after each run, including the viewport error when unverified. Then test filter blockers, full inventory, movement, chat, request races and unreachable items. No success claim should be made before actual inventory acquisition.
4. Compare Enemy Info and overlay for each limit/sort, concealed names and gear changes. Exercise drag, docking, resizing, click-through, hotkey and saved positions on both windowed and borderless game windows and monitors with different DPI. Desktop overlays may not cover exclusive fullscreen.
5. Check that ordinary/unclassified deaths do not enter PvP history. Automatic PvP population is unsupported in this build; the log will stay empty without confirmed data.

For source builds, use the pinned .NET SDK in `global.json`. The offline renderer is committed; Node is only needed to regenerate it. From the repository root:

```sh
python3 scripts/sync-web.py
bash scripts/publish-windows.sh
```

Equivalent PowerShell build commands:

```powershell
dotnet restore src/MuTimer.Desktop/MuTimer.Desktop.csproj -r win-x64 --locked-mode
dotnet publish src/MuTimer.Desktop/MuTimer.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts/publish/MuTimer
```

Copy the full published folder, including Web/Assets. The package bundles .NET, not WebView2 or game assets. Linux cross-publishing and browser/native-model checks cannot validate Windows game permissions, actual collection, exact appearance, native floating-window focus/DPI/backdrop behavior or long-session CPU/GPU usage. See [delivery evidence](delivery-0.13.0.md).
