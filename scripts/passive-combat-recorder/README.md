# Passive combat recorder

Short receive-only recording using the desktop app's existing Npcap capture,
TCP reassembly, exact-build C3/C4 decoder, kill tracker and read-only client
observer. It does not use the older debugger diagnostic. It opens only the
selected game's single established TCP connection; no supplied server address
is probed and no packets are sent.

```powershell
dotnet build scripts/passive-combat-recorder/PassiveCombatRecorder.csproj -c Release
& scripts/passive-combat-recorder/bin/Release/net10.0-windows/win-x64/PassiveCombatRecorder.exe PID 300 artifacts/NEW_DIRECTORY
```

Requires the verified October 13 executable and an installed Npcap driver.
Duration is limited to 300 seconds. Create `stop.request` in the output directory
or press Ctrl+C to stop early. A connection change, capture drop, decoder error
or failed memory observer ends the session rather than silently joining streams.

Outputs are local ignored diagnostic artifacts: `session.json`,
`frames.jsonl` (full decoded incoming frames), `observations.jsonl`,
`deaths.jsonl`, `progress.json`, and final `summary.json`.
Full frames may contain received names/chat; review before sharing.
Summary includes opcode counts, driver/interface drops, encrypted-counter gaps,
startup skipped bytes and duplicate TCP bytes. Zero reported loss indicators do
not prove complete server-event coverage; startup frames before capture are not
recovered. A healthy capture with no death packets is not a validated death test.

Death attribution and damage enrichment follow `PacketKillTracker` rules. Server
HP/SD damage is separate from floating numbers and observed resource decreases.
No server-internal logs, attacker defense, level or actual attack-speed stat are
inferred from an IP address or packet frequency.
