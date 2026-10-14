using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MuTimer;

public sealed record PlayerObservation(int ClassId, int Level, uint Experience, uint NextExperience);
public static class ClientExtraParser
{
    public static uint AttributesPointer=>BlessClientProfile.Current.AttributesPointer;
    public static uint NoticeCount=>BlessClientProfile.Current.NoticeCount;
    public static uint NoticeArray=>BlessClientProfile.Current.NoticeArray;
    public static uint NoticeDeadline=>BlessClientProfile.Current.NoticeDeadline;
    public const int NoticeStride = 0x108, NoticeSlots = 6;
    public static PlayerObservation? Player(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        // Reads begin at attribute+0xb, skipping the character name entirely.
        if (first.Length != 17 || !first.SequenceEqual(second)) return null;
        int raw = first[0], family = raw & 7, level = BinaryPrimitives.ReadUInt16LittleEndian(first.Slice(3, 2));
        uint xp = BinaryPrimitives.ReadUInt32LittleEndian(first.Slice(9, 4)), next = BinaryPrimitives.ReadUInt32LittleEndian(first.Slice(13, 4));
        return raw <= 0x3f && family <= 6 && level is >= 1 and <= 400 && (next == 0 || xp <= next) ? new(family, level, xp, next) : null;
    }
    public static List<string> PublicNotices(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int count)
    {
        if (count is < 0 or > NoticeSlots || first.Length != NoticeSlots * NoticeStride || second.Length != first.Length)
            throw new InvalidDataException("Invalid notice queue.");
        var result = new List<string>();
        for (int i = 0; i < count; i++)
        {
            var a = first.Slice(i * NoticeStride, NoticeStride); var b = second.Slice(i * NoticeStride, NoticeStride);
            // Color/type zero is the public gold announcement; guild color one is excluded.
            if (a[0x104] != 0 || b[0x104] != 0 || !a[..256].SequenceEqual(b[..256])) continue;
            int end = b[..256].IndexOf((byte)0); if (end <= 0) continue;
            result.Add(Encoding.UTF8.GetString(b[..end]));
        }
        return result;
    }
}

public sealed record PublicNoticeFact(string Kind, string Name, string? Map, string Phase);
public sealed class PublicNoticeParser
{
    private readonly Regex kill;
    private readonly string[] maps;
    private readonly Dictionary<string, string> bosses;
    private readonly Dictionary<string, string[]> events = new()
    {
        ["Blood Castle"] = new[] { "blood castle", "bloodcastle" }, ["Chaos Castle"] = new[] { "chaos castle", "chaoscastle" },
        ["Devil Square"] = new[] { "devil square", "devil's square", "devils square" }, ["Colosseum"] = new[] { "colosseum", "coliseum" },
        ["Magic Treasure"] = new[] { "magic treasure" }, ["King of the Ring"] = new[] { "king of the ring", "king ring" }
    };
    public PublicNoticeParser(IEnumerable<string> bossNames, IEnumerable<string> mapNames)
    {
        bosses = bossNames.Distinct().ToDictionary(name => name, name => name, StringComparer.OrdinalIgnoreCase);
        maps = mapNames.Concat(new[] { "Lorencia", "Noria", "Devias", "Atlans", "Tarkan", "Dungeon", "Arkania", "Land of Trial" }).Distinct().OrderByDescending(name => name.Length).ToArray();
        string names = string.Join("|", bossNames.Distinct().OrderByDescending(name => name.Length).Select(Regex.Escape));
        string places = string.Join("|", maps.Select(Regex.Escape));
        kill = new Regex(@"\b(?:slayed|slew|slain|killed|defeated)\s+(?<boss>" + names + @")\s+in\s+(?<map>" + places + @")\.?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    }
    public static PublicNoticeParser FromCatalogue(string path)
    {
        using var data = JsonDocument.Parse(File.ReadAllBytes(path)); var rows = data.RootElement.GetProperty("records").EnumerateArray().ToArray();
        return new(rows.Select(row => row.GetProperty("name").GetString()!), rows.Select(row => row.GetProperty("map").GetString()!));
    }
    public PublicNoticeFact? Parse(string text)
    {
        var match = kill.Match(text);
        if (match.Success) return new("bossKill", bosses[match.Groups["boss"].Value], maps.First(map => map.Equals(match.Groups["map"].Value, StringComparison.OrdinalIgnoreCase)), "killed");
        foreach (var item in events)
        {
            if (!item.Value.Any(alias => text.Contains(alias, StringComparison.OrdinalIgnoreCase))) continue;
            string? map = maps.FirstOrDefault(name => Regex.IsMatch(text, @"(?<![\w])" + Regex.Escape(name) + @"(?![\w])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            string phase = Regex.IsMatch(text, @"\b(ended|finished|winner|won)\b", RegexOptions.IgnoreCase) ? "ended" :
                Regex.IsMatch(text, @"\b(open|opened|opening)\b", RegexOptions.IgnoreCase) ? "open" :
                Regex.IsMatch(text, @"\b(will|minutes?|soon)\b", RegexOptions.IgnoreCase) ? "upcoming" :
                Regex.IsMatch(text, @"\b(started|begun|begins|appeared|spawned)\b", RegexOptions.IgnoreCase) ? "active" : "notice";
            return new("event", item.Key, map, phase);
        }
        return null;
    }
}

public sealed class PublicNoticeTracker
{
    private Dictionary<string, long> seen = new(StringComparer.Ordinal);
    private string? session;
    private long lastTick;
    public IReadOnlyList<string> Observe(string? context, IEnumerable<string> notices, long tick)
    {
        var current = notices.ToHashSet(StringComparer.Ordinal);
        bool prime = context is null || context != session || lastTick == 0 || tick - lastTick > 1000 || tick <= lastTick;
        if (prime) seen.Clear();
        foreach (var stale in seen.Where(item => tick - item.Value > 30000).Select(item => item.Key).ToArray()) seen.Remove(stale);
        var fresh = prime ? Array.Empty<string>() : current.Where(text => !seen.ContainsKey(text)).ToArray();
        foreach (var text in current) seen[text] = tick;
        session = context; lastTick = tick; return fresh;
    }
}
