# MuTimer 0.12.0 review build

This build develops the existing 0.11.0 application. Timers, history, favorites, sounds, Main/Sub12/Sub13 separation, XP/DPS, gear tools, minimap and the namshud watermark remain. Schema-2 state and atomic backups are retained; missing new preferences migrate to defaults without resetting user data.

## Appearance

Open **Appearance** for violet, ice-blue, minimal and custom presets; primary/secondary colors; UI scale; glow/text glow; fade in/out; ripple/splash; gradient borders; hover; panel blur/opacity; RGB accents; animation speed/intensity and reduced motion. Changes update the actual interface and save with the profile. Glass effects apply to app panels, not other applications behind the window. Expensive effects are optional. Motion pauses when the document is hidden or reduced motion is active.

**Ctrl+K** now searches individual settings as well as tools, bosses and events. Right-click a boss row to record a kill, change its favorite/reminder state or copy its location. Optional global shortcuts are **Ctrl+Alt+M** to open MuTimer and **Ctrl+Alt+P** to stop pickup. Conflicting registrations produce an error and disable the setting instead of claiming it is active.

## Pickup

The policy-replacement bug is fixed: unrelated saves no longer invalidate an in-flight press. Input pulses run asynchronously so they do not pause the observer's sampling loop. Only one pulse may be active; stopping the observer awaits key release before disposing its read handle. Connections are serialized and 0.12.0 prevents duplicate app instances.

**Loot** provides the minimum pickup interval, unconfirmed retry delay, radius and an explicit filter toggle. These use real options in the native decision engine. Radius is limited to the analyzed native three-tile range, and proximity uses the game's 3D positions. Actual input cadence also depends on observation, frame processing and pending server requests.

The app is independent of the game's attack helper. The game's built-in **pickup** must be off to prevent competing collectors; its attacks can remain enabled or disabled. Foreground, stationary, chat/modifier, pending-request, supported-build and playable-pointer checks remain enforced. It never moves the character, injects game code or writes protected game memory.

The native Space handler chooses the first eligible drop by slot. With filters on, an unwanted first drop blocks later valuables. There is no verified external item-specific collector API. **Turning filters off explicitly permits ordinary loot too**; it does not magically make Space selective. No packet collector, Panda imitation or bypass is introduced.

Statistics distinguish completed input attempts, key transitions and observed pickup requests. They do **not** claim inventory acquisition. Diagnostics include bounded transition/attempt logs, retries, read errors, viewport and foreground observations. If live pickup fails, copy diagnostics after returning to the game; include the version and observed status.

## Separate character companion

**Character preview** now opens a separate native WPF/WebView2 window. It docks left/right, follows main-window movement, supports independent hiding, manual dragging, resizing, topmost control, saved position/size, lighting, background, glow, preview particles and idle/rotation controls. Docking fits windows side by side when the monitor can accommodate their minimum sizes; very small work areas clamp the window instead. Main-window minimization does not drag the companion to minimized sentinel coordinates.

The companion shows real observed class, nickname and equipped-item metadata. Its default mesh is clearly labeled an **illustrative class reference**. It does not represent the actual MU character's equipped appearance. Authorized static OBJ import is supported and persisted locally by content hash in `%LOCALAPPDATA%\MuTimer\Models`; validation rejects oversized, invalid and degenerate meshes and external references are not loaded. Materials, MU BMD textures, skeletal animation and exact equipped-model reconstruction remain unsupported without compatible authorized assets.

Rendering is demand-driven, stops while hidden and caps redraw frequency at about 30 Hz (10 Hz for meshes above 10,000 triangles). Rotation/idle/particles are opt-in and respect reduced motion. These are scheduling limits, not measured game-performance claims.

## DPS names

**DPS Table settings → Resolve Unknown Player Names** is persistent. With it off, the table shows original received names. With it on, short-lived missing samples can use a last-received name in the same live character/map/server context. Cached labels are identified as last received and expire after two seconds. IDs absent from the current roster are removed; changing context clears the cache.

An explicit client name **Unknown** clears its cached identity and remains Unknown. Later legitimately received names update the table. The game exposes no verified DPS-board plugin/addon mechanism in the supplied materials, so the game's own table is not modified. Enemy HP/SD and player damage attribution are not invented. The alternative is a MuTimer-side received-name table with active/awaiting/concealed status.

## Desktop notifications and reminders

Settings contains native popup controls for monitor, five position presets plus a saved custom position, opacity, size, duration, colors, glow, fade/slide, stacking, quiet hours and repeats. **Test Notification** creates a clearly labeled real desktop preview. Drag its header to save a custom location. Normal popups do not activate the keyboard window; click to dismiss. Up to four popups are visible. Display changes refresh available monitors and placement.

Both boss and event warnings accept up to six distinct intervals, in minutes, including zero. Repeats have an interval and a maximum per warning and stop when the next warning begins. Delivery identities are saved before display and survive restart; expired timestamped keys are pruned. Old ledger keys remain compatible. Quiet hours use Europe/Riga and suppress desktop popups/audio while due warnings are still marked handled, avoiding a burst afterward.

Existing per-event toggles and four WAV/MP3 sound categories remain. A selected boss/location has its own reminder toggle; it applies across subservers for that entry. Event cards offer custom message templates. Supported fields are `{boss}`, `{map}`, `{server}`, `{event}`, `{phase}` and `{remaining}`. Existing single-warning selectors are quick presets that replace the corresponding interval list.

Native two-second background polling continues when the main window is minimized. Popups fall back to Windows tray balloons if custom-window creation fails; failure is shown in the app. Actual focus, audio and monitor DPI behavior still need Windows testing.

## Build and verification

Use the pinned .NET SDK **10.0.401**. On Windows:

```powershell
dotnet build src/MuTimer.Desktop/MuTimer.Desktop.csproj -c Release
dotnet run --project src/MuTimer.Desktop/MuTimer.Desktop.csproj
```

Linux cross-publish:

```sh
bash scripts/publish-windows.sh
```

The Windows ZIP bundles .NET and requires Edge WebView2 Runtime. Quit the previous tray instance, extract the entire new ZIP into its own folder, then open `MuTimer.exe`. Do not run the older version simultaneously against the same state folder.

Verified here: Windows compilation/cross-publish, existing storage/observer/combat/event/gear/overlay regressions, preference migration/reload, UI controls, name-concealment protection, OBJ geometry parsing, warning/repeat/quiet-hour models, position/DPI-coordinate layout models and injected-input fixtures proving cancellation releases Space and concurrent pulses do not duplicate input. Browser screenshots show actual app UI and the companion document; they are not screenshots of native Windows docking.

Requires live Windows/Bless verification: actual inventory pickup, SendInput/elevation acceptance, native companion docking/resizing across monitors, global hotkeys, popup focus/drag/DPI, audible playback, long sessions and CPU/GPU overhead. Exact equipped visuals require compatible character assets; intentionally hidden identities and the game's own DPS board remain unchanged.

Technical references: [Windows SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput), [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey), [GetDpiForMonitor](https://learn.microsoft.com/en-us/windows/win32/api/shellscalingapi/nf-shellscalingapi-getdpiformonitor) and [WebView2 WPF](https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf). They document Windows mechanisms, not Bless approval of a game companion API.
