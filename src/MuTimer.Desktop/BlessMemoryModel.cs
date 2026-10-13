using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MuTimer;

// Layout recovered from the uploaded PE, not from the newer MuMain source.
public static class BlessClientProfile
{
    public const string Sha256 = "cb4d0f113c2683409bfde3899beccb35eab21e49d6d65036cbbda2ca771c1bb7";
    public const uint ImageBase = 0x00400000, CharactersPointer = 0x077c2860, HeroPointer = 0x077c2864;
    public const uint MapAddress = 0x009ea03c, SceneAddress = 0x009ea174, TextTree = 0x0851c988;
    public const int CharacterSize = 0x570, CharacterCount = 400, TableSize = CharacterSize * CharacterCount;
    public const int Dead = 0x34, Name = 0x4a, NameSize = 32, Key = 0x7a, MonsterType = 0x80;
    public const int TileX = 0xb4, TileY = 0xb8, Live = 0x308, Visible = 0x310, Kind = 0x31a;
    public const int WorldScene = 5;
    // Literal map labels / text indices from MapName at 007b2c40.
    public static readonly IReadOnlyDictionary<int, string> LiteralMaps = new Dictionary<int, string>
    {
        [43]="VIP Arena 1",[44]="VIP Arena 2",[45]="TDM Arena",[47]="VIP Arena 5",[48]="Endless Tower 1",[49]="Endless Tower 2",[50]="Endless Tower 3",
        [90]="Blood Castle 7.1",[91]="Blood Castle 7.2",[92]="Blood Castle 7.3",[93]="Blood Castle 7.4",[94]="Blood Castle 7.5",[95]="Devil Square 6.1",[96]="Devil Square 6.2",
        [111]="VIP Arena 3",[112]="VIP Arena 4",[113]="VIP Arena 6",[114]="VIP Arena 7",[115]="VIP Arena 8",[116]="VIP Arena 9",[117]="VIP Arena 10",
        [120]="VIP Arena 11",[121]="VIP Arena 12",[122]="VIP Arena 13",[123]="VIP Arena 14",[124]="VIP Arena 15",[125]="Colosseum",[126]="Map Editor",[127]="Rating Matches",
        [46] = "Bless Arena", [106] = "Ruined Lorencia", [107] = "Hell Dungeon",
        [108] = "Snowstorm Devias", [109] = "Jungle Noria", [110] = "Arkania",
        [118] = "Land of Trial 2", [119] = "Land of Trial 3",
        [24] = "Kalima 1", [25] = "Kalima 2", [26] = "Kalima 3", [27] = "Kalima 4",
        [28] = "Kalima 5", [29] = "Kalima 6",
        [11] = "Blood Castle 1", [12] = "Blood Castle 2", [13] = "Blood Castle 3", [14] = "Blood Castle 4",
        [15] = "Blood Castle 5", [16] = "Blood Castle 6", [17] = "Blood Castle 7",
        [18] = "Chaos Castle 1", [19] = "Chaos Castle 2", [20] = "Chaos Castle 3", [21] = "Chaos Castle 4", [22] = "Chaos Castle 5", [23] = "Chaos Castle 6"
    };
    public static readonly IReadOnlyDictionary<int, int> MapTextIds = new Dictionary<int, int>
    {
        [34] = 0x73b, [33] = 0x73a, [37] = 0x881, [38] = 0x882, [39] = 0x883,
        [40] = 0x914, [51] = 0x73d, [57] = 0x73f, [58] = 0x740, [30] = 0x29d,
        [31] = 0x3b, [10] = 0x37, [32] = 0x27, [56] = 0x73e, [62] = 0xa33,
        [64] = 0xa8f, [63] = 0xa7e, [65] = 0xbf1, [66] = 0xbf1, [68] = 0xbf1,
        [69] = 0xaf6, [70] = 0xaf6, [71] = 0xaf6, [72] = 0xaf6, [79] = 0xbc9,
        [36] = 0x73c
    };
}

public sealed record MonsterObservation(int Slot, int Id, int Type, string Name, float DeathFrames, bool Visible, int X, int Y, bool PositionVerified = true)
{
    public bool Alive => DeathFrames == 0;
    public bool HasPosition => PositionVerified && X is >= 0 and <= 255 && Y is >= 0 and <= 255;
    public bool SameIdentity(MonsterObservation other) => Slot == other.Slot && Id == other.Id && Type == other.Type && Name == other.Name;
    public object Wire(bool activeView) => new { id = Id, kind = "monster", name = Name, monster_type = Type,
        position = HasPosition ? new[] { X, Y } : null, alive = Alive, death_frames = DeathFrames, in_view = activeView && Visible };
}

public static class BlessMemoryParser
{
    public static int Int32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, 4));
    public static uint UInt32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
    public static string? AsciiName(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0); if (end >= 0) bytes = bytes[..end];
        if (bytes.Length == 0) return null;
        foreach (byte value in bytes) if (value < 32 || value > 126) return null;
        var name = Encoding.ASCII.GetString(bytes).Trim(); return name.Length == 0 ? null : name;
    }
    public static string? HeroNickname(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int heroOffset)
    {
        if(heroOffset<0||heroOffset+BlessClientProfile.Name+11>first.Length||first.Length!=second.Length)return null;
        var a=first.Slice(heroOffset+BlessClientProfile.Name,11);var b=second.Slice(heroOffset+BlessClientProfile.Name,11);
        if(!a.SequenceEqual(b)||b.IndexOf((byte)0)<1)return null;
        return AsciiName(b);
    }
    public static List<MonsterObservation> ParseStable(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        if (first.Length != BlessClientProfile.TableSize || second.Length != first.Length) throw new InvalidDataException("Incomplete character table.");
        var result = new List<MonsterObservation>(); var duplicateIds = new HashSet<int>();
        for (int slot = 0; slot < BlessClientProfile.CharacterCount; slot++)
        {
            var a = first.Slice(slot * BlessClientProfile.CharacterSize, BlessClientProfile.CharacterSize);
            var b = second.Slice(slot * BlessClientProfile.CharacterSize, BlessClientProfile.CharacterSize);
            // A removed object is never a death. Reject changing identities during a read.
            if (a[BlessClientProfile.Live] != 1 || b[BlessClientProfile.Live] != 1 ||
                a[BlessClientProfile.Kind] != 2 || b[BlessClientProfile.Kind] != 2) continue;
            int id = BinaryPrimitives.ReadInt16LittleEndian(b.Slice(BlessClientProfile.Key, 2));
            int type = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(BlessClientProfile.MonsterType, 2));
            if (id < 0 || type == 65535 || !a.Slice(BlessClientProfile.Key, 2).SequenceEqual(b.Slice(BlessClientProfile.Key, 2)) ||
                !a.Slice(BlessClientProfile.MonsterType, 2).SequenceEqual(b.Slice(BlessClientProfile.MonsterType, 2)) ||
                !a.Slice(BlessClientProfile.Name, BlessClientProfile.NameSize).SequenceEqual(b.Slice(BlessClientProfile.Name, BlessClientProfile.NameSize))) continue;
            string? name = AsciiName(b.Slice(BlessClientProfile.Name, BlessClientProfile.NameSize));
            float deadA = BitConverter.Int32BitsToSingle(Int32(a, BlessClientProfile.Dead));
            float deadB = BitConverter.Int32BitsToSingle(Int32(b, BlessClientProfile.Dead));
            int x = Int32(b, BlessClientProfile.TileX), y = Int32(b, BlessClientProfile.TileY);
            if (name is null || !float.IsFinite(deadA) || !float.IsFinite(deadB) || deadA < 0 || deadB < 0 ||
                deadA > 1000000 || deadB > 1000000 || (deadA == 0) != (deadB == 0)) continue;
            if (a[BlessClientProfile.Visible] > 1 || b[BlessClientProfile.Visible] > 1) continue;
            if (!duplicateIds.Add(id)) throw new InvalidDataException("Duplicate active object IDs; observations paused.");
            // Coordinates describe location, not death. A torn/invalid position must
            // not hide an otherwise stable, explicit alive -> dead transition.
            bool positionVerified = x == Int32(a, BlessClientProfile.TileX) && y == Int32(a, BlessClientProfile.TileY);
            result.Add(new(slot, id, type, name, deadB, a[BlessClientProfile.Visible] == 1 && b[BlessClientProfile.Visible] == 1, x, y, positionVerified));
        }
        return result;
    }
}

public sealed record ObservationBatch(IReadOnlyList<object> Events, object Snapshot, int DeathCount);

// Consecutive, stable live -> explicit-dead transitions only. No HP or absence inference.
public sealed class BlessObservationTracker
{
    private Dictionary<int, MonsterObservation> previous = new();
    private string? context;
    private long lastTick, sequence;
    public ObservationBatch Observe(int scene, int map, string? mapName, ulong hero, bool activeView,
        IReadOnlyList<MonsterObservation> current, long monotonicMilliseconds, DateTimeOffset utc)
    {
        var events = new List<object>(); int deaths = 0;
        bool world = scene == BlessClientProfile.WorldScene && hero != 0 && mapName is not null;
        string? nextContext = world ? $"{map}:{mapName}:{hero}" : null;
        bool gap = lastTick != 0 && (monotonicMilliseconds - lastTick > 1000 || monotonicMilliseconds <= lastTick);
        if (gap || nextContext != context)
        {
            previous.Clear();
            events.Add(new { seq = ++sequence, @event = "scene", scene = "reset" });
            if (world) events.Add(new { seq = ++sequence, @event = "map", map, map_name = mapName });
        }
        context = nextContext; lastTick = monotonicMilliseconds;
        if (!world) current = Array.Empty<MonsterObservation>();
        var next = new Dictionary<int, MonsterObservation>();
        foreach (var monster in current)
        {
            next.Add(monster.Id, monster);
            if (!previous.TryGetValue(monster.Id, out var before) || !monster.SameIdentity(before) || (!before.Alive && monster.Alive))
            {
                if (before is not null) events.Add(new { seq = ++sequence, @event = "view_leave", @object = new { id = monster.Id } });
                events.Add(new { seq = ++sequence, @event = "view_enter", @object = monster.Wire(activeView) });
            }
            else if (before.Alive && !monster.Alive)
            {
                deaths++;
                events.Add(new { seq = ++sequence, @event = "killed", time = utc.ToString("O"),
                    victim = monster.Wire(activeView), capture_method = "native-state", timing = "local-observation", poll_ms = 100 });
            }
        }
        foreach (var id in previous.Keys) if (!next.ContainsKey(id)) events.Add(new { seq = ++sequence, @event = "view_leave", @object = new { id } });
        previous = next;
        return new(events, new { scene = world ? "world" : "other", map, map_name = mapName,
            nearby = current.Select(monster => monster.Wire(activeView)).ToArray() }, deaths);
    }
}
