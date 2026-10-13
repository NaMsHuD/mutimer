# MuTimer modernization audit and implementation plan

Baseline: 0.11.0, .NET 10/WPF desktop host, local WebView2 HTML/JavaScript UI, schema-2 JSON state with atomic backups, exact-build read-only Bless observer, normal Windows Space input, native XP/DPS/minimap overlays, and native two-second reminder polling. The earlier reference clip and its recovered frames are the visual reference. Existing timers, history, favorites, sounds, English/Russian UI and observer guards are retained.

## Findings

1. Pickup sends normal Space; the analyzed client chooses the first eligible item by slot within its native three-tile range. Selective pickup cannot safely skip an unwanted first item through that hotkey. The observer uses read-only process access and stops on an unsupported build. No verified external Bless pickup/plugin API or permitted item-specific collector is available in the supplied source.
2. Every saved state currently replaces the pickup policy object. An in-flight pulse compares that object's identity, so an unrelated settings/timer save can cancel it. Timing is fixed, attempts lack bounded session counters/backoff, and statistics must distinguish accepted input from an observed request and actual inventory acquisition.
3. Character geometry is rendered inside the main page. It is an illustrative class mannequin with local OBJ import, not reconstructed MU equipment. Live class and equipment metadata exist; compatible MU model/texture assets do not.
4. Opponent observations contain the name actually received, including `Unknown`. They currently reach diagnostics only. Attacker identity and fresh enemy HP/SD are not verified. Explicit concealment must never be replaced with a cached identity, and the game's own DPS board has no verified extension mechanism.
5. Native background reminders already survive main-window minimization, but use tray balloons and one warning interval. The persistent delivery ledger must continue preventing replay while adding multiple warnings, repeats and quiet hours.
6. Appearance has an accent picker and reduced-motion setting, but no individually configurable effect system. Existing styling, localization, backup validation and asynchronous observers provide a sound foundation.

## Implementation sequence

1. Add stable pickup policy comparison, bounded timing/radius/filter controls, retry backoff, and session diagnostics. Keep foreground, chat, pending-request, stationary, build and no-walk guards. Unfiltered mode must be explicit.
2. Add modular persistent appearance settings, presets, live preview, scaling and independently enabled effects. Disable motion and rendering when hidden or reduced motion is selected.
3. Move character rendering to a separate WPF/WebView2 companion window with docking, manual placement, size persistence and topmost control. Forward real class/equipment observations. Clearly label illustrative and imported assets; add camera/light/background controls.
4. Expose permitted received-name resolution in DPS settings. Cache only short-lived missing samples in the same live context; never substitute for an explicit `Unknown`. Keep all unverified damage attribution blank.
5. Add native non-activating desktop popups, monitor/placement controls, drag-position preview, stacking, color/opacity/size/duration settings, multiple reminder warnings, bounded repeats, quiet hours and custom messages. Retain durable reminder delivery and sound controls.
6. Run browser regressions, native fixture/state/schedule checks and Windows cross-publish. Produce screenshots and Windows/source ZIPs with a delivery report.

## Verification boundaries

This environment runs Linux and has no running Windows/Bless client. Automated models, UI interactions, packaging and the Windows cross-build can be verified here. Actual pickup acquisition, input integrity/elevation behavior, monitor DPI/docking, popup focus, audio, long-session gameplay impact and live equipment/name observations require Windows testing. Exact equipped-character geometry needs authorized compatible assets. No anti-cheat bypass, game code injection, protected-memory writes or hidden-identity patch is part of this work.
