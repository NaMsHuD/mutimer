# Loot and minimap · 0.9.1

Historical behavior for 0.9.1. Current viewport/range, terrain, diagnostics and pickup instructions are in [0.10.0 automatic gear and pickup](automatic-gear-and-pickup.md).

Quest Helper, its navigation tab, calculations and quest observation callbacks are removed. Existing quest fields are left inert in old saved data so updating does not reset timers, filters, builds or overlays.

## Automatic pickup setup

1. Quit the older MuTimer from its tray and extract the whole 0.9.1 ZIP into a separate folder.
2. Start Bless and connect its supported Main.exe in Settings → Start watching.
3. **Disable “Enable auto pick-up (press SPACE)” in the game autoclicker.** That collector picks everything and cannot be filtered by this app. Attack settings can remain enabled.
4. In MuTimer → Loot, select the valuables and enable the app's pickup checkbox once for this connection.
5. Return to the foreground game, stand still, and leave the pointer over the left part of its playable world area. **You do not press keys:** the app sends normal Space down/up automatically when its gates pass.

The 23 saved filters cover the ten listed jewels, Gemstone, Satan/Imp, Devil's Eye +5/+6, Devil's Key +5/+6, Scroll of Archangel +5/+6, Blood Bone +6/+7, Splinter of Armor, Blessing/Bless of Guardian and Claw of Beast. Names come from the loaded English client table; unknown names and other ingredient levels are excluded. Pickup is disarmed on disconnect/restart and can be stopped from the tray.

### Exact client findings and limits

The supplied build's Space handler at **00533fd0** selects the first live/visible ground item by slot order within **300 world units / 3 tiles**, using XYZ distance. Its branch sets **0859dacf** and calls **007643c0**, bypassing walking at **00764fea**. Loaded instructions are checked before input. The app additionally caps requests at **150 world units / 1.5 tiles**, requires 800 ms stationary, foreground main HWND, no chat/modifier/Space input, disabled built-in picker, a stable context and no pending request. Item/hero preflight reads recheck identities, coordinates, filters and slot order immediately before input.

**Space cannot skip an ordinary first drop.** The app pauses rather than deliberately collecting an unselected item to reach a later valuable. A drop-order change between observation and input processing can still change the target: normal keyboard input is not an atomic item-specific API. Selective normal mouse clicking was investigated, but the native click route includes pathfinding/movement and has not been established as a stationary substitute. This release does not promise every selected valuable will be collected or that server ownership/inventory checks will accept it.

Further static inspection found the Space handler also checks mouse coordinates against a playable rectangle using **004dae00** and **007b3160**. The maximum width is reduced by open panels; its minimum common width is 260 logical pixels, with height 429. MuTimer uses this common left-hand area conservatively, without moving the mouse. Mouse coordinates are read at **08b1eaf0/08b1eaf4**. If the pointer is outside it, the UI reports a pause instead of sending ineffective input.

The native key updater at **004db7a0** polls the high bit of GetAsyncKeyState per frame and stores press/hold states 2/3 in its key table; the Space byte is **00a70b20**. Input now stays down for up to 200 ms, sampled every 20 ms for a key-state observation and an expected pending pickup slot at **009e97f8**. It stops early on a pending request or a changed eligibility gate and always releases Space in finally. Attempts are at least 800 ms apart. This increases the observation opportunity at low frame rates; it does not prove that the previous user's failure was solely a short key pulse.

Loot shows the current blocker, last attempt and whether Windows accepted input, a client key transition was observed, and the expected pickup slot was observed pending. A pending request is not proof of inventory acquisition; a fast completed response may also escape polling. **Copy pickup diagnostics** exports a bounded snapshot of settings/status/drop names and the last attempt, without the terrain bitmap or account/chat data. If pickup still fails, send this report while a selected valuable is in range. Input/clipboard/map failures remain optional operation errors, distinct from storage errors.

Ground items remain **085e1fd8**, 1000 records of **2d0h**; type +2, encoded level +4, live +70h, visible +78h, XYZ +174h/+178h/+17ch. Names are at pointer **084b9954**, entries **54h**. UI root **00a71a68** → clicker +b4h → APickup +139h. Chat controls use root +1ch, children +24h/+28h and edit HWND +70h. Only read-only observations and normal Windows keyboard input are used; no game binary is modified or shipped.

## Minimap

The preview and optional desktop overlay now use clearer colors, cached vector terrain contours, sharper outlined markers, a north indicator and rounded framing. Browser drawing respects display pixel density; WPF uses high-quality scaling and vector outlines. Preview and overlay retain zoom, size, opacity, movable header and click-through lock. XP/DPS overlays remain independent.

Positions are published at up to **10 Hz** (previously 2.5 Hz), using the existing 100 ms game-observer loop. Loot reads remain every 400 ms. Actual cadence depends on process reads, input attempts and UI scheduling. Moving-character positions can render from a valid current sample, while pickup still requires stable stationary samples. Terrain is sent only when newly read or the map/session changes, cached independently of faster position packets, and available when the overlay is opened after watching starts.

The terrain is collision/safe-zone geometry from the game's loaded **089b2490** 256×256 WORD array, not a fabricated high-resolution texture map. Unavailable geometry is labelled explicitly. Camera zoom follows the character; X increases right and Y upward. Markers show this client's nearby observations and selected valuables. Context changes/disconnect clear old geometry and markers. These flags do not establish the unverified Bless Dungeon 1/2 timer boundary.

## Verification

Native fixtures cover stable/torn item reads, slot blocking, exact ingredient levels, stationary/foreground/built-in/typing/pending gates, movement display versus pickup, character identity and the mouse/HUD boundaries. Browser checks cover removal of quest UI, preservation of legacy state, filters, connection-only arming, input diagnostics, high-DPI rendering, cached terrain on position-only packets, map changes, movable/hidden overlay controls and Russian. Windows cross-build and ZIP checks validate delivery. **Live Windows/Bless pickup acceptance and native overlay behavior still need testing on the user's machine.**
