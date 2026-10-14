# MuTimer 0.13.3 — character preview and notification settings

The character companion docks flush beside MuTimer, follows the main window's height and slides out when opened. Its viewer fills the available space without a page scrollbar. The nickname is plain text above the character. View controls remain at the bottom; game-file selection, GLB import, lighting and rotation live under Options.

Installed BMD models can share a duplicate exporter header across armor slots. The resolver now narrows matching models by the observed rendered slot before using exact item metadata, so those pieces can render instead of being listed as ambiguous. A live action/frame received while the model is loading is applied after assembly. Missing models remain explicitly reported; MuTimer does not invent a replacement item. Native glow, cloth and particle effects are still unavailable.

Desktop notification settings show enable, position, duration, accent, a compact preview and a test button. Monitor, appearance, repeat, quiet-hour and message settings remain under More options, closed by default.

Validation: .NET Release build; real supplied-client BMD parsing and reference full-character WebGL rendering; browser checks for no scrollbar, clean nickname, model animation, GLB import and notification interactions; companion and notification model checks. Windows window animation and live Bless gameplay cannot run in this Linux build environment and need an on-game check.
