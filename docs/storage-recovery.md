# Storage recovery in MuTimer 0.4.1

The watcher starts after the desktop host validates and saves the accepted timer state. A failed save or rejected file pauses automatic recording. Version 0.4.1 displays the actual error in Settings beside the connection controls; it no longer shows only “Resolve the storage error.”

## Install the update

Quit the earlier app from its tray menu, extract the whole 0.4.1 ZIP into a new folder, and open MuTimer.exe. The title bar should say **MuTimer 0.4.1**. Existing data remains in `%LOCALAPPDATA%\MuTimer`; installing the update does not reset it.

## If storage is still blocked

In **Settings → Timer storage needs attention**:

1. **Retry loading** reads the active files again. Use this after resolving a reported permission, disk, or file-access problem.
2. **Use saved backup** reads `state.json.bak` and validates it in the interface. If valid, the host archives both existing state files, saves the recovered timers, verifies storage and enables watching. An invalid or missing backup does not replace the active files.
3. **Archive files and start fresh** explicitly creates an empty timer list. The host first copies `state.json` and `state.json.bak`, if present, into a new folder under `%LOCALAPPDATA%\MuTimer\Recovery`. It replaces active state only after those copies succeed. Settings displays the archive path.

A fresh start resets active timers and favorites; the original files remain available in the archive for later inspection or restoration. This is not a repair of inaccessible storage: if Windows denies reads or writes, recovery stops and shows the error. No original file is deliberately deleted, and reminder-history errors remain separate from timer-storage errors.

Once the status reads **Storage ready**, refresh the game list, select Main.exe and click **Start watching**.

## Validation

The desktop startup handshake, blocked watcher, backup validation and recovery controls are exercised through browser bridge fixtures. Native tests exercise actual state-file writes, startup readiness, unchanged backup retention, failed saves and preservation of rejected files during recovery. The Windows build is cross-compiled in Linux; live Windows/Bless execution still requires testing.
