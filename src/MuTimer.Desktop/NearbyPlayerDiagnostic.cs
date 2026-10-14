using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MuTimer;

public sealed record NearbyDiagnosticRow(string Alias,int Slot,double DistanceTiles,int? TargetWord,ushort? LevelWordUnverified,bool Dead,int? ClassFamily);

// Explicit opt-in, bounded local diagnostic. No names, object keys, packet bytes or
// process addresses are exported. The +0x7c and +0x7e words are hypotheses for
// REMOTE players; the file must never be used to confirm a killer or level.
public sealed class NearbyPlayerDiagnostic
{
    private readonly bool enabled;
    private readonly string folder;
    private string? path;
    private string? session;
    private long lastAt;
    private int count;
    public string? Path => path;

    public NearbyPlayerDiagnostic(bool enabled, string folder)
    { this.enabled=enabled;this.folder=folder; }

    public void Observe(string? identity, int map, int heroSlot, int heroX, int heroY,
        ObservedStats? stats, IReadOnlyList<NearbyPlayer> players, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, long at)
    {
        if(!enabled||identity is null||heroSlot is <0 or >=BlessClientProfile.CharacterCount||
           first.Length!=BlessClientProfile.TableSize||second.Length!=first.Length||count>=60||at-lastAt<1000)return;
        if(session!=identity){session=identity;count=0;lastAt=0;path=null;}
        if(count>=60)return;
        try
        {
            if(path is null){Directory.CreateDirectory(folder);path=System.IO.Path.Combine(folder,"nearby-"+DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss")+".jsonl");}
            int heroAt=heroSlot*BlessClientProfile.CharacterSize;
            int heroTargetAt=heroAt+NearbyPlayerParser.TargetSlotOffset;
            int? heroTarget=first.Slice(heroTargetAt,2).SequenceEqual(second.Slice(heroTargetAt,2))?
                System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(second.Slice(heroTargetAt,2)):null;
            var rows=new List<NearbyDiagnosticRow>();
            foreach(var p in players.Where(p=>p.Visible&&p.HasPosition).OrderBy(p=>Math.Pow(p.X-heroX,2)+Math.Pow(p.Y-heroY,2)).Take(8))
                rows.Add(new("P"+p.Slot,p.Slot,Math.Round(Math.Sqrt(Math.Pow(p.X-heroX,2)+Math.Pow(p.Y-heroY,2)),1),p.TargetSlot,CandidateLevel(first,second,p.Slot),p.Dead,p.ClassId));
            File.AppendAllText(path,JsonSerializer.Serialize(new {at_utc_ms=at,map,hero_slot=heroSlot,hero_target_word=heroTarget,
                hero_hp=stats?.Hp,hero_sd=stats?.Sd,players=rows})+Environment.NewLine);
            count++;lastAt=at;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){count=60;}
    }

    private static ushort? CandidateLevel(ReadOnlySpan<byte> first,ReadOnlySpan<byte> second,int slot)
    {
        int at=slot*BlessClientProfile.CharacterSize+0x7e;
        return first.Slice(at,2).SequenceEqual(second.Slice(at,2))?
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(second.Slice(at,2)):null;
    }
}
