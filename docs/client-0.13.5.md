# MuTimer 0.13.5 — death observations and preview transitions

The previous Death Log discarded every automatic self-death because the watcher never emitted a confirmed PvP event. It now saves an observed self-death immediately, with its map, time, current and maximum HP/SD where readable, and recent measured HP/SD losses. Nearby red and shield-colored floating numbers are kept as separate observations with an unknown attacker. A death record can be marked PvP by the player; the evidence explicitly says that this was user confirmation.

The installed client's public reference source describes a kill packet containing killed and killer object IDs, but MuTimer's read-only memory observer has not located a stable copy of that packet in this exact build. A death animation, resource loss, self-defense chat, or nearby player does not prove the killer. Automatic killer attribution, damage given to a player, exact final hit, damage type, and defense remain Unknown until an exact client signal is validated. The damage observations are not summed because floating numbers may duplicate HP/SD changes.

The character viewer now keeps its current model on screen while it assembles a refreshed game-file appearance, then swaps the complete model in one step. Health and SD are sampled from the client resource fields; a changing or invalid read is omitted. The existing live pose interpolation continues.

Validation: Windows-targeted Release build; 53 combat/audio model checks covering resource offsets, torn reads, loss history, session resets, and damage visuals; browser death-log persistence and popup checks; WebGL character preview and live-pose checks. The live game on Windows was not available in this environment, so automatic PvP evidence and frame rate in-game remain unverified.
