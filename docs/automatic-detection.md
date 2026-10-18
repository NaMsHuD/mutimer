# Automatic observations — installed Bless client

MuTimer 0.4 replaces the default MuMain developer-socket connection with an exact-build, read-only process watcher. The uploaded Main.exe is not the same build as the earlier reference source. You do not need a game.sock file, a rebuilt game client, or the earlier death-event patch.

## Connect on Windows 11

1. Extract the complete MuTimer ZIP into its own folder and open MuTimer.exe.
2. Start Bless through your normal launcher and enter Asgard with the English client.
3. In MuTimer **Settings**, click **Refresh list**, select the supported **Main.exe**, then **Start watching**.
4. Star the boss/location entries you want to follow. Enable favorite notifications and, optionally, the favorite beep.
5. Observe a listed boss alive, then kill it. Check that History contains one **Observed death state · local observation time** record and the correct map's timer starts. Walk away from a living boss and verify that it does not start a timer.

Main.exe must match SHA-256 `9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6`. A different build is disabled in the selection list; the watcher also checks loaded PE metadata and the death-handler instruction bytes. The updated profile was statically checked for the watcher fields. Space pickup and some optional gear/terrain/server reads are not yet revalidated for this build; keep pickup off. Client updates require a separately verified profile. Do not override the guard by substituting a new hash.

If the game is not listed, start it and refresh. If Windows denies access, check that both programs run under the same Windows account and compatible elevation levels. The watcher does not elevate itself, bypass protection, or request write/debug access. A denial or unreadable process stops observations and explains the reason.

## What starts a timer

The watcher samples the 400-entry character table about every 100 ms, reading it twice to reject changing identities. A timer requires the same allocated monster's explicit death counter to change from zero to positive across consecutive stable samples. Runtime English name and map must match a catalogue entry.

- Leaving camera/view range, viewport deletion and missing objects never imply a kill.
- Corpses already present when connecting do not start timers.
- Map/scene/character changes, new slot identities and polling gaps over one second discard the previous baseline.
- Unrecognized names/maps do not guess a timer. Existing manual timers remain available.
- Each map entry represents its latest observed kill, not a complete list of independent spawn instances.

Automatic History entries preserve the capture method and use **local UTC observation time**. This is when the timer observed the decoded death state, not an authoritative server kill timestamp. Network latency, process scheduling and polling introduce uncertainty; the configured 100 ms interval is not a maximum error bound.

## Favorite sightings

A favorite alert requires an alive matched monster with the client's render-visible flag set while the game owns the foreground window and is not minimized. This means **alive in client view**, not proof of unobscured pixels or a newly spawned boss. Alerts occur once for each observed viewport generation. Favorite notification and beep settings are independent of respawn reminders. No video or screenshots are recorded.

## Dungeon parts

Version 0.8.2 recognizes native Dungeon map ID 1 independently of localized map text and keeps stable death observations when tile coordinates are unavailable. Settings has a live Dungeon monster readout and a copyable report for missed deaths; pending part selection is visible in Mobs and the History navigation. See [Dungeon detection](dungeon-detection.md) for exact executable findings and required deployed map assets.

Ancient Lords remain independent in Dungeon 1 and Dungeon 2. Each part has two separate Ancient Lord (E) timers and one Ancient Lord (D) timer. On the same server and in the same detected part, the first E death fills timer 1 and another death while it remains active fills timer 2. When both are active, a later death recycles the oldest elapsed timer first. If the part is unknown, the death retains its timestamp in **History** until you select Dungeon 1 or Dungeon 2; the selected part's free E slot is then chosen automatically. Other Dungeon bosses use the general Dungeon map. Land of Trial's unnumbered label maps to Land of Trial 1, as confirmed by the user.

## Public announcements and player observations in 0.5

Alongside monster state, the exact-build reader now samples class, level, normal XP, next-level XP and the public gold announcement queue. A catalogue boss death announcement with a recognized explicit map can start a timer outside the viewport; ambiguous Dungeon parts still require History selection. Public announcements and native death states remain distinct History sources. Existing queue contents are discarded at connection/context changes. Guild text and ordinary chat are excluded; only parsed semantic facts reach the UI.

Events show expected BC/DS brackets, the actual observed BC/CC map after entry, and a feed of recognized event announcements. The XP tab measures counter changes and pauses when the player is unavailable. See [events-and-xp.md](events-and-xp.md) for schedules, uncertainty, sound configuration and detailed measurement rules. Optional unreadable player/notice data does not stop the existing monster death reader.

## Coverage and testing

This watcher can only see state present in this client. A kill elsewhere in Asgard may not be transmitted to your game. A death and removal between samples, or object reuse with identical fields between samples, can be missed or ambiguous. A server event feed is required for authoritative realm-wide coverage.

The build, state machine and browser/persistence fixtures are checked in Linux. **Live Windows/Bless operation remains untested**. Treat this as an integration candidate until the connection, map names, alive/dead distinction, all target bosses and favorite alerts are exercised in your installed game.

See [binary-analysis.md](binary-analysis.md) for decompilation findings and actual-build addresses. The retained `client-patches/extended-death-event.patch` and ControlSocketClient class describe the earlier reference-source integration; the installed-client UI no longer uses them.
