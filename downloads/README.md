# MuTimer downloads

Version **0.4.0** replaces the game socket with a read-only watcher for the Main.exe build supplied by the user.

- **MuTimer-0.4.0-windows-x64.zip**: Windows 11 app. Extract the complete ZIP and open MuTimer.exe. Includes .NET; requires Edge WebView2 Runtime.
- **MuTimer-0.4.0-source.zip**: application source, documentation and checks.
- **SHA256SUMS.txt**: package checksums, including retained 0.3.0 downloads.

Sign in to GitHub with access to this private repository. Open the Windows ZIP and choose **Download raw file** or **View raw**.

Start Bless normally. In MuTimer Settings, click Refresh list, choose the supported Main.exe, then Start watching. Star bosses and enable favorite notifications/beeps as desired. Observed deaths start timers; disappearance alone never does. No game socket or rebuilt client is needed.

Live Windows/Bless behavior is untested. This is an integration candidate for one exact executable build, not a guarantee of realm-wide detection. See [connection instructions](../docs/automatic-detection.md) and [binary findings](../docs/binary-analysis.md). Older 0.3.0 packages retain the source-dependent socket adapter.
