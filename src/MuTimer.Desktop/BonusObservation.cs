using System;
using System.Collections.Generic;

namespace MuTimer;

public sealed record BonusSource(string Id, string Name, Dictionary<string, int> Values);
public sealed record BonusSnapshot(IReadOnlyList<BonusSource> Sources, int AttackSpeed, int MagicSpeed);
public static class BonusParser
{
    // Exact build: 00824ca0 returns *( *(uint*)08b22fe4 + 14 ). FD handler
    // 0066cfc0 fills these slots; 008291f0 labels each field in buff tooltips.
    public static uint RootPointer=>BlessClientProfile.Current.BonusRoot;
    public const int Size = 0xb0;
    public static BonusSnapshot? Parse(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, ReadOnlySpan<byte> speedA, ReadOnlySpan<byte> speedB, int classId)
    {
        if (a.Length != Size || b.Length != Size || speedA.Length != 14 || speedB.Length != 14 || !speedA.SequenceEqual(speedB)) return null;
        var sources = new List<BonusSource>();
        (string id, string name, (string key, int at)[] fields)[] schema = {
            ("power", "Power Buff", new[] {("level",0x0c),("damagePercent",0x10),("defensePercent",0x10),("excellentBonus",0x18),("criticalBonus",0x1c),("hpFlat",0x20)}),
            ("guild", "Guild Buff", new[] {("level",0x5c),("defenseFlat",0x54),("truePvpDamage",0x58),("excellentBonus",0x60),("criticalBonus",0x64),("hpFlat",0x68),("xpPercent",0x9c)}),
            ("set", "Set Bonus", new[] {("level",0x48),("defensePercent",0x3c),("physicalPercent",0x40),("magicPercent",0x44),("criticalBonus",0x4c),("hpFlat",0x50)}),
            ("buff130", "Buff 130", new[] {("defensePercent",0x24),("physicalPercent",0x28),("magicPercent",0x2c),("excellentBonus",0x30),("criticalBonus",0x34)}),
            ("creep", "Creep / TDM Buff", new[] {("level",0x78),("defenseFlat",0x6c),("physicalFlat",0x70),("magicFlat",0x74),("hpFlat",0x80)}),
            ("siege", "Siege Buff", new[] {("damagePercent",0xa4),("reduction",0xa0),("truePvpDamage",0xa8),("hpFlat",0xac)})
        };
        foreach (var source in schema)
        {
            var values = new Dictionary<string, int>(); bool stable = true;
            foreach (var field in source.fields)
            {
                if (!a.Slice(field.at,4).SequenceEqual(b.Slice(field.at,4))) { stable = false; break; }
                int value = BlessMemoryParser.Int32(b, field.at);
                if (value < 0 || value > (field.key.EndsWith("Percent") || field.key == "reduction" ? 1000 : 2000000000)) { stable = false; break; }
                values[field.key] = value;
            }
            // Zero-filled cached slots do not establish whether the buff is active or absent.
            if (stable && System.Linq.Enumerable.Any(values.Values, value => value != 0)) sources.Add(new(source.id, source.name, values));
        }
        int offset = classId switch { 0 => 0x88, 1 => 0x88, 2 => 0x88, 3 => 0x90, 4 => 0x88, _ => -1 };
        // Only the MG tooltip provides distinct physical and magic two-handed bonuses.
        if (classId == 3 && a.Slice(0x8c,8).SequenceEqual(b.Slice(0x8c,8)))
        {
            int magic = BlessMemoryParser.Int32(b,0x8c), physical = BlessMemoryParser.Int32(b,0x90);
            if (magic is >= 0 and <= 1000 && physical is >= 0 and <= 1000 && magic + physical > 0)
                sources.Add(new("twohand", "Two-handed bonus", new() { ["magicPercent"] = magic, ["physicalPercent"] = physical }));
        }
        else if (offset >= 0 && a.Slice(offset,4).SequenceEqual(b.Slice(offset,4)))
        {
            int value = BlessMemoryParser.Int32(b,offset);
            if (value is > 0 and <= 1000) sources.Add(new("twohand", classId == 4 ? "Dark Raven bonus" : classId == 2 ? "Bow / crossbow bonus" : "Two-handed bonus", new() { [classId == 0 ? "magicPercent" : classId == 4 ? "ravenPercent" : "physicalPercent"] = value }));
        }
        return new(sources, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(speedB), System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(speedB[12..]));
    }
}
