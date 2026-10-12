# MuTimer downloads

**Latest: 0.5.0 — Events, public announcements, XP/hour and custom sounds.**

- **MuTimer-0.5.0-windows-x64.zip**: Windows 11 app. Quit the older app from its tray, extract the entire ZIP into a new folder, and open MuTimer.exe. Includes .NET; requires Edge WebView2 Runtime.
- **MuTimer-0.5.0-source.zip**: source, documentation, logo assets and regression checks.
- **SHA256SUMS.txt**: checksums for all retained packages.

Sign in to GitHub with access to this private repository. Open the Windows ZIP and choose **Download raw file** or **View raw**.

Existing valid timers load automatically. If storage is blocked, Settings shows the actual reason. Try **Use saved backup** first. **Archive files and start fresh** creates an empty active state after copying both original state files into a Recovery folder; it resets active timers and favorites while keeping their original files. See [storage recovery](../docs/storage-recovery.md).

Once storage is ready, start Bless normally, refresh the client list, select Main.exe and click Start watching. The watcher uses the exact supplied executable build. Native Windows/Bless behavior remains untested; polling and client coverage limit detection. See [connection instructions](../docs/automatic-detection.md).

Events has six configurable schedules. The connected client supplies class/level, XP counters and matching public gold announcements. Magic Treasure has a published map rotation; King of the Ring's next map is undocumented; Chaos Castle floors are assigned by the server. See [Events and XP](../docs/events-and-xp.md) for exact source limits, entry estimates and sound configuration. The storage fixes from 0.4.1 are retained.

Older 0.4.1, 0.4.0 and 0.3.0 files remain available for comparison. Version 0.3.0 uses the earlier source-dependent socket adapter.
