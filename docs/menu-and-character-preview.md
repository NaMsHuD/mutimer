# Reference-style menu and character preview — 0.11.0

The supplied DesignHub clip is used as a visual and interaction reference: a charcoal window, violet selected-tab brackets, paired settings, circular controls, animated switches, a bottom status strip and a detachable character preview. MuTimer retains its Windows/WebView2 interface; this is not a switch to the Dear ImGui rendering library. Boss timers, events, XP/DPS, gear tools, loot, minimap and namshud's watermark remain available.

## Controls

- **Ctrl + K** opens tool search. Find a boss/location, event or settings page; arrow keys and Enter choose the result. Selecting a boss does not record a death. Escape dismisses search.
- **Settings → Accent color** changes the highlight color; **Reset violet** restores the default. The choice is saved with existing settings.
- Drag the circular opacity controls horizontally or vertically. Focus the underlying control and use arrow keys for precise steps. They change the same existing XP/DPS/minimap opacity values.
- The bottom strip shows observation mode, connected realm/subserver, local Riga time and recorded timer count. It does not claim a measured rendering FPS.
- OS reduced-motion preferences and MuTimer's reduced-motion option stop navigation animations and automatic character rotation.

## Character preview

Open **Character preview** at the top or bottom of the app. The floating panel can be moved by dragging its header. Drag the model to rotate fully around it; use the mouse wheel to zoom. Front, Back and Side offer quick viewpoints. Arrow keys rotate, Home resets the camera and Escape closes the preview. Auto-rotate runs only while the panel is open and motion is allowed; rendering pauses when the document is hidden.

The included model is an **illustrative procedural class mannequin**, with a sword, bow or staff depending on class. Auto-detect uses the already-observed player class; the selector can override it. It does not reproduce the player's equipped items, textures, wings or appearance. No MU BMD/model/texture assets were supplied, so an exact live-character model cannot be reconstructed from the provided executable files alone.

**Import OBJ** loads local static geometry, up to 5 MB and 50,000 triangles/vertices. It validates indexes and finite coordinates, normalizes model size and rejects missing/degenerate geometry. Materials, textures, animation and external file references are not loaded. The file is not uploaded or persisted; changing class returns to the mannequin. Imported geometry remains selected through subsequent player-class observations.

The preview renders 3D mesh geometry with perspective, depth sorting and lighting on a local canvas. It does not connect to the game renderer, alter the game or draw over opponents. Detailed MU geometry and textures would require a separate asset reader and compatible supplied assets.

## Installation and validation

Quit the older MuTimer tray instance, extract the entire **MuTimer-0.11.0-windows-x64.zip** into a new folder, and start `MuTimer.exe`. Existing valid timers and sound settings are retained; the accent defaults to violet for older saved states.

Chromium checks cover geometry changes at different angles, pointer/keyboard rotation, bounded zoom, draggable panel, automatic/manual class selection, reduced motion, valid/invalid local model imports, search navigation without death recording, saved accent color, opacity controls, Russian labels, compact layouts and existing feature interactions. The Windows cross-build succeeds. Native Windows window behavior, live Bless observation/pickup and model performance on the user's hardware still need Windows testing. This update changes the interface and preview, not the game capture or pickup implementation.
