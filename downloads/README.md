# MuTimer downloads

**Latest: 0.13.9 — live quest tracker and overlay, with the official 419-quest catalogue.** [Windows ZIP](MuTimer-0.13.9-windows-x64.zip) · [source ZIP](MuTimer-0.13.9-source.zip) · [checksums](SHA256SUMS.txt). Quit the older app from its tray, extract the entire Windows ZIP into a new folder, and open MuTimer.exe. Connect your client in Settings, open Quests and enable Show quest overlay. Quest progress reads explicit game system messages and requires no packet capture. Rewards, locations, next quest, kills/minute and ETA are included; progress is saved per character and realm. The reader was tested locally on a running client, including a quest transition. See [setup and validation](../docs/quest-tracker.md).

Existing combat logging, packet capture and Lucky Top 3 features are retained. Packet capture remains separately opt-in and uses the installed Npcap driver. See [packet setup](../docs/packet-kill-tracking.md), [damage evidence and limits](../docs/server-damage-death-log.md), and [offline lottery/crafting research](../docs/lottery-mix-rng-investigation.md).

**0.13.1 packages:** [Windows ZIP](MuTimer-0.13.1-windows-x64.zip) · [source ZIP](MuTimer-0.13.1-source.zip). This version can stop observing when the game exposes duplicate object keys; use 0.13.2 instead.

**0.13.0 review packages:** [Windows ZIP](MuTimer-0.13.0-windows-x64.zip) · [source ZIP](MuTimer-0.13.0-source.zip). Read the [client guide and limits](../docs/client-0.13.0.md) and [delivery evidence](../docs/delivery-0.13.0.md) before live testing. Previous 0.12.0/0.12.1 review packages remain available.

**Earlier 0.11.0 — compact charcoal/violet menu, animated controls, tool search and rotatable 3D character preview.**

- **[MuTimer-0.11.0-windows-x64.zip](https://github.com/NaMsHuD/mutimer/blob/v0.11.0/downloads/MuTimer-0.11.0-windows-x64.zip)**: Windows 11 app. Quit the older app from its tray, extract the entire ZIP into a new folder, and open MuTimer.exe. Includes .NET; requires Edge WebView2 Runtime.
- **[MuTimer-0.11.0-source.zip](https://github.com/NaMsHuD/mutimer/blob/v0.11.0/downloads/MuTimer-0.11.0-source.zip)**: supplied 0.11.0 source, documentation, formula catalogue, logo assets and regression checks.
- **SHA256SUMS.txt**: checksums for all retained packages.

Sign in to GitHub with access to this private repository. Open one of the ZIP links above and choose **Download raw file** or **View raw**. The [0.11.0 release page](https://github.com/NaMsHuD/mutimer/releases/tag/v0.11.0) also links these packages in the repository's downloads directory.

Existing valid timers load automatically. If storage is blocked, Settings shows the actual reason. Try **Use saved backup** first. **Archive files and start fresh** creates an empty active state after copying both original state files into a Recovery folder; it resets active timers and favorites while keeping their original files. See [storage recovery](../docs/storage-recovery.md).

Once storage is ready, start Bless normally, refresh the client list, select Main.exe and click Start watching. The watcher uses verified client profiles; polling and client coverage limit detection. See [connection instructions](../docs/automatic-detection.md) and the feature-specific validation notes above.

Events has six configurable schedules. The connected client supplies class/level, XP counters and matching public gold announcements. Magic Treasure has a published map rotation; King of the Ring's next map is undocumented; Chaos Castle floors are assigned by the server. See [Events and XP](../docs/events-and-xp.md) for exact source limits, entry estimates and sound configuration. The storage fixes from 0.4.1 are retained.

XP now fits in a compact table and has a draggable topmost overlay. Notification sounds accept WAV and MP3. Target DPS estimates damage from the client's numeric records without distinguishing attackers; observed category shares are not exact personal proc rates. The stat tool uses the five linked Bless class pages, observed base stats and separate manual PvE/PvP gear/target scenarios. It cannot guarantee a fully optimized reset. See [combat and builds](../docs/combat-and-builds.md). Native Windows overlay, observation and audio remain untested here.

Older 0.8.0, 0.7.0, 0.6.0, 0.5.0, 0.4.1, 0.4.0 and 0.3.0 files remain available for comparison. Version 0.3.0 uses the earlier source-dependent socket adapter.

Version 0.8.0 adds visible-monster farming totals, per-monster damage, next-hour projections, independent movable/lockable XP and DPS overlays, live bonus tooltip values and a per-source gear/buff ledger. Cached live buffs need activity confirmation; unknown equipment, proc flags and server stacking are not guessed. See [gear and overlays](../docs/gear-and-overlays.md).

Version 0.8.0 removes the breadcrumb and profile card, fixes left navigation during content scrolling, adds Russian and nicknames, keeps source actions stable during refresh and exposes direct deletion. Unmeasurable configured chances and ignore-defense cells stay blank. Double-pattern damage/share are visible estimates, not complete personal proc rates. See [interface and language](../docs/interface-and-language.md).

Version 0.8.1 defaults to nearby-mob capture on all readable maps. Current-target focus is separate from overall totals. Read [nearby DPS](../docs/nearby-dps.md) for the corrected stream and remaining capture limits.

Version 0.8.2 identifies Dungeon by its native map ID and preserves stable death states even when coordinates are unreadable. Pending part selection is visible in Mobs/History. After a missed kill, expand **Settings → Dungeon observations → Copy Dungeon diagnostics** and send the report before stopping the watcher. Actual Bless Dungeon 1/2 regions remain unverified; deployed World2/Gate/MoveReq assets or verified spawn coordinates are still needed. See [Dungeon detection](../docs/dungeon-detection.md).

Version 0.9.1 removes the Quest Helper and improves minimap rendering and update cadence. With the game's auto pickup off, enable the app's Loot picker once per connection and return to the game with the pointer over the left part of its world view. The app sends Space automatically, with key/pickup-request diagnostics. The game's first-drop order can still block valuables; this is not an item-specific pickup API. See [setup and limits](../docs/loot-and-minimap.md). Live Windows/Bless pickup acceptance and overlay behavior remain untested.

Version 0.11.0 also includes the 0.10.0/0.10.1 gear and active-buff observations, Main/Sub1/Sub2 timer separation, four individual WAV/MP3 imports, refreshed minimap context and dark Windows title bar. Its 3D preview supports orbit, zoom, class selection and local OBJ import; the included model is an illustrative mannequin. See [menu and character preview](../docs/menu-and-character-preview.md) and [automatic gear and pickup](../docs/automatic-gear-and-pickup.md). Windows cross-publish and regression checks passed. Live Windows/Bless behavior remains untested; selective pickup and exact Dungeon part assignment remain incomplete.
