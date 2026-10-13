using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using China1.Core;

namespace China1.Integration.Windows;

public sealed class BlessObserver : IGameObserver
{
    private ProcessMemory? memory;
    private readonly Dictionary<int, string?> itemNames = [];
    private readonly CombatSession combat = new();
    private readonly Dictionary<int, (float Gravity, uint Damage)> pointBaseline = [];
    private DateTimeOffset lastLoot = DateTimeOffset.MinValue;
    private IReadOnlyList<GroundItem> cachedLoot = [];

    public event EventHandler<GameSnapshot>? Snapshot;
    public event EventHandler<string>? Status;

    public Task<IReadOnlyList<ClientCandidate>> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) return Task.FromResult<IReadOnlyList<ClientCandidate>>([]);
        return Task.Run<IReadOnlyList<ClientCandidate>>(() =>
        {
            var result = new List<ClientCandidate>();
            foreach (var process in Process.GetProcessesByName("Main").OrderBy(value => value.Id))
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (process)
                {
                    try
                    {
                        using var reader = new ProcessMemory(process.Id);
                        string path = reader.ImagePath();
                        string hash = ClientProfiles.HashFile(path);
                        var profile = ClientProfiles.Find(hash);
                        result.Add(new(process.Id, $"Main.exe · PID {process.Id} · {(profile is null ? "unsupported build" : profile.Id)}", profile is not null, profile?.Id, path, profile is null ? $"Unknown SHA-256 {hash}" : null));
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
                    {
                        result.Add(new(process.Id, $"Main.exe · PID {process.Id} · unavailable", false, null, null, error.Message));
                    }
                }
            }
            return result;
        }, cancellationToken);
    }

    public async Task ObserveAsync(int processId, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Game observation requires Windows.");
        await DisposeReaderAsync();
        memory = new ProcessMemory(processId);
        string path = memory.ImagePath();
        if (!Path.GetFileName(path).Equals("Main.exe", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The selected process is not Main.exe.");
        string hash = ClientProfiles.HashFile(path);
        var profile = ClientProfiles.Find(hash) ?? throw new InvalidDataException($"Unsupported Main.exe SHA-256 {hash}. No addresses were attempted.");
        ValidateLoadedImage(profile);
        Status?.Invoke(this, $"Connected to PID {processId} with {profile.Id}");
        itemNames.Clear();
        pointBaseline.Clear();
        cachedLoot = [];
        lastLoot = DateTimeOffset.MinValue;

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    var snapshot = ReadSnapshot(profile, hash);
                    Snapshot?.Invoke(this, snapshot);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or Win32Exception or OverflowException)
                {
                    Status?.Invoke(this, "Observation paused: " + error.Message);
                }
            }
        }
        finally
        {
            await DisposeReaderAsync();
            Status?.Invoke(this, "Disconnected");
        }
    }

    private GameSnapshot ReadSnapshot(ClientProfile profile, string hash)
    {
        var now = DateTimeOffset.UtcNow;
        var address = profile.Addresses;
        int scene = ReadInt(address.Scene), map = ReadInt(address.Map);
        uint table = ReadUInt(address.CharactersPointer), hero = ReadUInt(address.HeroPointer);
        bool validWorld = scene == ClientLayout.WorldScene && ValidPointer(table) && hero >= table && hero < table + ClientLayout.CharacterTableSize && (hero - table) % ClientLayout.CharacterSize == 0;
        string session = validWorld ? $"{profile.Id}:{table:X8}:{hero:X8}:{map}" : $"{profile.Id}:offline";
        if (!validWorld) return DisconnectedSnapshot(session, now, profile, hash, map);

        byte[] first = memory!.Read(table, ClientLayout.CharacterTableSize);
        byte[] second = memory.Read(table, ClientLayout.CharacterTableSize);
        if (scene != ReadInt(address.Scene) || map != ReadInt(address.Map) || table != ReadUInt(address.CharactersPointer) || hero != ReadUInt(address.HeroPointer))
            throw new InvalidDataException("World context changed during sampling.");
        int heroOffset = checked((int)(hero - table));
        var heroA = first.AsSpan(heroOffset, ClientLayout.CharacterSize);
        var heroB = second.AsSpan(heroOffset, ClientLayout.CharacterSize);
        if (heroA[ClientLayout.Live] != 1 || heroB[ClientLayout.Live] != 1) return DisconnectedSnapshot(session, now, profile, hash, map);

        uint attributes = ReadUInt(address.AttributesPointer);
        Observation<CharacterIdentity> identity;
        Observation<CharacterStats> stats;
        if (ValidPointer(attributes))
        {
            var idA = memory.Read(attributes + 0xb, 17); var idB = memory.Read(attributes + 0xb, 17);
            var value = ClientDecoders.Identity(heroA, heroB, idA, idB);
            identity = value is null ? Observation<CharacterIdentity>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Identity sample changed or is uninitialized.") : Observation<CharacterIdentity>.Available(value, ObservationSource.ClientMemory, now);
            var statA = memory.Read(attributes + 0x1c, 64); var statB = memory.Read(attributes + 0x1c, 64);
            var statValue = ClientDecoders.Stats(statA, statB);
            stats = statValue is null ? Observation<CharacterStats>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Stat fields changed or are uninitialized.") : Observation<CharacterStats>.Available(statValue, ObservationSource.ClientMemory, now);
            if (attributes != ReadUInt(address.AttributesPointer))
            {
                identity = Observation<CharacterIdentity>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Attribute root changed during sampling.");
                stats = Observation<CharacterStats>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Attribute root changed during sampling.");
            }
        }
        else
        {
            identity = Observation<CharacterIdentity>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Character attributes are not initialized.");
            stats = Observation<CharacterStats>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, "Character attributes are not initialized.");
        }

        var equipment = ReadEquipment(address, attributes, now);
        Position? heroPosition = ClientDecoders.HeroPosition(heroA, heroB);
        var server = ReadServer(address);
        var world = Observation<WorldContext>.Available(new(map, MapName(map), heroPosition, server), ObservationSource.ClientMemory, now);
        var players = ClientDecoders.NearbyPlayers(first, second, heroOffset, heroPosition);
        var pointsA = memory.Read(address.DamagePoints, ClientLayout.DamagePointCount * ClientLayout.DamagePointStride);
        var pointsB = memory.Read(address.DamagePoints, pointsA.Length);
        var points = ClientDecoders.DamagePoints(pointsA, pointsB);
        var freshPoints = AttributeDamage(session, players, points, now);
        var damageState = combat.Snapshot(now).ToDictionary(value => value.ObjectId);
        players = players.Select(player => damageState.TryGetValue(player.ObjectId, out var d) ? player with { ObservedDps = d.Dps, ObservedDamage = d.TotalDamage } : player).ToArray();

        if ((now - lastLoot).TotalMilliseconds >= 500)
        {
            var dropsA = memory.Read(address.Drops, ClientLayout.DropSize * ClientLayout.DropCount);
            var dropsB = memory.Read(address.Drops, dropsA.Length);
            cachedLoot = ClientDecoders.GroundItems(dropsA, dropsB, ResolveItemName);
            lastLoot = now;
        }

        return new(session, now, identity, stats, equipment, world,
            Observation<IReadOnlyList<NearbyPlayer>>.Available(players, ObservationSource.ClientReceivedCache, now),
            Observation<IReadOnlyList<GroundItem>>.Available(cachedLoot, ObservationSource.ClientMemory, lastLoot),
            Observation<IReadOnlyList<DamageSample>>.Available(freshPoints, ObservationSource.ClientVisualState, now),
            EnemyCapabilities.SuppliedClient, profile.Id, hash);
    }

    private Observation<EquipmentSnapshot> ReadEquipment(ClientAddresses address, uint attributes, DateTimeOffset now)
    {
        try
        {
            uint machine = ReadUInt(address.MachinePointer);
            if (!ValidPointer(machine) || !ValidPointer(attributes)) throw new InvalidDataException("Equipment roots are unavailable.");
            int size = ClientLayout.EquipmentItemSize * ClientLayout.EquipmentCount;
            var first = memory!.Read(machine + 0x1118, size);
            var second = memory.Read(machine + 0x1118, size);
            var value = ClientDecoders.DecodeEquipment(first, second, ResolveItemName);
            var addedA = memory.Read(attributes + 0x44, 14); var addedB = memory.Read(attributes + 0x44, 14);
            var pointsA = memory.Read(attributes + 0x9c, 4); var pointsB = memory.Read(attributes + 0x9c, 4);
            var speedA = memory.Read(attributes + 0x78, 14); var speedB = memory.Read(attributes + 0x78, 14);
            value = ClientDecoders.EquipmentDetails(value, addedA, addedB, pointsA, pointsB, speedA, speedB);
            if (machine != ReadUInt(address.MachinePointer) || attributes != ReadUInt(address.AttributesPointer)) throw new InvalidDataException("Equipment context changed during sampling.");
            return Observation<EquipmentSnapshot>.Available(value, ObservationSource.ClientMemory, now);
        }
        catch (Exception error) when (error is InvalidDataException or Win32Exception)
        {
            return Observation<EquipmentSnapshot>.Unavailable(Availability.Stale, ObservationSource.ClientMemory, now, error.Message);
        }
    }

    private IReadOnlyList<DamageSample> AttributeDamage(string session, IReadOnlyList<NearbyPlayer> players, IReadOnlyList<DamageSample> points, DateTimeOffset now)
    {
        combat.Reset(session);
        var currentSlots = new HashSet<int>();
        var freshPoints = new List<DamageSample>();
        foreach (var point in points)
        {
            currentSlots.Add(point.Slot);
            bool fresh = !pointBaseline.TryGetValue(point.Slot, out var before) || point.Gravity > before.Gravity + .5f || point.Damage != before.Damage;
            pointBaseline[point.Slot] = (point.Gravity, point.Damage);
            if (!fresh) continue;
            freshPoints.Add(point);
            var matches = players.Where(player => player.Position is not null && Math.Abs(player.Position.X - point.X) <= 3 && Math.Abs(player.Position.Y - point.Y) <= 3).Take(2).ToArray();
            if (matches.Length == 1) combat.Record(session, matches[0].ObjectId, point.Damage, now);
        }
        foreach (int stale in pointBaseline.Keys.Where(slot => !currentSlots.Contains(slot)).ToArray()) pointBaseline.Remove(stale);
        return freshPoints;
    }

    private GameSnapshot DisconnectedSnapshot(string session, DateTimeOffset now, ClientProfile profile, string hash, int map)
    {
        string detail = "The client is supported but no stable world session is active.";
        var character = Observation<CharacterIdentity>.Unavailable(Availability.Disconnected, ObservationSource.ClientMemory, now, detail);
        var stats = Observation<CharacterStats>.Unavailable(Availability.Disconnected, ObservationSource.ClientMemory, now, detail);
        var equipment = Observation<EquipmentSnapshot>.Unavailable(Availability.Disconnected, ObservationSource.ClientMemory, now, detail);
        var world = Observation<WorldContext>.Unavailable(Availability.Disconnected, ObservationSource.ClientMemory, now, detail);
        var players = Observation<IReadOnlyList<NearbyPlayer>>.Unavailable(Availability.Disconnected, ObservationSource.ClientReceivedCache, now, detail);
        var loot = Observation<IReadOnlyList<GroundItem>>.Unavailable(Availability.Disconnected, ObservationSource.ClientMemory, now, detail);
        var damage = Observation<IReadOnlyList<DamageSample>>.Unavailable(Availability.Disconnected, ObservationSource.ClientVisualState, now, detail);
        return new(session, now, character, stats, equipment, world, players, loot, damage, EnemyCapabilities.SuppliedClient, profile.Id, hash);
    }

    private ServerContext? ReadServer(ClientAddresses address)
    {
        int group = ReadInt(address.ServerGroup), index = ReadInt(address.ServerIndex);
        if (group is < 0 or > 30 || index is < 1 or > 20) return null;
        uint at = checked(address.ServerNames + (uint)(group * 0x21e));
        var first = memory!.Read(at, 32); var second = memory.Read(at, 32);
        string? realm = first.AsSpan().SequenceEqual(second) ? ClientDecoders.Ascii(second) : null;
        if (realm is null || group != ReadInt(address.ServerGroup) || index != ReadInt(address.ServerIndex)) return null;
        string? key = realm.Equals("Asgard", StringComparison.OrdinalIgnoreCase) && index is >= 1 and <= 3 ? new[] { "main", "sub1", "sub2" }[index - 1] : null;
        string label = key switch { "main" => "Main", "sub1" => "Sub1", "sub2" => "Sub2", _ => $"Server {index}" };
        return new(realm, index, key, label);
    }

    private string? ResolveItemName(int type)
    {
        if (type is < 0 or > 8191) return null;
        if (itemNames.TryGetValue(type, out var cached)) return cached;
        try
        {
            uint root = ReadUInt(activeAddresses!.ItemNamesPointer);
            if (!ValidPointer(root)) return null;
            uint at = checked(root + (uint)type * 0x54);
            var first = memory!.Read(at, 30); var second = memory.Read(at, 30);
            var name = first.AsSpan().SequenceEqual(second) && root == ReadUInt(activeAddresses.ItemNamesPointer) ? ClientDecoders.Ascii(second) : null;
            itemNames[type] = name;
            return name;
        }
        catch (Exception error) when (error is InvalidDataException or Win32Exception or OverflowException) { return null; }
    }

    private ClientAddresses? activeAddresses;

    private void ValidateLoadedImage(ClientProfile profile)
    {
        activeAddresses = profile.Addresses;
        var dos = memory!.Read(profile.Addresses.ImageBase, 64);
        int peOffset = BinaryPrimitives.ReadInt32LittleEndian(dos.AsSpan(0x3c, 4));
        if (dos[0] != 'M' || dos[1] != 'Z' || peOffset is < 64 or > 1_048_576) throw new InvalidDataException("Loaded image has an invalid DOS header.");
        var pe = memory.Read(profile.Addresses.ImageBase + (uint)peOffset, 88);
        if (BinaryPrimitives.ReadUInt32LittleEndian(pe) != 0x4550 || BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(4, 2)) != 0x14c ||
            BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(24, 2)) != 0x10b || BinaryPrimitives.ReadUInt32LittleEndian(pe.AsSpan(52, 4)) != profile.Addresses.ImageBase ||
            BinaryPrimitives.ReadUInt32LittleEndian(pe.AsSpan(80, 4)) != profile.Addresses.ImageSize)
            throw new InvalidDataException("Loaded PE layout differs from the exact client profile.");
        if (!memory.Read(profile.Addresses.DeathProofAddress, profile.Addresses.DeathProof.Length).AsSpan().SequenceEqual(profile.Addresses.DeathProof))
            throw new InvalidDataException("Loaded death-handler proof differs from the exact client profile.");
    }

    private int ReadInt(uint address) => BinaryPrimitives.ReadInt32LittleEndian(memory!.Read(address, 4));
    private uint ReadUInt(uint address) => BinaryPrimitives.ReadUInt32LittleEndian(memory!.Read(address, 4));
    private static bool ValidPointer(uint value) => value is >= 0x10000 and < 0x7fff0000;

    private ValueTask DisposeReaderAsync()
    {
        memory?.Dispose();
        memory = null;
        activeAddresses = null;
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await DisposeReaderAsync();

    private static string? MapName(int map) => map switch
    {
        0 => "Lorencia", 1 => "Dungeon", 2 => "Devias", 3 => "Noria", 4 => "Lost Tower", 7 => "Atlans", 8 => "Tarkan",
        10 => "Icarus", 24 => "Kalima 1", 25 => "Kalima 2", 26 => "Kalima 3", 27 => "Kalima 4", 28 => "Kalima 5", 29 => "Kalima 6",
        43 => "VIP Arena 1", 46 => "Bless Arena", 90 => "Blood Castle 7.1", 95 => "Devil Square 6.1", 106 => "Ruined Lorencia",
        107 => "Hell Dungeon", 108 => "Snowstorm Devias", 109 => "Jungle Noria", 110 => "Arkania", 125 => "Colosseum", _ => $"Map {map}"
    };
}
