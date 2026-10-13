# China#1

China#1 is a new Windows companion for the Bless Reforged MU client. It keeps the useful verified research from MuTimer while replacing its architecture, interface, storage, and game-integration lifecycle.

The application is deliberately conservative: it reads only exact, analyzed client builds with `PROCESS_VM_READ` and `PROCESS_QUERY_LIMITED_INFORMATION`. It does not inject code, write game memory, extract credentials, or infer fields the client has not received.

## Current 0.2.0 review build

The first China#1 review build provides:

- a new responsive desktop interface and visual system;
- exact-build discovery for both supplied `Main.exe` versions;
- independent connection, snapshot, combat, pickup-policy, storage, and UI layers;
- automatic local character identity, level, XP, base stats, resource maxima, equipment records, map/server context, nearby received names/classes/positions, received HP/mana cache values, and damage-point observations when the supported client exposes them;
- explicit freshness and availability metadata for every observation group;
- Enemy Info limits of 5, 10, 15, 20, or unlimited, with distance/DPS sorting and persistent collapse state;
- event schedules, configurable desktop notification settings, diagnostics, and safe atomic settings storage;
- persisted per-server boss kill history and interval/window countdowns from the supplied catalogue;
- active-time XP and deduplicated damage sessions, with separate click-through native overlays;
- formula-based build comparisons backed by automatic local stats, equipment combat fields, bonus stats, available points, and speed counters;
- a pickup planner that identifies eligible filtered drops and records attempt state without claiming collection until disappearance is observed;
- unsupported-state cards for data that cannot be proved, including enemy level, base attributes, SD, exact equipped inventory, final-hit attribution, skill names, and authoritative gear score;
- an isolated character-preview surface that stays unavailable until a supported live appearance snapshot and authentic local assets are both present.

Windows execution and live-game behavior still require testing on the user's PC. The Linux build environment verifies compilation, parsers with deterministic fixtures, browser behavior, and idle processing cost; it cannot truthfully verify Windows window management or a live client session.

## Build

Install the .NET 10 SDK. The repository pins SDK `10.0.401`.

```sh
dotnet build China1.sln -c Release
dotnet run --project tests/China1.Tests/China1.Tests.csproj -c Release
node scripts/ui-checks.cjs
```

Create a self-contained Windows package from Linux or Windows:

```sh
bash scripts/publish-windows.sh
```

The packaged application requires Microsoft Edge WebView2 Evergreen Runtime, included with current Windows 11 installations.

See [migration audit](docs/migration-audit.md), [architecture](docs/architecture.md), [feature status](docs/feature-status.md), [MuTimer comparison](docs/comparison.md), and [verification](docs/verification.md).
