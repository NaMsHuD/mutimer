# Events, announcements and XP — MuTimer 0.5

## Use on Windows 11

Quit the older MuTimer from its tray, extract the entire new ZIP into a separate folder, and open MuTimer.exe. Existing valid timers and favorites load from `%LOCALAPPDATA%\MuTimer`; the storage verification and recovery introduced in 0.4.1 remain in place.

The **Mobs** tab retains location-based boss timers. The **Events** tab has separate switches and countdowns for Blood Castle, Chaos Castle, Devil Square, Colosseum, Magic Treasure and King of the Ring. Choose a 1, 3 or 5 minute reminder. Each card's **Schedule and rules** section lets you edit its times for your subserver or restore the published defaults. Reminders continue while MuTimer is in the tray and do not require the game watcher. They stop when you quit MuTimer. Missed slots older than 30 seconds are not replayed on startup.

In **Settings**, connect the supported Main.exe to read class, level, normal XP and public announcements. All game reads remain read-only and exact-build guarded. Scheduled times are published estimates; the app does not obtain a live event calendar from the server. The clock uses **Europe/Riga**, including daylight-saving changes, matching the Bless website's clock code. Verify the defaults against your Asgard subserver before relying on them.

## Published schedules and location predictions

Research checked the official website and Wiki on **2026-10-12**:

| Event | Default times, Europe/Riga | What the app can establish |
| --- | --- | --- |
| Blood Castle | Entry opens at **:25 every hour** | Expected bracket from observed class and level; actual map confirms BC 1–7 after entry |
| Chaos Castle | Starts at **odd hours :00**; entry opens 5 minutes earlier | Server assigns the floor; observed map confirms floor 1–6 after entry |
| Devil Square | Entry at **odd hours :55**, assumed to precede even-hour starts | Expected bracket; schedule interpretation needs live confirmation |
| Colosseum | **01:20, 05:20, 09:20, 13:20, 17:20, 21:20** | Published time; Titus in Arkania **225,34**; admission has requirements beyond level |
| Magic Treasure | **07:20 to 23:20, every two hours** | Published time-to-map rotation; chest coordinates are unknown |
| King of the Ring | **Odd hours :08**, from the current website | Possible ring locations and the last observed announcement; no documented next-map rotation |

Magic Treasure's published rotation is **07:20 Noria → 09:20 Lorencia → 11:20 Devias → 13:20 Jungle Noria → 15:20 Ruined Lorencia → 17:20 Snowstorm Devias → 19:20 Elbeland → 21:20 Crywolf → 23:20 Swamp of Peace**. An edited time without a published map association has no map prediction. Client announcements can provide an observed map independently.

King of the Ring's documented possible rings are Arkania **224,75**, Lorencia **223,78**, Devias **160,26**, Noria **132,127**, Atlans **58,34**, Tarkan **107,195**. These are possible locations, not a predicted next ring. Its older Wiki article lists **13:10, 15:10, 17:10, 19:10, 21:10, 23:10**, conflicting with the current website. The app prefers the current website and makes the times editable. A last observed location is explicitly labeled as history.

Sources:

- [Bless website event calendar](https://bless.gs/en/) — inline event schedule and Europe/Riga clock.
- [Blood Castle](https://wiki.bless.gs/index.php?title=Blood_Castle) — checked revision 27561.
- [Chaos Castle](https://wiki.bless.gs/index.php?title=Chaos_Castle) — checked revision 27580.
- [Devil Square](https://wiki.bless.gs/index.php?title=Devil_Square).
- [Colosseum](https://wiki.bless.gs/index.php?title=Colosseum) — checked revision 28142.
- [Everyday basic events](https://wiki.bless.gs/index.php?title=Everyday_basic_events) — Magic Treasure rotation, checked revision 25319.
- [King of the Ring](https://wiki.bless.gs/index.php?title=King_of_The_Ring) — checked revision 25330.

## Entry brackets

The app reads class family and character level from the supplied client. Magic Gladiator and Dark Lord use the lower bracket thresholds; evolved classes are reduced to their base family.

| Floor | BC other classes | BC MG / DL | DS other classes | DS MG / DL |
| --- | --- | --- | --- | --- |
| 1 | 15–80 | 10–60 | 15–130 | 15–110 |
| 2 | 81–130 | 61–110 | 131–180 | 111–160 |
| 3 | 131–180 | 111–160 | 181–230 | 161–210 |
| 4 | 181–230 | 161–210 | 231–280 | 211–260 |
| 5 | 231–280 | 211–260 | 281–330 | 261–310 |
| 6 | 281–330 | 261–310 | 331–400 | 311–400 |
| 7 | 331–400 | 311–400 | — | — |

The Devil Square Wiki has overlapping MG/DL lower bounds (`11–110`, `11–160`). The app uses contiguous ranges from the earlier reference client's `ZzzInventory.cpp`, including a level-15 minimum. Those reference ranges have **not** been proven to match this live Asgard build, so the UI says **Expected**, and server admission remains authoritative. The Wiki's “55 to 00 of every even hour” wording also leaves the entry hour ambiguous; the default assumes entry immediately before an even-hour start.

**Bless Chaos Castle is different:** its Wiki describes assignment by stats, best-ever equipment, previous wins, and a random mode with a 25% chance. Class and level alone cannot determine the correct floor. MuTimer therefore shows **Server assigns your floor** before entry and the actual map's **Observed floor** afterward. It does not use the old generic MU level table as a guaranteed prediction.

## Public boss and event announcements

The reader observes the supplied client's short-lived public gold notice queue. A message matching a catalogue boss and explicit location, such as **“KoMe slayed Zaikan in Ruined Lorencia.”**, can start that location's timer even when the boss is outside your viewport. Enable **Public boss announcements** in Settings. Dungeon Ancient Lords without a specified part go to the existing History review queue.

The native parser discards player names and unrelated notice text. Only boss/event name, recognized map, phase, capture method and local observation time are sent to the UI. Guild-colored notices are excluded. Ordinary chat and scrolling notice channels are not captured. The event feed retains up to 300 semantic observations; boss observations use the existing history.

The queue is primed on connection, map/character context changes and long sampling gaps; existing notices are not replayed as new kills. Repeated visible notices are suppressed. A native death and public announcement for the same boss/location within five seconds share one timer record. This heuristic cannot identify individual monsters and may merge separate kills within that short window. Announcements use **local observation time**, not a server-authoritative kill timestamp. Exact live event wording and queue routing still need validation on Windows.

## XP per hour

The **XP** tab shows recent net XP/hour, projected net XP for the next hour, session net XP, positive gains, counter losses, average net XP/hour and an estimated time to the next level. The recent rate uses the last five minutes of sampled intervals, including idle time, and begins after 30 seconds of observed time. Projection assumes your recent pace continues; it is not a guaranteed future reward.

The supplied build's normal experience counter is a 32-bit value. Consecutive samples at most five seconds apart contribute to the measurement; disconnected or unreadable gaps are excluded. A missing player/scene pauses observation. A new connection or detected level reset begins a new session. Counter decreases are displayed as losses rather than positive gains. **Reset session** clears these in-memory statistics only. They are not persisted or exported as character history, and no character name is read for this feature.

The normal XP receive handler increments this counter; the checked master-mode function in this build returns zero. Master XP, total lifetime XP, reset/rebirth reward logic and unseen packets are not measured. The ETA uses the observed next-level counter. Validate it against the game's display when leveling, resetting or changing characters; the adapter has no server character identifier.

## Custom sounds, icon and watermark

Settings → **Choose .wav** imports an 8-bit or 16-bit PCM WAV, mono/stereo, 8–48 kHz, up to 30 seconds and 10 MB. It is copied into `%LOCALAPPDATA%\MuTimer\Sounds` under a content-derived filename, so moving the original file does not break it. **Preview sound** tests it; **Use built-in** clears the selection. Separate audio switches control boss timer reminders, favorite sightings and event notifications. A missing or invalid copied sound falls back to the built-in Windows sound and reports the reason.

The package embeds the MuTimer logo in the executable and uses it for the window and tray. The interface footer reads **Created by namshud** on every tab. Windows taskbar rendering and actual WAV playback cannot be exercised in the Linux build environment.

## Validation

Browser and native fixtures cover class thresholds, observed floors, schedule overrides, Riga daylight-saving boundaries, reminder de-duplication, public announcement parsing, XP gains/losses/gaps, stale profiles, WAV validation, sound-selection persistence, logo loading and the footer. Existing storage recovery, timer and death-state checks remain enabled. Windows/Bless process reads, native shell icon display, file-picker behavior and audible playback still require live testing.
