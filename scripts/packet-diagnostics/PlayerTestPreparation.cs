using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static MuTimer.PacketDiagnostics.Native;

namespace MuTimer.PacketDiagnostics;

internal sealed record PlayerIdentity(int Slot, int Id, string Name, bool IsHero);
internal sealed record PlayerSnapshot(DateTimeOffset Utc, int Pid, string Sha256, string Name, int HeroId, int Map, int Scene,
    uint? Hp, uint? Sd, bool DebuggerPresent, IReadOnlyList<PlayerIdentity> Players);
internal sealed record TestMarker(DateTimeOffset Utc, string Phase, string? ReportedAttacker, string Evidence, PlayerSnapshot Snapshot);
internal sealed record CombatFields(string Kind, int VictimId, uint? Damage, uint? SdDamage, byte? Flags, ushort? DeathParameter,
    ushort? UnprovenObjectReference, int? AttackerId, string AttackerEvidence);

internal static class PlayerTestPreparation
{
    const string Hash = "9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6";
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static bool TryRun(string[] args, out int exit)
    {
        exit = 0;
        string? Value(string key) { int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        string? prepare = Value("--prepare-player-test"), mark = Value("--test-mark"), analyze = Value("--analyze-player-test");
        if (prepare is null && mark is null && analyze is null) return false;
        try
        {
            if (prepare is not null)
            {
                int pid = int.Parse(prepare);
                string directory = Path.GetFullPath(Value("--out") ?? throw new ArgumentException("--out NEW_DIRECTORY is required"));
                if (Directory.Exists(directory)) throw new IOException("Use a new test directory.");
                var snapshot = Snapshot(pid); // Read only; no debugger or thread-context calls.
                if (snapshot.Scene != 5 || snapshot.HeroId is < 0 or > 32767 || snapshot.DebuggerPresent) throw new InvalidDataException("Victim must be in the world, have a verified object ID, and have no debugger attached.");
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "preflight.json"), JsonSerializer.Serialize(snapshot, Json));
                File.WriteAllText(Path.Combine(directory, "plan.json"), JsonSerializer.Serialize(new {
                    status = "prepared; long decoded/combat capture requires passed short live revalidation", victim = snapshot.Name, pid,
                    attackerA = Value("--attacker-a"), attackerB = Value("--attacker-b"), payloadOpcodes = new[] { "DC", "17" },
                    phases = new[] { "10 seconds idle", "A: three single hits, five seconds apart", "10 seconds idle", "B: three single hits, five seconds apart (if available)", "10 seconds idle", "A: repeat three single hits", "stop and verify game remains healthy after detach" },
                    rules = "Same server/map and visible to victim. Ordinary attack first. No auto-attack, simultaneous attackers, deliberate death, or automatic inputs. Stop for lag/disconnect/errors.",
                    identityCriterion = "A decoded field with exact-build attacker semantics must resolve to the attacker's stable object ID and change when the attacker changes. User labels and proximity are not packet proof.",
                    nextStep = "short idle live diagnostic validation before any player hits; not performed by preparation"
                }, Json));
                File.WriteAllText(Path.Combine(directory, "markers.jsonl"), "");
                Console.WriteLine(JsonSerializer.Serialize(new { prepared = directory, snapshot.Name, snapshot.HeroId, snapshot.Map, snapshot.Players, attached = false, decodedCaptureReady = false }, Json));
            }
            else if (mark is not null)
            {
                var original = JsonSerializer.Deserialize<PlayerSnapshot>(File.ReadAllText(Path.Combine(mark, "preflight.json")))!;
                var snapshot = Snapshot(original.Pid);
                if (snapshot.Name != original.Name || snapshot.HeroId != original.HeroId || snapshot.Scene != 5) throw new InvalidDataException("Victim identity changed; prepare a new test session.");
                string phase = Value("--phase") ?? throw new ArgumentException("--phase is required");
                var marker = new TestMarker(DateTimeOffset.UtcNow, phase, Value("--reported-attacker"), "User-reported phase; not an authoritative packet hit timestamp or attacker", snapshot);
                File.AppendAllText(Path.Combine(mark, "markers.jsonl"), JsonSerializer.Serialize(marker) + Environment.NewLine);
                Console.WriteLine($"Marked {phase}: {marker.Utc:O}; no debugger attachment.");
            }
            else
            {
                string preparation = Value("--preparation") ?? throw new ArgumentException("--preparation TEST_DIRECTORY is required");
                string resultPath = Path.Combine(analyze!, "player-test-analysis.json");
                if (File.Exists(resultPath)) throw new IOException("Analysis already exists; preserve the existing result.");
                var markers = File.ReadLines(Path.Combine(preparation, "markers.jsonl")).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => JsonSerializer.Deserialize<TestMarker>(x)!).OrderBy(x => x.Utc).ToList();
                var frames = File.ReadLines(Path.Combine(analyze!, "frames.jsonl")).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => JsonSerializer.Deserialize<Frame>(x)!).ToList();
                var observations = frames.Where(x => x.Hex is not null).Select(frame => {
                    byte[] bytes = Convert.FromHexString(frame.Hex!);
                    if (!FrameDiagnostics.TryParse(bytes, Convert.ToByte(frame.Opcode, 16), out _, out _)) throw new InvalidDataException("Malformed capture payload.");
                    var fields = DecodeCombat(bytes);
                    var marker = markers.LastOrDefault(x => x.Utc <= frame.Utc);
                    return new { frame.Sequence, frame.Utc, frame.Hex, fields, userReportedPhase = marker?.Phase, userReportedAttacker = marker?.ReportedAttacker };
                }).Where(x => x.fields is not null).ToArray();
                using var summary = JsonDocument.Parse(File.ReadAllText(Path.Combine(analyze!, "summary.json")));
                File.WriteAllText(resultPath, JsonSerializer.Serialize(new {
                    attackerIdentity = "unproven", captureSummary = summary.RootElement, markers, observations,
                    limitations = "Markers describe user intent. Packet counts describe received frames, not independent hits. Missing payload cannot prove absence of a field. DC identifies the victim; extra 17 references are not established attacker fields. No names are guessed."
                }, Json));
                Console.WriteLine($"Wrote {resultPath}; attacker identity remains unproven.");
            }
        }
        catch (Exception error) { Console.Error.WriteLine(error.Message); exit = 1; }
        return true;
    }

    public static CombatFields? DecodeCombat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 3 || bytes[0] != 0xc1 || bytes[1] != bytes.Length) return null; // Only exact C1 layouts have been inspected.
        if (bytes[2] == 0xdc && bytes.Length >= 14)
            return new("damage", Word(bytes, 3) & 0x7fff, (uint)Word(bytes, 5) | ((uint)Word(bytes, 10) << 16), (uint)Word(bytes, 8) | ((uint)Word(bytes, 12) << 16), bytes[7], null, null, null, "Victim field verified at 0064CEB2; attacker field not established");
        if (bytes[2] == 0x17 && bytes.Length >= 7)
            return new("death", Word(bytes, 3), null, null, null, Word(bytes, 5), bytes.Length >= 9 ? Word(bytes, 7) : null, null, "00655ED0 resolves bytes 3/4 as victim; bytes 7/8 are only used in conditional animation paths, with unproven attacker semantics");
        return null;
    }
    static ushort Word(ReadOnlySpan<byte> bytes, int at) => (ushort)((bytes[at] << 8) | bytes[at + 1]);

    public static PlayerSnapshot Snapshot(int pid)
    {
        // CheckRemoteDebuggerPresent requires QUERY_INFORMATION, plus VM_READ for snapshots.
        nint process = OpenProcess(0x410, false, pid); Check(process != 0, "OpenProcess read-only preflight");
        try
        {
            var path = new StringBuilder(32768); uint length = 32768;
            Check(QueryFullProcessImageName(process, 0, path, ref length), "Read client path");
            using (var file = File.OpenRead(path.ToString()))
                if (!Convert.ToHexString(SHA256.HashData(file)).Equals(Hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Exact October 13 build required.");
            Check(CheckRemoteDebuggerPresent(process, out bool debugger), "Check debugger status");
            void Proof(uint address, string hex) { byte[] proof = Convert.FromHexString(hex); if (!Read(process, address, proof.Length).AsSpan().SequenceEqual(proof)) throw new InvalidDataException($"Loaded code differs at {address:X8}"); }
            Proof(0x671390, "558BEC6AFF68680C8A0064A100000000");
            Proof(0x6778fd, "E88E9AFFFF83C410"); Proof(0x67797e, "E80D9AFFFF83C410");
            Proof(0x69e660, "A1408A7C0733D2568B74240883C07A");
            uint table = U32(Read(process, 0x77c8a40, 4), 0), hero = U32(Read(process, 0x77c8a44, 4), 0);
            if (hero < table || hero >= (ulong)table + 400 * 0x570 || (hero - table) % 0x570 != 0) throw new InvalidDataException("Hero is outside the verified character table.");
            int map = (int)U32(Read(process, 0x9eff2c, 4), 0), scene = (int)U32(Read(process, 0x9f0100, 4), 0);
            var players = new List<PlayerIdentity>();
            for (int slot = 0; slot < 400; slot++)
            {
                uint address = table + (uint)(slot * 0x570);
                var first = Read(process, address, 0x31b); var second = Read(process, address, 0x31b);
                if (first[0x308] != 1 || second[0x308] != 1 || first[0x31a] != 1 || second[0x31a] != 1 || !first.AsSpan(0x4a, 32).SequenceEqual(second.AsSpan(0x4a, 32)) || !first.AsSpan(0x7a, 2).SequenceEqual(second.AsSpan(0x7a, 2))) continue;
                int key = BitConverter.ToInt16(second, 0x7a); string name = Encoding.ASCII.GetString(second, 0x4a, 32).Split('\0')[0];
                if (key < 0 || string.IsNullOrWhiteSpace(name) || name.Any(c => c < 32 || c > 126)) continue;
                players.Add(new(slot, key, name, address == hero));
            }
            if (players.GroupBy(x => x.Id).Any(x => x.Count() != 1)) throw new InvalidDataException("Duplicate player object IDs; snapshot rejected.");
            var victim = players.SingleOrDefault(x => x.IsHero) ?? throw new InvalidDataException("Stable hero identity is unavailable.");
            uint? hp = null, sd = null;
            uint attributes = U32(Read(process, 0x8522b50, 4), 0);
            if (attributes >= 0x10000 && attributes < 0x7fff0000)
            {
                var first = Read(process, attributes + 0x28, 24); var second = Read(process, attributes + 0x28, 24);
                if (first.AsSpan(0, 8).SequenceEqual(second.AsSpan(0, 8)) && U32(second, 0) <= U32(second, 4)) hp = U32(second, 0);
                if (first.AsSpan(16, 8).SequenceEqual(second.AsSpan(16, 8)) && U32(second, 16) <= U32(second, 20)) sd = U32(second, 16);
                if (attributes != U32(Read(process, 0x8522b50, 4), 0)) { hp = null; sd = null; }
            }
            if (table != U32(Read(process, 0x77c8a40, 4), 0) || hero != U32(Read(process, 0x77c8a44, 4), 0) || map != U32(Read(process, 0x9eff2c, 4), 0) || scene != U32(Read(process, 0x9f0100, 4), 0)) throw new InvalidDataException("World changed during preflight; retry.");
            return new(DateTimeOffset.UtcNow, pid, Hash, victim.Name, victim.Id, map, scene, hp, sd, debugger, players);
        }
        finally { CloseHandle(process); }
    }
}
