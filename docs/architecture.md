# Architecture

## Stack decision

China#1 uses C# on .NET 10, WPF for native Windows/overlay surfaces, WebView2 for the independently testable high-fidelity interface, and a small JavaScript presentation layer with no network access. This is a Windows-first stack with direct Win32 access, reliable async services, high-DPI support, self-contained publishing, and a renderer that can later host authentic BMD geometry through WebGL without placing client-memory logic in the UI.

C++ would provide no material benefit for a 10 Hz read-only observer and would increase memory-safety risk. Rust is attractive for parsers, but a second runtime and FFI boundary are not justified until profiling identifies a real hot path. WinUI 3 cannot be built or exercised in the current Linux environment. WPF and WebView2 provide a verifiable Windows package now while preserving native overlay control.

## Boundaries

```mermaid
flowchart LR
  UI[Desktop presentation] --> APP[Application coordinator]
  APP --> CORE[Domain and policies]
  APP --> STORE[Atomic settings store]
  APP --> OBS[Windows game observer]
  OBS --> PROFILE[Exact client profile]
  OBS --> READ[Read-only process reader]
  APP --> OVR[Overlay and notification windows]
  CORE --> UI
```

- `China1.Core`: immutable models, provenance/freshness, exact build profiles, event schedule, DPS correlation, pickup state machine, and settings contracts. It has no Windows or UI dependency.
- `China1.Integration.Windows`: process discovery, hash/proof validation, bounded memory reads, structure decoders, polling, and observation publication. Access is limited to query plus read.
- `China1.Desktop`: application lifecycle, atomic persistence, WebView bridge, tray/window management, overlays, and presentation assets.
- `China1.Tests`: deterministic tests against the same core parsers and policies used by the application.

## Observation contract

Every group publishes `availability`, `source`, `observedAt`, `age`, and an optional error. Values are never carried into a different client session. A temporary read failure changes the group to stale before it becomes unavailable. The presentation does not infer support from a non-null number.

## Client-version contract

A client profile requires an exact SHA-256, expected PE image size, code proof, and explicit address map. There is no address-delta fallback. Discovery may report an unsupported executable, but it never tries known offsets against it.

## Network and security contract

The application performs no direct game-server connection. No supported individual-character statistics API was found. Public website links may be opened only by a user action in their normal browser. The WebView denies external navigation, downloads, permissions, and cross-origin requests.
