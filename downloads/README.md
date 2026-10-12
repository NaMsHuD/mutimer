# MuTimer downloads

**Latest: 0.4.1 — storage initialization and recovery fix.**

- **MuTimer-0.4.1-windows-x64.zip**: Windows 11 app. Quit the older app from its tray, extract the entire ZIP into a new folder, and open MuTimer.exe. Includes .NET; requires Edge WebView2 Runtime.
- **MuTimer-0.4.1-source.zip**: source, documentation and regression checks.
- **SHA256SUMS.txt**: checksums for all retained packages.

Sign in to GitHub with access to this private repository. Open the Windows ZIP and choose **Download raw file** or **View raw**.

Existing valid timers load automatically. If storage is blocked, Settings shows the actual reason. Try **Use saved backup** first. **Archive files and start fresh** creates an empty active state after copying both original state files into a Recovery folder; it resets active timers and favorites while keeping their original files. See [storage recovery](../docs/storage-recovery.md).

Once storage is ready, start Bless normally, refresh the client list, select Main.exe and click Start watching. The watcher uses the exact supplied executable build. Native Windows/Bless behavior remains untested; polling and client coverage limit detection. See [connection instructions](../docs/automatic-detection.md).

Older 0.4.0 and 0.3.0 files remain available for comparison. Version 0.3.0 uses the earlier source-dependent socket adapter.
