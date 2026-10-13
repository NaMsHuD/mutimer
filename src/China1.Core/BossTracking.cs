using System.Text.Json;

namespace China1.Core;

public sealed record BossRespawn(string Kind, string Raw, int? NominalSeconds, int? MinimumSeconds, int? MaximumSeconds, string? ScheduleTime);
public sealed record BossDefinition(string Id, string Name, string Map, string Category, BossRespawn Respawn, bool Uncertain, string? UncertaintyNote);
public sealed record BossKill(string Id, string BossId, string Server, DateTimeOffset KilledAt);
public sealed record BossTimer(BossDefinition Boss, string Server, DateTimeOffset KilledAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, string Status);

public sealed class BossTracker
{
    public IReadOnlyList<BossDefinition> Bosses { get; }
    private readonly List<BossKill> kills;
    public IReadOnlyList<BossKill> Kills => kills;

    public BossTracker(IReadOnlyList<BossDefinition> bosses, IEnumerable<BossKill>? history = null)
    {
        Bosses = bosses;
        kills = history?.OrderByDescending(value => value.KilledAt).Take(500).ToList() ?? [];
    }

    public static IReadOnlyList<BossDefinition> LoadCatalogue(string pathname)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(pathname));
        var result = new List<BossDefinition>();
        foreach (var value in document.RootElement.GetProperty("records").EnumerateArray())
        {
            var respawn = value.GetProperty("respawn");
            int? Number(string name) => respawn.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number ? field.GetInt32() : null;
            string? Text(string name) => respawn.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
            result.Add(new(value.GetProperty("id").GetString()!, value.GetProperty("name").GetString()!, value.GetProperty("map").GetString()!, value.GetProperty("category").GetString()!,
                new(respawn.GetProperty("kind").GetString()!, respawn.GetProperty("raw").GetString()!, Number("nominal_seconds"), Number("minimum_seconds"), Number("maximum_seconds"), Text("schedule_time")),
                value.TryGetProperty("uncertain", out var uncertain) && uncertain.GetBoolean(), value.TryGetProperty("uncertainty_note", out var note) && note.ValueKind == JsonValueKind.String ? note.GetString() : null));
        }
        return result;
    }

    public BossKill Record(string bossId, string server, DateTimeOffset killedAt)
    {
        if (!Bosses.Any(value => value.Id == bossId)) throw new ArgumentException("Unknown boss entry.", nameof(bossId));
        if (string.IsNullOrWhiteSpace(server) || server.Length > 40) throw new ArgumentException("Invalid server.", nameof(server));
        var kill = new BossKill(Guid.NewGuid().ToString("N"), bossId, server.Trim(), killedAt);
        kills.Insert(0, kill); if (kills.Count > 500) kills.RemoveRange(500, kills.Count - 500);
        return kill;
    }

    public bool Undo(string id) => kills.RemoveAll(value => value.Id == id) > 0;

    public IReadOnlyList<BossTimer> Timers(DateTimeOffset now) => kills
        .GroupBy(value => (value.BossId, value.Server), StringTupleComparer.OrdinalIgnoreCase)
        .Select(group => group.OrderByDescending(value => value.KilledAt).First())
        .Select(kill => Timer(kill, now)).Where(value => value is not null).Select(value => value!).OrderBy(value => value.StartsAt ?? DateTimeOffset.MaxValue).ToArray();

    private BossTimer? Timer(BossKill kill, DateTimeOffset now)
    {
        var boss = Bosses.FirstOrDefault(value => value.Id == kill.BossId);
        if (boss is null) return null;
        DateTimeOffset? start = null, end = null;
        string status;
        if (boss.Respawn.Kind == "interval" && boss.Respawn.NominalSeconds is int seconds) start = end = kill.KilledAt.AddSeconds(seconds);
        else if (boss.Respawn.Kind == "window" && boss.Respawn.MinimumSeconds is int minimum && boss.Respawn.MaximumSeconds is int maximum) { start = kill.KilledAt.AddSeconds(minimum); end = kill.KilledAt.AddSeconds(maximum); }
        status = start is null ? "Recorded; catalogue has no exact time" : now < start ? "Upcoming" : end is not null && now <= end ? "Window open" : "Overdue / kill unrecorded";
        return new(boss, kill.Server, kill.KilledAt, start, end, status);
    }

    private sealed class StringTupleComparer : IEqualityComparer<(string BossId, string Server)>
    {
        public static readonly StringTupleComparer OrdinalIgnoreCase = new();
        public bool Equals((string BossId, string Server) x, (string BossId, string Server) y) => string.Equals(x.BossId, y.BossId, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Server, y.Server, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string BossId, string Server) obj) => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.BossId), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Server));
    }
}
