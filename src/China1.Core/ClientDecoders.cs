using System.Buffers.Binary;
using System.Text;

namespace China1.Core;

public static class ClientDecoders
{
    private static int I32(ReadOnlySpan<byte> value, int offset) => BinaryPrimitives.ReadInt32LittleEndian(value.Slice(offset, 4));
    private static uint U32(ReadOnlySpan<byte> value, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(value.Slice(offset, 4));
    private static ushort U16(ReadOnlySpan<byte> value, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(value.Slice(offset, 2));
    private static float F32(ReadOnlySpan<byte> value, int offset) => BitConverter.Int32BitsToSingle(I32(value, offset));

    public static string? Ascii(ReadOnlySpan<byte> value)
    {
        int end = value.IndexOf((byte)0);
        if (end >= 0) value = value[..end];
        if (value.IsEmpty) return null;
        foreach (byte character in value) if (character is < 32 or > 126) return null;
        string result = Encoding.ASCII.GetString(value).Trim();
        return result.Length == 0 ? null : result;
    }

    public static CharacterIdentity? Identity(ReadOnlySpan<byte> heroA, ReadOnlySpan<byte> heroB, ReadOnlySpan<byte> attributesA, ReadOnlySpan<byte> attributesB)
    {
        if (heroA.Length != ClientLayout.CharacterSize || heroB.Length != heroA.Length || attributesA.Length != 17 || attributesB.Length != attributesA.Length)
            return null;
        if (!heroA.Slice(ClientLayout.Name, 11).SequenceEqual(heroB.Slice(ClientLayout.Name, 11)) || !attributesA.SequenceEqual(attributesB)) return null;
        string? name = Ascii(heroB.Slice(ClientLayout.Name, 11));
        int rawClass = attributesB[0], classId = rawClass & 7;
        int level = U16(attributesB, 3);
        uint experience = U32(attributesB, 9), next = U32(attributesB, 13);
        if (name is null || rawClass > 0x3f || classId > 6 || level is < 1 or > 400 || next != 0 && experience > next) return null;
        return new(name, classId, level, experience, next);
    }

    public static CharacterStats? Stats(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        if (first.Length != 64 || second.Length != first.Length) return null;
        foreach (var field in new[] { (0, 10), (16, 4), (24, 4), (60, 4) })
            if (!first.Slice(field.Item1, field.Item2).SequenceEqual(second.Slice(field.Item1, field.Item2))) return null;
        int strength = U16(second, 0), agility = U16(second, 2), vitality = U16(second, 4), energy = U16(second, 6), command = U16(second, 8);
        uint health = U32(second, 16), mana = U32(second, 24), ag = U32(second, 60);
        if (strength == 0 || agility == 0 || vitality == 0 || energy == 0 || health == 0 || mana == 0) return null;
        return new(strength, agility, vitality, energy, command, health, mana, ag);
    }

    public static EquipmentSnapshot DecodeEquipment(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, Func<int, string?>? resolveName = null)
    {
        int expected = ClientLayout.EquipmentItemSize * ClientLayout.EquipmentCount;
        if (first.Length != expected || second.Length != expected) throw new InvalidDataException("Equipment table is incomplete.");
        var result = new List<EquipmentItem>();
        for (int slot = 0; slot < ClientLayout.EquipmentCount; slot++)
        {
            var a = first.Slice(slot * ClientLayout.EquipmentItemSize, ClientLayout.EquipmentItemSize);
            var b = second.Slice(slot * ClientLayout.EquipmentItemSize, ClientLayout.EquipmentItemSize);
            if (!a[..2].SequenceEqual(b[..2])) throw new InvalidDataException("Equipment identity changed during sampling.");
            int type = BinaryPrimitives.ReadInt16LittleEndian(b);
            if (type == -1) continue;
            if (type is < 0 or > 8191 || !a[..0x5b].SequenceEqual(b[..0x5b]) || b[8] > 1 || b[0x25] > 8 || b[0x4f] > 5 || b[0x49] > 1)
                throw new InvalidDataException("Equipment options changed or are invalid.");
            int encoded = I32(b, 2);
            if (encoded is < 0 or > 255) throw new InvalidDataException("Equipment level is invalid.");
            int[] offsets = [0x19, 0x1b, 0x1f, 0x1d, 0x21];
            string[] keys = ["strength", "agility", "vitality", "energy", "command"];
            var requirements = new Dictionary<string, int>();
            for (int index = 0; index < keys.Length; index++) requirements[keys[index]] = U16(b, offsets[index]);
            result.Add(new(slot, type, encoded >> 3 & 15, resolveName?.Invoke(type), b[0x16], (encoded & 128) != 0, (encoded & 4) != 0, b[0x17] & 63, b[0x18] & 3, false,
                b[8] != 0, U16(b, 9), U16(b, 11), U16(b, 14), U16(b, 16), b[0x13], b[0x12], requirements, U16(b, 0x23)));
        }
        return new(result, "Local CHARACTER_MACHINE equipment records");
    }

    public static EquipmentSnapshot EquipmentDetails(EquipmentSnapshot items, ReadOnlySpan<byte> addedA, ReadOnlySpan<byte> addedB, ReadOnlySpan<byte> pointsA, ReadOnlySpan<byte> pointsB, ReadOnlySpan<byte> speedA, ReadOnlySpan<byte> speedB)
    {
        if (addedA.Length != 14 || addedB.Length != 14 || !addedA.SequenceEqual(addedB)) throw new InvalidDataException("Added stats changed during sampling.");
        if (pointsA.Length != 4 || pointsB.Length != 4 || !pointsA.SequenceEqual(pointsB)) throw new InvalidDataException("Available points changed during sampling.");
        if (speedA.Length != 14 || speedB.Length != 14 || !speedA.SequenceEqual(speedB)) throw new InvalidDataException("Speed counters changed during sampling.");
        string[] keys = ["strength", "agility", "vitality", "energy", "command"];
        int[] offsets = [0, 2, 4, 6, 12];
        var added = new Dictionary<string, int>();
        for (int index = 0; index < keys.Length; index++) added[keys[index]] = U16(addedB, offsets[index]);
        return items with { AddedStats = added, AvailablePoints = U32(pointsB, 0), AttackSpeed = U16(speedB, 0), MagicSpeed = U16(speedB, 12) };
    }

    public static Position? HeroPosition(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        if (first.Length != ClientLayout.CharacterSize || second.Length != first.Length || first[ClientLayout.Live] != 1 || second[ClientLayout.Live] != 1)
            return null;
        if (!first.Slice(ClientLayout.ObjectKey, 2).SequenceEqual(second.Slice(ClientLayout.ObjectKey, 2)) ||
            !first.Slice(0x40c, 12).SequenceEqual(second.Slice(0x40c, 12))) return null;
        var point = Position(second, 0x40c);
        int tileX = I32(second, ClientLayout.TileX), tileY = I32(second, ClientLayout.TileY);
        if (point is null || tileX is < 0 or > 255 || tileY is < 0 or > 255 || Math.Abs(point.X - (tileX + .5f) * 100) > 100 || Math.Abs(point.Y - (tileY + .5f) * 100) > 100)
            return null;
        return point;
    }

    public static IReadOnlyList<NearbyPlayer> NearbyPlayers(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int heroOffset, Position? hero)
    {
        if (first.Length != ClientLayout.CharacterTableSize || second.Length != first.Length) throw new InvalidDataException("Character table is incomplete.");
        var found = new List<NearbyPlayer>();
        for (int offset = 0; offset < first.Length; offset += ClientLayout.CharacterSize)
        {
            if (offset == heroOffset) continue;
            var a = first.Slice(offset, ClientLayout.CharacterSize);
            var b = second.Slice(offset, ClientLayout.CharacterSize);
            if (a[ClientLayout.Live] != 1 || b[ClientLayout.Live] != 1 || a[ClientLayout.Visible] != 1 || b[ClientLayout.Visible] != 1 ||
                a[ClientLayout.Kind] is not (1 or 128) || b[ClientLayout.Kind] != a[ClientLayout.Kind] ||
                !a.Slice(ClientLayout.ObjectKey, 2).SequenceEqual(b.Slice(ClientLayout.ObjectKey, 2))) continue;
            int key = BinaryPrimitives.ReadInt16LittleEndian(b.Slice(ClientLayout.ObjectKey, 2));
            if (key < 0) continue;
            string? name = null;
            if (a.Slice(ClientLayout.Name, 11).SequenceEqual(b.Slice(ClientLayout.Name, 11)) && b.Slice(ClientLayout.Name, 11).IndexOf((byte)0) > 0)
                name = Ascii(b.Slice(ClientLayout.Name, 11));
            if (b[ClientLayout.Kind] == 128) name = "Unknown";
            Position? position = null;
            int x = I32(b, ClientLayout.TileX), y = I32(b, ClientLayout.TileY);
            if (x is >= 0 and <= 255 && y is >= 0 and <= 255 && x == I32(a, ClientLayout.TileX) && y == I32(a, ClientLayout.TileY) &&
                a.Slice(0x40c, 12).SequenceEqual(b.Slice(0x40c, 12)))
                position = Position(b, 0x40c);
            uint? hp = a.Slice(0x8c, 4).SequenceEqual(b.Slice(0x8c, 4)) ? U32(b, 0x8c) : null;
            uint? mana = a.Slice(0x90, 4).SequenceEqual(b.Slice(0x90, 4)) ? U32(b, 0x90) : null;
            // The receive handlers prove these fields are HP/mana caches, but the
            // table exposes no packet timestamp. Suppress default/sentinel HP so a
            // never-populated slot is not presented as a live zero-health reading.
            if (hp is 0 or uint.MaxValue) { hp = null; mana = null; }
            int? classId = a[0x17] == b[0x17] && b[0x17] <= 0x3f && (b[0x17] & 7) <= 6 ? b[0x17] & 7 : null;
            var visuals = VisualEquipment(a, b);
            double? distance = hero is null || position is null ? null : hero.DistanceTo(position) / 100;
            found.Add(new(key, name, classId, null, position, distance, hp, mana, visuals, 0, 0, "Client-received cache; packet age is not exposed"));
        }
        return found.Where(item => found.Count(other => other.ObjectId == item.ObjectId) == 1).ToArray();
    }

    private static IReadOnlyList<EquipmentItem> VisualEquipment(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        int[] offsets = [0x1c4, 0x1e4, 0x124, 0x144, 0x164, 0x184, 0x1a4, 0x204, 0x224];
        var result = new List<EquipmentItem>();
        for (int slot = 0; slot < offsets.Length; slot++)
        {
            int at = offsets[slot];
            if (!first.Slice(at, 4).SequenceEqual(second.Slice(at, 4))) continue;
            int model = U16(second, at), type = model - 0x63f;
            if (type is < 0 or > 8191 || second[at + 2] > 15) continue;
            result.Add(new(slot, type, second[at + 2], null, 0, false, false, second[at + 3] & 63, null, true));
        }
        return result;
    }

    public static IReadOnlyList<DamageSample> DamagePoints(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        int expected = ClientLayout.DamagePointCount * ClientLayout.DamagePointStride;
        if (first.Length != expected || second.Length != expected) throw new InvalidDataException("Damage-point table is incomplete.");
        var result = new List<DamageSample>();
        for (int slot = 0; slot < ClientLayout.DamagePointCount; slot++)
        {
            var a = first.Slice(slot * ClientLayout.DamagePointStride, ClientLayout.DamagePointStride);
            var b = second.Slice(slot * ClientLayout.DamagePointStride, ClientLayout.DamagePointStride);
            if (a[0] != 1 || b[0] != 1 || !a.Slice(4, 4).SequenceEqual(b.Slice(4, 4)) || !a.Slice(0x14, 8).SequenceEqual(b.Slice(0x14, 8)) || !a.Slice(0x20, 12).SequenceEqual(b.Slice(0x20, 12))) continue;
            uint damage = U32(b, 4);
            float x = F32(b, 0x14), y = F32(b, 0x18), z = F32(b, 0x1c), r = F32(b, 0x20), g = F32(b, 0x24), blue = F32(b, 0x28), scale = F32(b, 0x10), gravity = F32(b, 0x54);
            if (damage is 0 or >= 0x80000000 || new[] { x, y, z, r, g, blue, scale, gravity }.Any(value => !float.IsFinite(value)) ||
                x is < 0 or > 30000 || y is < 0 or > 30000 || Math.Abs(z) > 20000 || gravity is <= 0 or > 10.01f || scale is < 0 or > 100.01f) continue;
            string? kind = DamageKind(r, g, blue);
            if (kind is null) continue;
            result.Add(new(slot, damage, x, y, z, gravity, kind, false, scale + (10 - gravity) * (5 / .3f) > 80));
        }
        return result;
    }

    public static IReadOnlyList<GroundItem> GroundItems(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, Func<int, string?>? resolveName = null)
    {
        int expected = ClientLayout.DropSize * ClientLayout.DropCount;
        if (first.Length != expected || second.Length != expected) throw new InvalidDataException("Ground-item table is incomplete.");
        var result = new List<GroundItem>();
        for (int slot = 0; slot < ClientLayout.DropCount; slot++)
        {
            var a = first.Slice(slot * ClientLayout.DropSize, ClientLayout.DropSize);
            var b = second.Slice(slot * ClientLayout.DropSize, ClientLayout.DropSize);
            if (a[0x70] > 1 || b[0x70] > 1 || a[0x70] != b[0x70]) throw new InvalidDataException("Ground items changed during observation.");
            if (b[0x70] == 0) continue;
            if (a[0x78] > 1 || b[0x78] > 1 || a[0x78] != b[0x78] || !a.Slice(2, 6).SequenceEqual(b.Slice(2, 6)) || !a.Slice(0x174, 12).SequenceEqual(b.Slice(0x174, 12)))
                throw new InvalidDataException("Ground-item identity or position changed.");
            Position? point = Position(b, 0x174);
            if (point is null) throw new InvalidDataException("Ground-item coordinates are unreadable.");
            int type = U16(b, 2);
            int level = type == 0x1c0f ? 0 : I32(b, 4) >> 3 & 15;
            result.Add(new(slot, type, level, type == 0x1c0f ? "Zen" : resolveName?.Invoke(type), b[0x78] == 1, point));
        }
        return result;
    }

    private static string? DamageKind(float r, float g, float b)
    {
        (string Name, float R, float G, float B)[] palette =
        [
            ("normal", 1, .6f, 0), ("perfect", 0, 1, 1), ("excellent", 0, 1, .6f),
            ("critical", 0, .6f, 1), ("reflect", 1, 0, 1), ("poison", 0, 1, 0), ("dot", .7f, .4f, 1)
        ];
        return palette.FirstOrDefault(item => Close(r, item.R) && Close(g, item.G) && Close(b, item.B)).Name;
    }

    private static bool Close(float a, float b) => Math.Abs(a - b) < .015f;

    private static Position? Position(ReadOnlySpan<byte> value, int offset)
    {
        float x = F32(value, offset), y = F32(value, offset + 4), z = F32(value, offset + 8);
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z) && x is >= 0 and < 25600 && y is >= 0 and < 25600 && z is >= -10000 and <= 10000
            ? new(x, y, z)
            : null;
    }
}
