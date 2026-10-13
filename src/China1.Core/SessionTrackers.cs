namespace China1.Core;

public sealed record XpSessionMetrics(
    bool Active, ulong Gained, ulong Lost, long Net, double ActiveSeconds,
    double? RecentPerHour, double? SessionPerHour, double? SecondsToNext,
    string Character, int Level, string Status);

public sealed class XpSessionTracker
{
    private sealed record Sample(DateTimeOffset At, double Seconds, long Delta);
    private readonly Queue<Sample> recent = [];
    private string? identity;
    private CharacterIdentity? last;
    private DateTimeOffset lastAt;
    private ulong gained, lost;
    private double seconds;
    private string status = "Connect the client to measure XP.";

    public void Reset()
    {
        identity = null; last = null; recent.Clear(); gained = lost = 0; seconds = 0;
        status = "XP session reset; waiting for a fresh baseline.";
    }

    public XpSessionMetrics Observe(string session, CharacterIdentity? character, DateTimeOffset at)
    {
        if (character is null)
        {
            last = null;
            status = "Observation paused; offline gaps are excluded.";
            return Snapshot(at);
        }

        string nextIdentity = $"{session}:{character.Nickname}:{character.ClassId}";
        if (identity != nextIdentity || last is not null && character.Level < last.Level)
        {
            identity = nextIdentity; last = null; recent.Clear(); gained = lost = 0; seconds = 0;
            status = "New character session; measuring a fresh baseline.";
        }

        if (last is not null)
        {
            double elapsed = (at - lastAt).TotalSeconds;
            if (elapsed is > 0 and <= 5)
            {
                long delta = (long)character.Experience - last.Experience;
                seconds += elapsed;
                if (delta >= 0) gained += (ulong)delta; else lost += (ulong)-delta;
                recent.Enqueue(new(at, elapsed, delta));
                status = "Observed XP counters; sampling gaps are excluded.";
            }
            else status = "Sampling gap excluded; resumed from a fresh baseline.";
        }
        last = character; lastAt = at;
        return Snapshot(at);
    }

    public XpSessionMetrics Snapshot(DateTimeOffset now)
    {
        while (recent.TryPeek(out var item) && item.At < now.AddMinutes(-5)) recent.Dequeue();
        double recentSeconds = recent.Sum(value => value.Seconds);
        long recentNet = recent.Sum(value => value.Delta);
        long net = (long)gained - (long)lost;
        double? rate = last is not null && recentSeconds >= 30 ? recentNet / recentSeconds * 3600 : null;
        uint remaining = last is null ? 0 : last.NextExperience > last.Experience ? last.NextExperience - last.Experience : 0;
        return new(last is not null, gained, lost, net, seconds, rate,
            seconds >= 30 ? net / seconds * 3600 : null,
            rate > 0 && remaining > 0 ? remaining / rate.Value * 3600 : null,
            last?.Nickname ?? "No character", last?.Level ?? 0, status);
    }
}

public sealed record DamageKindMetrics(string Kind, int Hits, ulong Damage);
public sealed record DpsSessionMetrics(
    bool Active, ulong TotalDamage, int Hits, double ActiveSeconds,
    double? RecentDps, double? SessionDps, double? HourProjection,
    int CompactHits, int DoubleVisualHits, IReadOnlyList<DamageKindMetrics> Kinds, string Status);

public sealed class DpsSessionTracker
{
    private sealed record Hit(DateTimeOffset At, uint Damage);
    private readonly Queue<Hit> recent = [];
    private readonly Dictionary<string, (int Hits, ulong Damage)> kinds = [];
    private string? session;
    private DateTimeOffset? lastAt;
    private ulong total;
    private int hits, compact, doubleVisual;
    private double seconds;

    public void Reset()
    {
        session = null; lastAt = null; recent.Clear(); kinds.Clear(); total = 0; hits = compact = doubleVisual = 0; seconds = 0;
    }

    public DpsSessionMetrics Observe(string activeSession, IReadOnlyList<DamageSample> samples, DateTimeOffset at)
    {
        if (session != activeSession)
        {
            session = activeSession; lastAt = null; recent.Clear(); kinds.Clear(); total = 0; hits = compact = doubleVisual = 0; seconds = 0;
        }
        if (lastAt is not null)
        {
            double elapsed = (at - lastAt.Value).TotalSeconds;
            if (elapsed is > 0 and <= 5) seconds += elapsed;
        }
        lastAt = at;
        foreach (var sample in samples.Where(value => value.Damage is > 0 and < 0x80000000))
        {
            total += sample.Damage; hits++; compact += sample.Compact ? 1 : 0; doubleVisual += sample.DoubleVisual ? 1 : 0;
            recent.Enqueue(new(at, sample.Damage));
            var kind = kinds.GetValueOrDefault(sample.Kind);
            kinds[sample.Kind] = (kind.Hits + 1, kind.Damage + sample.Damage);
        }
        return Snapshot(at);
    }

    public DpsSessionMetrics Snapshot(DateTimeOffset now)
    {
        while (recent.TryPeek(out var hit) && hit.At < now.AddSeconds(-30)) recent.Dequeue();
        double window = lastAt is null ? 0 : Math.Min(30, seconds);
        ulong windowDamage = (ulong)recent.Sum(value => (decimal)value.Damage);
        double? recentDps = window >= 3 ? windowDamage / window : null;
        return new(lastAt is not null, total, hits, seconds, recentDps,
            seconds >= 3 ? total / seconds : null, recentDps * 3600,
            compact, doubleVisual,
            kinds.OrderByDescending(value => value.Value.Damage).Select(value => new DamageKindMetrics(value.Key, value.Value.Hits, value.Value.Damage)).ToArray(),
            hits == 0 ? "Waiting for fresh outgoing damage visuals." : "Client damage visuals; repeated frames are deduplicated.");
    }
}
