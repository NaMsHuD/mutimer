namespace China1.Core;

public enum Availability
{
    Available,
    Stale,
    Unsupported,
    Disconnected,
    Error
}

public enum ObservationSource
{
    ClientMemory,
    ClientReceivedCache,
    ClientVisualState,
    DerivedObservation,
    LocalSchedule,
    UserEntry
}

public sealed record Observation<T>(
    Availability Availability,
    ObservationSource Source,
    DateTimeOffset ObservedAt,
    T? Value,
    string? Detail = null)
{
    public long AgeMilliseconds(DateTimeOffset now) => Math.Max(0, (long)(now - ObservedAt).TotalMilliseconds);

    public static Observation<T> Available(T value, ObservationSource source, DateTimeOffset at) =>
        new(Availability.Available, source, at, value);

    public static Observation<T> Unavailable(Availability state, ObservationSource source, DateTimeOffset at, string detail) =>
        new(state, source, at, default, detail);
}

public sealed record CharacterIdentity(string Nickname, int ClassId, int Level, uint Experience, uint NextExperience);

public sealed record CharacterStats(
    int Strength,
    int Agility,
    int Vitality,
    int Energy,
    int Command,
    uint MaximumHealth,
    uint MaximumMana,
    uint MaximumAgility);

public sealed record EquipmentItem(
    int Slot,
    int Type,
    int Level,
    string? Name,
    int Durability,
    bool Skill,
    bool Luck,
    int ExcellentFlags,
    int? AncientVersion,
    bool VisualOnly,
    bool TwoHand = false,
    int DamageMin = 0,
    int DamageMax = 0,
    int Defense = 0,
    int MagicDefense = 0,
    int Speed = 0,
    int MagicPower = 0,
    IReadOnlyDictionary<string, int>? Requirements = null,
    int RequiredLevel = 0);

public sealed record EquipmentSnapshot(
    IReadOnlyList<EquipmentItem> Items,
    string Provenance,
    IReadOnlyDictionary<string, int>? AddedStats = null,
    uint AvailablePoints = 0,
    int AttackSpeed = 0,
    int MagicSpeed = 0);

public sealed record Position(float X, float Y, float Z)
{
    public double DistanceTo(Position other) =>
        Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2) + Math.Pow(Z - other.Z, 2));
}

public sealed record NearbyPlayer(
    int ObjectId,
    string? ReceivedName,
    int? ClassId,
    int? Level,
    Position? Position,
    double? DistanceTiles,
    uint? ReceivedHealth,
    uint? ReceivedMana,
    IReadOnlyList<EquipmentItem>? VisualEquipment,
    double ObservedDps,
    ulong ObservedDamage,
    string ResourceFreshness)
{
    public bool NameIsUnknown => string.Equals(ReceivedName, "Unknown", StringComparison.OrdinalIgnoreCase);
}

public sealed record DamageSample(int Slot, uint Damage, float X, float Y, float Z, float Gravity, string Kind, bool DoubleVisual, bool Compact);

public sealed record GroundItem(int Slot, int Type, int Level, string? Name, bool Visible, Position Position);

public sealed record ServerContext(string Realm, int Index, string? Key, string Label);

public sealed record WorldContext(int MapId, string? MapName, Position? HeroPosition, ServerContext? Server);

public sealed record EnemyCapabilities(
    bool ReceivedNames,
    bool Class,
    bool Position,
    bool ReceivedHealthMana,
    bool Level,
    bool BaseStats,
    bool Shield,
    bool FullEquipment,
    bool GearScore,
    bool AuthoritativeDps)
{
    public static EnemyCapabilities SuppliedClient => new(true, true, true, true, false, false, false, false, false, false);
}

public sealed record GameSnapshot(
    string SessionId,
    DateTimeOffset ObservedAt,
    Observation<CharacterIdentity> Character,
    Observation<CharacterStats> Stats,
    Observation<EquipmentSnapshot> Equipment,
    Observation<WorldContext> World,
    Observation<IReadOnlyList<NearbyPlayer>> NearbyPlayers,
    Observation<IReadOnlyList<GroundItem>> GroundItems,
    Observation<IReadOnlyList<DamageSample>> Damage,
    EnemyCapabilities EnemyCapabilities,
    string ClientProfile,
    string ClientHash);

public sealed record ClientCandidate(int ProcessId, string Label, bool Supported, string? Profile, string? Path, string? Reason);
