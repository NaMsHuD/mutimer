using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuTimer;

// Other players in the client's character table. They use the same record layout as monsters, with
// a different kind byte. Everything here is decoded from memory the client already holds; nothing
// is requested from the server and nothing is written to the game.
//
// UNVERIFIED for remote players: TargetSlotOffset. 0x7c is the hero's resolved-victim slot
// (handler 00652640). Whether remote players' records populate it, and whether it goes stale
// after an attack ends, needs a live test. Candidates are therefore never treated as a confirmed killer.
public sealed record NearbyPlayer(int Slot, int Id, string Name, int X, int Y, bool PositionVerified, bool Visible, bool Dead, int? TargetSlot, int? ClassId = null)
{
    public bool HasPosition => PositionVerified && X is >= 0 and <= 255 && Y is >= 0 and <= 255;
}

public sealed record AttackerCandidate(int Slot, string Name, double Distance);

public static class NearbyPlayerParser
{
    // ClassByteOffset is the byte RenderModelParser.Class reads for the hero;
    // applying the same family interpretation to remote players still needs a live check.
    // Level is deliberately absent: no verified level field exists in the character record (the old parser reported null too).
    // Concealed records (kind 128) are never listed: the game blanks those names and does not draw them, so
    // exposing their presence or position would reveal more than the client shows.
    public const int TargetSlotOffset = 0x7c, ClassByteOffset = 0x17, NameBytes = 11, MaxCandidateTiles = 12, PlayerKind = 1;

    public static List<NearbyPlayer> ParseStable(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int heroOffset)
    {
        if (first.Length != BlessClientProfile.TableSize || second.Length != first.Length) throw new InvalidDataException("Incomplete character table.");
        var result = new List<NearbyPlayer>();
        if (heroOffset < 0 || heroOffset >= first.Length || heroOffset % BlessClientProfile.CharacterSize != 0) return result;
        // The observed hero must have the established player kind. Never let a transformed
        // or concealed hero redefine which remote records count as ordinary players.
        if (first[heroOffset + BlessClientProfile.Kind] != PlayerKind || second[heroOffset + BlessClientProfile.Kind] != PlayerKind) return result;
        if(first[heroOffset+BlessClientProfile.Live]!=1||second[heroOffset+BlessClientProfile.Live]!=1||
           !first.Slice(heroOffset+BlessClientProfile.Key,2).SequenceEqual(second.Slice(heroOffset+BlessClientProfile.Key,2)))return result;
        int heroSlot = heroOffset / BlessClientProfile.CharacterSize;
        for (int slot = 0; slot < BlessClientProfile.CharacterCount; slot++)
        {
            if (slot == heroSlot) continue;
            var a = first.Slice(slot * BlessClientProfile.CharacterSize, BlessClientProfile.CharacterSize);
            var b = second.Slice(slot * BlessClientProfile.CharacterSize, BlessClientProfile.CharacterSize);
            if (a[BlessClientProfile.Live] != 1 || b[BlessClientProfile.Live] != 1 ||
                a[BlessClientProfile.Kind] != PlayerKind || b[BlessClientProfile.Kind] != PlayerKind) continue;
            int id = BinaryPrimitives.ReadInt16LittleEndian(b.Slice(BlessClientProfile.Key, 2));
            if (id < 0 || !a.Slice(BlessClientProfile.Key, 2).SequenceEqual(b.Slice(BlessClientProfile.Key, 2))) continue;
            // Same bounded, terminator-checked name read the hero uses; a torn or unterminated name is skipped.
            var nameA = a.Slice(BlessClientProfile.Name, NameBytes);
            var nameB = b.Slice(BlessClientProfile.Name, NameBytes);
            if (!nameA.SequenceEqual(nameB) || nameB.IndexOf((byte)0) < 1) continue;
            string? name = BlessMemoryParser.AsciiName(nameB);
            if (name is null) continue;
            float deadA = BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(a, BlessClientProfile.Dead));
            float deadB = BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b, BlessClientProfile.Dead));
            if (!float.IsFinite(deadA) || !float.IsFinite(deadB) || deadA < 0 || deadB < 0 || (deadA == 0) != (deadB == 0)) continue;
            if (a[BlessClientProfile.Visible] != 1 || b[BlessClientProfile.Visible] != 1) continue;
            int x = BlessMemoryParser.Int32(b, BlessClientProfile.TileX), y = BlessMemoryParser.Int32(b, BlessClientProfile.TileY);
            bool positionVerified = x == BlessMemoryParser.Int32(a, BlessClientProfile.TileX) && y == BlessMemoryParser.Int32(a, BlessClientProfile.TileY);
            int? target = null;
            if (a.Slice(TargetSlotOffset, 2).SequenceEqual(b.Slice(TargetSlotOffset, 2)))
            {
                int value = BinaryPrimitives.ReadInt16LittleEndian(b.Slice(TargetSlotOffset, 2));
                if (value >= 0 && value < BlessClientProfile.CharacterCount) target = value;
            }
            int? classId = null;
            if (a[ClassByteOffset] == b[ClassByteOffset] && b[ClassByteOffset] <= 0x3f && (b[ClassByteOffset] & 7) <= 6) classId = b[ClassByteOffset] & 7;
            result.Add(new NearbyPlayer(slot, id, name, x, y, positionVerified, a[BlessClientProfile.Visible] == 1 && b[BlessClientProfile.Visible] == 1, deadB > 0, target, classId));
        }
        return result;
    }

    // Players whose target field points at the hero and who stand within a plausible attack range.
    // Several candidates, or a stale target field, mean this is a lead to check, not an answer.
    public static IReadOnlyList<AttackerCandidate> Candidates(IReadOnlyList<NearbyPlayer> players, int heroSlot, int heroX, int heroY)
    {
        var result = new List<AttackerCandidate>();
        if (heroSlot < 0 || heroX is < 0 or > 255 || heroY is < 0 or > 255) return result;
        foreach (var player in players)
        {
            if (!player.Visible || player.Dead || player.TargetSlot != heroSlot || !player.HasPosition) continue;
            double dx = player.X - heroX, dy = player.Y - heroY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance <= MaxCandidateTiles) result.Add(new AttackerCandidate(player.Slot, player.Name, Math.Round(distance, 1)));
        }
        return result.OrderBy(item => item.Distance).ThenBy(item => item.Slot).ToList();
    }

    // Read-only roster for the interface: visible, living players nearest first. Distance is a tile approximation.
    public static object[] Wire(IReadOnlyList<NearbyPlayer> players, int heroSlot, int heroX, int heroY, int limit = 40)
    {
        bool heroKnown = heroX is >= 0 and <= 255 && heroY is >= 0 and <= 255;
        return players.Where(player => player.Visible && !player.Dead)
            .Select(player => new { player, distance = heroKnown && player.HasPosition ? (double?)Math.Round(Math.Sqrt(Math.Pow(player.X - heroX, 2) + Math.Pow(player.Y - heroY, 2)), 1) : null })
            .OrderBy(item => item.distance ?? double.MaxValue).ThenBy(item => item.player.Slot)
            .Take(limit)
            .Select(item => (object)new
            {
                slot = item.player.Slot, name = item.player.Name, class_id = item.player.ClassId,
                x = item.player.HasPosition ? (int?)item.player.X : null, y = item.player.HasPosition ? (int?)item.player.Y : null,
                distance_tiles = item.distance, targeting_you = heroSlot >= 0 && item.player.TargetSlot == heroSlot
            }).ToArray();
    }

    // Short text for the death log (the interface accepts at most 100 characters).
    public static string? Describe(IReadOnlyList<AttackerCandidate>? candidates)
    {
        if (candidates is null || candidates.Count == 0) return null;
        if (candidates.Count == 1) return $"Candidate: {candidates[0].Name} · {candidates[0].Distance:0.#} tiles · targeting you (unverified)";
        return $"{candidates.Count} candidates: " + string.Join(", ", candidates.Take(3).Select(item => item.Name)) + " (unverified)";
    }
}
