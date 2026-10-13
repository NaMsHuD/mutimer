using System.Text.Json;

namespace China1.Core;

public sealed record ScheduledEvent(string Id, string Name, string Marker, IReadOnlyList<TimeOnly> Times, int OpenMinutes, int DurationMinutes, string? Note);

public sealed record EventReminder(string Key, string EventId, string Name, string Marker, DateTimeOffset StartsAt, DateTimeOffset NotifyAt);

public sealed class EventSchedule
{
    private readonly IReadOnlyList<ScheduledEvent> events;
    private readonly TimeZoneInfo zone;

    public EventSchedule(IReadOnlyList<ScheduledEvent> events, TimeZoneInfo? zone = null)
    {
        this.events = events;
        this.zone = zone ?? RigaTimeZone();
    }

    public IReadOnlyList<ScheduledEvent> Events => events;

    public static EventSchedule Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var result = new List<ScheduledEvent>();
        foreach (var item in document.RootElement.GetProperty("events").EnumerateArray())
        {
            var times = item.GetProperty("times").EnumerateArray().Select(value => TimeOnly.ParseExact(value.GetString()!, "HH:mm")).ToArray();
            result.Add(new(
                item.GetProperty("id").GetString()!, item.GetProperty("name").GetString()!, item.GetProperty("marker").GetString()!, times,
                item.TryGetProperty("open_minutes", out var open) ? open.GetInt32() : 0,
                item.TryGetProperty("duration_minutes", out var duration) ? duration.GetInt32() : 0,
                item.TryGetProperty("note", out var note) ? note.GetString() : null));
        }
        return new(result);
    }

    public IReadOnlyList<EventReminder> Due(DateTimeOffset now, int leadMinutes, ISet<string> delivered, TimeSpan? window = null)
    {
        leadMinutes = Math.Clamp(leadMinutes, 0, 180);
        TimeSpan tolerance = window ?? TimeSpan.FromSeconds(20);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var dates = new[] { local.Date, local.Date.AddDays(1) };
        var result = new List<EventReminder>();
        foreach (var item in events)
        foreach (DateTime date in dates)
        foreach (TimeOnly time in item.Times)
        {
            var unspecified = DateTime.SpecifyKind(date.Add(time.ToTimeSpan()), DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(unspecified)) continue;
            var start = new DateTimeOffset(unspecified, zone.GetUtcOffset(unspecified)).ToUniversalTime();
            var notify = start.AddMinutes(-leadMinutes);
            string key = $"{item.Id}:{start:O}:{leadMinutes}";
            if (!delivered.Contains(key) && now >= notify && now < notify + tolerance)
                result.Add(new(key, item.Id, item.Name, item.Marker, start, notify));
        }
        return result;
    }

    public EventReminder? Next(string eventId, DateTimeOffset now, int leadMinutes = 0)
    {
        var item = events.FirstOrDefault(value => value.Id == eventId);
        if (item is null) return null;
        var local = TimeZoneInfo.ConvertTime(now, zone);
        for (int day = 0; day <= 1; day++)
        foreach (TimeOnly time in item.Times)
        {
            var date = local.Date.AddDays(day).Add(time.ToTimeSpan());
            var at = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), zone.GetUtcOffset(date)).ToUniversalTime();
            if (at >= now) return new($"{item.Id}:{at:O}:{leadMinutes}", item.Id, item.Name, item.Marker, at, at.AddMinutes(-leadMinutes));
        }
        return null;
    }

    private static TimeZoneInfo RigaTimeZone()
    {
        foreach (string id in new[] { "Europe/Riga", "FLE Standard Time" })
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { } catch (InvalidTimeZoneException) { }
        return TimeZoneInfo.Utc;
    }
}
