# Lucky of the Day — MuTimer 0.13.6

Events now includes a **Top 3** tracker for the user's [official server1 Lucky of the Day ranking](https://bless.gs/en/index.php?page=ratings&type=&show=resilienceday&serv=server1). No character name is preset. The tracker displays the three names, published ratings, score changes since the previous successful reading, the leader's gap over second place, and the connected character's rank and lead where available.

## Notifications

- **Automatic** is the default. A stable name from the connected game client activates notifications when it matches one of the published Top 3 names, case-insensitively. It stays armed for that connection so a subsequent drop out of the Top 3 can be reported. Disconnect, character change, or stale identity clears that activation.
- **On** is a manual override and reports leaderboard changes even without a matched character.
- **Off** is a persistent manual override. A match, reconnect, refresh, or app reload cannot turn it back on. Select Automatic or On yourself to resume notifications.

Rank changes and a change of leader are reported. A matched character can receive a catch-up alert when its lead over the next displayed contender shrinks by the chosen percentage: 5%, **10% by default**, or 25%. Catch-up alerts have a five-minute cooldown. Score changes and lead changes remain visible between alerts. The app-wide mute setting takes precedence, and notification sound is optional.

There is no preset ChuinonVN preference, no manual character-name field, and no automatic game input or lottery purchase. Names are read only from the connected client and the public ranking.

## Source and freshness

MuTimer checks the public source every two minutes while running, including in the tray. The website may publish/cache results at a different cadence, so the app displays its own last successful check time rather than claiming a server update time. It does not predict reward amounts or invent a daily reset time. When comparable players' scores broadly decrease, the comparison baseline is refreshed instead of sending misleading loss/catch-up alerts.

Only complete, validated rank 1/2/3 rows are accepted. A timeout, blocked page, incomplete table, malformed score, duplicate character, or changed table layout retains the previous reading with a visible unavailable/stale status. An unavailable response is never treated as everyone having zero rating or leaving the Top 3. The first successful reading establishes a baseline without sending change alerts.

**Live validation limit:** automated requests to the supplied page returned Cloudflare HTTP 403 in this environment, and no connected browser was available. No current Top 3 names/scores were fabricated. The HTML parser and notification flow are tested with synthetic tables and browser fixtures; the site's actual current table structure and live refresh behavior remain unverified.

Use **Open ranking source** if the ordinary request is blocked. This opens an isolated WebView2 window on the exact public ranking. You can view the page or complete a site browser check yourself; no account sign-in is needed. Once the ranking is readable, the app reads the displayed table and refreshes that source every two minutes. Closing the source window hides it and retains background tracking; quitting MuTimer disposes it. If access remains blocked or the actual table differs, the tracker keeps its last known data and states the problem. It does not bypass the site's security service.

The source window has no local app bridge, host objects, saved-password/autofill feature, downloads, or arbitrary top-level navigation. Data received from the site is validated and names are escaped in the UI. Saved notification preferences and the last successful ranking are retained in the existing local state/backup flow; old profiles receive the new defaults automatically.

## Validation and installation

18 notification/data-model checks; eight native parser checks; a Windows desktop build with zero warnings/errors; and headless-browser integration checks for empty initial identity, Top 3 rendering, connected-name activation without readable XP/stats, Off across reconnect and reload, rank-change notification, retained data on a source error, disconnect, and source controls. The screenshot in `artifacts/lucky-top3-ui.png` uses synthetic names and scores, not the live ranking.

Quit the previous MuTimer from its tray, extract the complete new Windows ZIP into a separate folder, and run MuTimer.exe. Existing local settings/timers are retained. Open **Events → Lucky of the Day · Top 3**, select a game client in Settings, and choose Automatic, On, or Off for notifications.
