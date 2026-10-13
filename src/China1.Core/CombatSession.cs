namespace China1.Core;

public sealed record EnemyDamageState(int ObjectId, ulong TotalDamage, double Dps, DateTimeOffset LastHitAt, int HitCount);

public sealed class CombatSession
{
    private sealed class MutableState
    {
        public ulong Total;
        public int Hits;
        public DateTimeOffset First;
        public DateTimeOffset Last;
    }

    private readonly Dictionary<int, MutableState> states = [];
    private string? session;

    public void Reset(string nextSession)
    {
        if (session == nextSession) return;
        session = nextSession;
        states.Clear();
    }

    public void Record(string activeSession, int objectId, uint damage, DateTimeOffset at)
    {
        Reset(activeSession);
        if (damage == 0) return;
        if (!states.TryGetValue(objectId, out var value)) states[objectId] = value = new() { First = at };
        value.Total += damage;
        value.Hits++;
        value.Last = at;
    }

    public IReadOnlyList<EnemyDamageState> Snapshot(DateTimeOffset now)
    {
        return states.Select(pair =>
        {
            var state = pair.Value;
            DateTimeOffset end = now < state.Last.AddSeconds(3) ? now : state.Last.AddSeconds(3);
            double seconds = Math.Max(1, (end - state.First).TotalSeconds);
            return new EnemyDamageState(pair.Key, state.Total, state.Total / seconds, state.Last, state.Hits);
        }).OrderByDescending(value => value.Dps).ToArray();
    }
}
