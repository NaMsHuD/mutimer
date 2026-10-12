# Nearby, current-target and overall DPS — 0.8.1

Quit the old app from its tray, extract the complete new ZIP into a separate folder, and open MuTimer.exe. Select your supported Main.exe in Settings and start watching. Valid stored timers, sources, language and overlay preferences are retained. Do not run two versions together.

The DPS page defaults to **Nearby mobs · overall** and captures readable damage numbers on nearby monsters continuously. The Arkania Worm-specific auto selector and its numeric server DPS label are removed. A Worm can still appear as an ordinary nearby monster; it has no special meter or map dependency.

The main cards show **overall recent 30-second DPS, overall session DPS, overall damage and sampled time**. A separate strip shows the current mob's name, recent DPS and damage. The game target is read from the stable hero target-slot field (`Hero + 7ch`), resolved to a visible alive monster. You can also select an actual nearby monster to focus its counter. Changing focus resets only the focused counter, never the overall total. **Reset session** resets both. The overlay keeps overall rates and shows current-target DPS when available.

## Fixed capture paths

The old default was `-1`, the Arkania-only auto selector. Elsewhere, no target was selected until manual intervention. The new host and native adapter default to nearby-mob mode and always capture all eligible nearby mobs, regardless of selected focus.

A context snapshot is now sent **before** its hit batch, including on the first damage-bearing poll. Previously, hits could arrive before the UI had established their target context and be dropped. Overall context is tied to the connected client/hero/map, rather than the selected mob. Damage on other mobs contributes to overall totals while the focused counter filters by object ID and monster type.

DPS parsing no longer requires a known display name for the map. Boss timer assignment still requires its known map identity, so unknown maps do not silently create guessed boss records.

Position matching uses a stable monster's bounded path between the current and previous poll. Up to 100 world-position units of motion are allowed between reads; swept paths longer than 100 units are rejected. A victim present in the previous poll can match a new final damage number when it has just disappeared. That identity is retained for **one poll only**, discarded across gaps/context changes, and ambiguous overlaps remain excluded. Damage-number stability checks, category palettes, incoming-red/SD exclusions and double-stack deduplication remain enabled.

If a world is not active or the point table cannot be read, the UI reports that instead of waiting for a Worm. Do not interpret a blank rate as confirmed zero DPS: rates still require at least three sampled seconds. Gaps are excluded and world/connection/map context changes reset the measurement as before.

## Limits and verification

This estimates visible damage on nearby monsters from **all observable attackers**, not an attributed personal combat log. It cannot recover every hidden/missed hit or independent ignore/double proc flag. Configured and unmeasurable ignore chances remain blank. Moving overlap, slot reuse, delayed animations and target transitions can still affect capture. Native Windows/Bless behavior requires live verification; Linux fixtures do not establish that the live client exposes every expected field.

Regression checks cover the default outside Arkania, absent Worm-only UI, independent overall/current damage, focus changes preserving overall totals, motion-path matching, final-hit retention/expiry, current target-slot bounds/stability, and existing language/overlay/source controls. The native current-target layout follows the exact supplied client's `00652640` handler, not the different reference MuMain layout.
