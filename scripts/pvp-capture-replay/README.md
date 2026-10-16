# PvP capture replay

Offline replay of a completed passive-recorder directory through the current
`PacketKillTracker`. It is useful when packet layouts are improved after a
capture. It does not open the game process, network adapter or server endpoint.

```powershell
dotnet run --project scripts/pvp-capture-replay/PvpCaptureReplay.csproj -- CAPTURE_DIRECTORY HERO_ID HERO_NAME MAP NEW_OUTPUT_FILE
```

The input summary must show a complete capture with no recorder or observer
error. Replay only enriches the events originally retained in `deaths.jsonl`;
it does not invent extra events from a simplified offline world context. The
output is JSONL and must not already exist. Raw capture files and replayed
output may contain character names; review them before sharing.
