using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MuTimer;

public sealed record EventReminder(string Key, string Name, string Marker, DateTimeOffset At, string? Map,string EventId="");
public sealed class EventSchedule
{
    private readonly JsonElement definitions;
    private readonly TimeZoneInfo zone;
    public EventSchedule(JsonElement catalogue)
    {
        definitions = catalogue.GetProperty("events").Clone();
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Riga"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time"); }
    }
    public static EventSchedule Load(string path)
    {
        using var data = JsonDocument.Parse(File.ReadAllBytes(path)); return new(data.RootElement);
    }
    public List<EventReminder> Due(JsonElement state, DateTimeOffset now, HashSet<string> delivered)
    {
        if(!state.TryGetProperty("eventSettings",out var settings))return new();
        int lead=settings.GetProperty("leadSeconds").GetInt32();
        return Scheduled(state,now).Where(item=>(item.At-now).TotalSeconds>=-30&&(item.At-now).TotalSeconds<=lead&&!delivered.Contains(item.Key)).ToList();
    }
    public List<EventReminder> Scheduled(JsonElement state,DateTimeOffset now)
    {
        var result = new List<EventReminder>();
        if (!state.TryGetProperty("eventSettings", out var settings)) return result;
        var enabled = settings.GetProperty("enabled").EnumerateArray().Select(value => value.GetString()).ToHashSet();
        var localDate = TimeZoneInfo.ConvertTime(now, zone).Date;
        foreach (var definition in definitions.EnumerateArray())
        {
            var id = definition.GetProperty("id").GetString()!; if (!enabled.Contains(id)) continue;
            var times = definition.GetProperty("times");
            if (settings.TryGetProperty("overrides", out var overrides) && overrides.TryGetProperty(id, out var custom) && custom.GetArrayLength() > 0) times = custom;
            foreach (var value in times.EnumerateArray())
            {
                var text = value.GetString()!;
                if (!TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)) continue;
                for (int day = -1; day <= 1; day++)
                {
                    var local = DateTime.SpecifyKind(localDate.AddDays(day).Add(clock.ToTimeSpan()), DateTimeKind.Unspecified);
                    if (zone.IsInvalidTime(local)) continue;
                    // One alert per wall-clock slot; ambiguous autumn time uses standard time.
                    var at = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
                    var key = "event:" + id + ":" + local.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
                    double seconds = (at - now).TotalSeconds;
                    string? map = definition.TryGetProperty("maps", out var maps) && maps.TryGetProperty(text, out var place) ? place.GetString() : null;
                    result.Add(new(key, definition.GetProperty("name").GetString()!, definition.GetProperty("marker").GetString()!, at, map,id));
                }
            }
        }
        return result.OrderBy(item => item.At).ToList();
    }
}

public static class NotificationWave
{
    public static void Validate(ReadOnlySpan<byte> data)=>Duration(data);
    public static double Duration(ReadOnlySpan<byte> data)
    {
        if (data.Length is < 44 or > 10485760 || !data[..4].SequenceEqual("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WAVE"u8))
            throw new InvalidDataException("Choose a PCM WAV notification sound (up to 30 seconds and 10 MB).");
        uint byteRate = 0; long audioBytes = 0; bool format = false;
        for (int offset = 12; offset + 8 <= data.Length;)
        {
            uint size = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
            if (size > data.Length - offset - 8) throw new InvalidDataException("The WAV file is incomplete.");
            var name = data.Slice(offset, 4); var chunk = data.Slice(offset + 8, (int)size);
            if (name.SequenceEqual("fmt "u8))
            {
                if (chunk.Length < 16) throw new InvalidDataException("Invalid WAV format.");
                ushort encoding = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(chunk), channels = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                uint rate = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
                byteRate = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(chunk[8..]);
                ushort align = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(chunk[12..]), bits = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
                if (encoding != 1 || channels is < 1 or > 2 || bits is not (8 or 16) || rate is < 8000 or > 48000 || align != channels * bits / 8 || byteRate != rate * align)
                    throw new InvalidDataException("Use an 8-bit or 16-bit PCM WAV, mono or stereo, at 8–48 kHz.");
                format = true;
            }
            else if (name.SequenceEqual("data"u8)) audioBytes += size;
            offset = checked(offset + 8 + (int)size + ((int)size & 1));
        }
        if (!format || byteRate == 0 || audioBytes == 0 || audioBytes / (double)byteRate > 30)
            throw new InvalidDataException("Choose a WAV notification sound no longer than 30 seconds.");
        return audioBytes/(double)byteRate;
    }
}
