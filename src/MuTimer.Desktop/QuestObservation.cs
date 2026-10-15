using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MuTimer;

public sealed record QuestProgressFact(string Kind, string Target, int Completed, int Required);
public static class QuestProgressParser
{
    static readonly Regex Pattern = new(@"^\[(?<kind>R?Quest)\] Killed (?<target>[^\[\]\r\n]{1,100}) \[(?<done>\d{1,7})/(?<total>\d{1,7})\]$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20));
    public static QuestProgressFact? Parse(string text)
    {
        if (text.Length > 200 || text.Contains('\n') || text.Contains('\r')) return null;
        var match = Pattern.Match(text);
        if (!match.Success || !int.TryParse(match.Groups["done"].Value, out int done) || !int.TryParse(match.Groups["total"].Value, out int total) || total is < 1 or > 1000000 || done > total) return null;
        return new(match.Groups["kind"].Value == "RQuest" ? "random" : "main", match.Groups["target"].Value.Trim(), done, total);
    }
}

// October 13 build: UI singleton 00592f00 -> 00a77958, chat getter 00577480 (+20),
// vector getter 004d3b60: category 6 (+40) holds /quest replies; category 3 (+58)
// holds blue system notices (00667430 -> 004d3550 with type 3), including kill counters.
// Bounded, twice-checked reads only. Never calls client code or reads player chat categories.
public sealed class QuestMessageObserver
{
    public const uint ChatPointer = 0x00a77978;
    HashSet<string> seen = new(StringComparer.Ordinal);
    string? context;
    uint previousChat;
    public IReadOnlyList<QuestProgressFact> LastSnapshot { get; private set; } = Array.Empty<QuestProgressFact>();
    public int LastRecordCount { get; private set; }
    public void Reset() { seen.Clear(); context = null; previousChat = 0; LastSnapshot=Array.Empty<QuestProgressFact>(); LastRecordCount=0; }
    static uint U(byte[] b, int offset) => BlessMemoryParser.UInt32(b, offset);
    // This x86 executable is LARGEADDRESSAWARE; real text records can exceed 0x80000000.
    static bool Pointer(uint value) => value >= 0x10000 && value < 0xffff0000;
    public IReadOnlyList<QuestProgressFact> Observe(string identity, Func<uint, int, byte[]> read)
    {
        if (BlessClientProfile.Current != BlessClientProfile.OctoberUpdate) { Reset(); return Array.Empty<QuestProgressFact>(); }
        uint chat = U(read(ChatPointer, 4), 0);
        if (!Pointer(chat)) throw new InvalidDataException("System message list is unavailable.");
        var current = new HashSet<string>(StringComparer.Ordinal);
        var fresh = new List<QuestProgressFact>();
        var snapshot = new List<QuestProgressFact>();
        bool prime = context != identity || previousChat != chat;
        int recordCount=0;
        foreach(uint vectorOffset in new uint[]{0x40,0x58})
        {
            var vector = read(checked(chat + vectorOffset), 12);
            uint begin = U(vector, 0), end = U(vector, 4), capacity = U(vector, 8);
            if (begin == 0 && end == 0 && capacity == 0) continue;
            if (!Pointer(begin) || end < begin || capacity < end || end - begin > 200 * 4 || capacity - begin > 4096 || (end - begin) % 4 != 0) throw new InvalidDataException("Invalid system message bounds.");
            int count = (int)((end - begin) / 4), skip = Math.Max(0, count - 32);
            var pointers = read(checked(begin + (uint)(skip * 4)), (count - skip) * 4);
            recordCount+=count;
            for (int offset = 0; offset < pointers.Length; offset += 4)
            {
                uint record = U(pointers, offset);
                if (!Pointer(record)) continue;
                var first = read(record, 0x38);
                if (U(first, 0x30) != (vectorOffset==0x40?6u:3u) || U(first, 0x10) != 0) continue; // system category, empty sender
                uint length = U(first, 0x28), limit = U(first, 0x2c);
                if (length is < 1 or > 200 || limit < length || limit > 4096) continue;
                byte[] text;
                if (limit < 16) text = first.AsSpan(0x18, (int)length).ToArray();
                else
                {
                    uint buffer = U(first, 0x18);
                    if (!Pointer(buffer)) continue;
                    text = read(buffer, (int)length);
                    if (!text.SequenceEqual(read(buffer, (int)length))) continue;
                }
                if (!first.SequenceEqual(read(record, first.Length))) continue;
                var fact = QuestProgressParser.Parse(Encoding.UTF8.GetString(text));
                if (fact is null) continue;
                snapshot.Add(fact);
                string key = record.ToString("X8") + ":" + Convert.ToHexString(first) + ":" + Convert.ToHexString(text);
                current.Add(key);
                if (!prime && !seen.Contains(key)) fresh.Add(fact);
            }
            if (!vector.SequenceEqual(read(checked(chat + vectorOffset), 12)) || chat != U(read(ChatPointer, 4), 0) || !pointers.SequenceEqual(read(checked(begin + (uint)(skip * 4)), pointers.Length))) throw new InvalidDataException("System messages changed during observation.");
        }
        seen = current; context = identity; previousChat = chat; LastSnapshot = snapshot; LastRecordCount = recordCount;
        return fresh;
    }
}
