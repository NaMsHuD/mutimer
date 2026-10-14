using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuTimer;

public sealed record ObservedStats(int Strength, int Agility, int Vitality, int Energy, int Command, uint MaxHp, uint MaxMana, uint MaxAg, uint? Hp = null, uint? Sd = null, uint? MaxSd = null);
public sealed record CombatTarget(int Id, int Type, string Name, float X, float Y);
public sealed record DamagePoint(int Slot, uint Value, float X, float Y, float Z, float R, float G, float B, float Scale, float Gravity);
public sealed record TargetHit(uint Damage, string Kind, bool DoubleVisual, bool Compact, int TargetId = -1, int TargetType = -1, string TargetName = "");

public static class CombatParser
{
    public static uint PointsAddress=>BlessClientProfile.Current.DamagePoints;
    public const int PointCount = 100, PointStride = 0x84, PointsSize = PointCount * PointStride;
    private static float F(ReadOnlySpan<byte> data, int offset) => BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(data, offset));
    public static ObservedStats? Stats(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        // Attribute slice starts at +1c. No account name or inventory bytes are read.
        if (a.Length != 64 || b.Length != a.Length) return null;
        foreach (var field in new[] { (0,10), (16,4), (24,4), (60,4) }) if (!a.Slice(field.Item1,field.Item2).SequenceEqual(b.Slice(field.Item1,field.Item2))) return null;
        for(int at=0;at<8;at+=2)if(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(at,2))==0)return null;
        if(BlessMemoryParser.UInt32(b,16)==0||BlessMemoryParser.UInt32(b,24)==0)return null;
        uint hp=BlessMemoryParser.UInt32(b,12),sd=BlessMemoryParser.UInt32(b,28),maxSd=BlessMemoryParser.UInt32(b,32);
        return new(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b), System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b[2..]),
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b[4..]), System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b[6..]), System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b[8..]),
            BlessMemoryParser.UInt32(b,16), BlessMemoryParser.UInt32(b,24), BlessMemoryParser.UInt32(b,60),
            a.Slice(12,4).SequenceEqual(b.Slice(12,4))&&hp<=BlessMemoryParser.UInt32(b,16)?hp:null,
            a.Slice(28,8).SequenceEqual(b.Slice(28,8))&&sd<=maxSd?sd:null,
            a.Slice(28,8).SequenceEqual(b.Slice(28,8))&&maxSd<100000000?maxSd:null);
    }
    public static List<CombatTarget> Targets(IReadOnlyList<MonsterObservation> monsters, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        var result = new List<CombatTarget>();
        foreach (var monster in monsters.Where(item=>item.Alive&&item.Visible))
        {
            int offset=monster.Slot*BlessClientProfile.CharacterSize+0x40c;
            float x=F(second,offset),y=F(second,offset+4);
            if (!float.IsFinite(x)||!float.IsFinite(y)||x is < 0 or > 30000||y is < 0 or > 30000||Math.Abs(x-F(first,offset))>100||Math.Abs(y-F(first,offset+4))>100) continue;
            result.Add(new(monster.Slot,monster.Type,monster.Name,x,y));
        }
        return result;
    }
    public static CombatTarget? CurrentTarget(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int heroOffset, IReadOnlyList<MonsterObservation> monsters, IReadOnlyList<CombatTarget> targets)
    {
        // Exact 00652640 stores the resolved victim table slot at Hero + 7ch.
        int at = heroOffset + 0x7c;
        if(heroOffset<0||at+2>first.Length||first.Length!=second.Length||!first.Slice(at,2).SequenceEqual(second.Slice(at,2)))return null;
        int slot=System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(second.Slice(at,2));
        if(slot<0||slot>=BlessClientProfile.CharacterCount)return null;
        var monster=monsters.FirstOrDefault(item=>item.Slot==slot&&item.Alive&&item.Visible);
        return monster is null?null:targets.FirstOrDefault(item=>item.Id==monster.Slot&&item.Type==monster.Type);
    }
    public static List<DamagePoint> Points(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        if(first.Length!=PointsSize||second.Length!=PointsSize)throw new InvalidDataException("Incomplete damage point table.");
        var result=new List<DamagePoint>();
        for(int slot=0;slot<PointCount;slot++)
        {
            var a=first.Slice(slot*PointStride,PointStride);var b=second.Slice(slot*PointStride,PointStride);
            if(a[0]!=1||b[0]!=1||!a.Slice(4,4).SequenceEqual(b.Slice(4,4))||!a.Slice(0x14,8).SequenceEqual(b.Slice(0x14,8))||!a.Slice(0x20,12).SequenceEqual(b.Slice(0x20,12)))continue;
            uint value=BlessMemoryParser.UInt32(b,4);float x=F(b,0x14),y=F(b,0x18),z=F(b,0x1c),r=F(b,0x20),g=F(b,0x24),blue=F(b,0x28),scale=F(b,0x10),gravity=F(b,0x54);
            if(value is 0 or >= 0x80000000||new[]{x,y,z,r,g,blue,scale,gravity}.Any(item=>!float.IsFinite(item))||x is <0 or >30000||y is <0 or >30000||Math.Abs(z)>20000||r is < -0.5f or >1.01f||g is < -0.5f or >1.01f||blue is < -0.5f or >1.01f||gravity is <=0 or >10.01f||scale is <0 or >100.01f)continue;
            result.Add(new(slot,value,x,y,z,r,g,blue,scale,gravity));
        }
        return result;
    }
    public static string? Kind(DamagePoint point)
    {
        // Recovered packet category palette. Cyan is "perfect"; ignore-defense attribution is not proven.
        (string,float,float,float)[] palette={ ("normal",1,.6f,0),("perfect",0,1,1),("excellent",0,1,.6f),("critical",0,.6f,1),("reflect",1,0,1),("poison",0,1,0),("dot",.7f,.4f,1) };
        return palette.FirstOrDefault(item=>Close(point.R,item.Item2)&&Close(point.G,item.Item3)&&Close(point.B,item.Item4)).Item1;
    }
    public static bool Close(float a,float b)=>Math.Abs(a-b)<0.015f;
}

public sealed class CombatPointTracker
{
    private Dictionary<int,DamagePoint> previous=new();private string? context;private long lastTick;private Dictionary<int,CombatTarget> previousTargets=new();
    public IReadOnlyList<TargetHit> Observe(string? identity, CombatTarget? target, IReadOnlyList<DamagePoint> points, long tick)
    {
        string? next=target is null||identity is null?null:$"{identity}:{target.Id}:{target.Type}";
        return ObserveCore(next,target is null ? Array.Empty<CombatTarget>() : new[] { target },points,tick);
    }
    public IReadOnlyList<TargetHit> ObserveAll(string? identity, IReadOnlyList<CombatTarget> targets, IReadOnlyList<DamagePoint> points, long tick)
        => ObserveCore(identity is null ? null : identity + ":visible",targets,points,tick);
    private IReadOnlyList<TargetHit> ObserveCore(string? next, IReadOnlyList<CombatTarget> targets, IReadOnlyList<DamagePoint> points, long tick)
    {
        bool prime=next is null||next!=context||lastTick==0||tick-lastTick>1000||tick<=lastTick;
        var fresh=new List<DamagePoint>();
        var owners = new Dictionary<int, CombatTarget>();
        var candidates=targets.ToDictionary(target=>target.Id);
        if(!prime)foreach(var old in previousTargets.Values)if(!candidates.ContainsKey(old.Id))candidates[old.Id]=old;
        if(!prime)foreach(var p in points)
        {
            bool born=!previous.TryGetValue(p.Slot,out var before)||p.Gravity>before.Gravity+0.5f;
            // Follow a stable identity over the previous polling interval, including a final hit
            // whose victim has just disappeared. Never widen matching across gaps or contexts.
            var matches=candidates.Values.Where(target=>Near(p,target,previousTargets.TryGetValue(target.Id,out var beforeTarget)&&beforeTarget.Type==target.Type&&beforeTarget.Name==target.Name?beforeTarget:null)).Take(2).ToArray();
            if(born&&matches.Length==1){fresh.Add(p);owners[p.Slot]=matches[0];}
        }
        var result=new List<TargetHit>();var used=new HashSet<int>();
        foreach(var p in fresh.OrderBy(item=>item.Slot))
        {
            if(used.Contains(p.Slot))continue;
            string? kind=CombatParser.Kind(p);if(kind is null)continue; // excludes SD, incoming-red, healing and shadow copies.
            bool stacked=false;
            bool compact=p.Scale+(10-p.Gravity)*(5/.3f)>80;
            {
                var dark=fresh.FirstOrDefault(a=>!used.Contains(a.Slot)&&a.Slot<p.Slot&&a.Value==p.Value&&Math.Abs(a.X-p.X)<.1&&Math.Abs(a.Y-p.Y)<.1&&Math.Abs(a.Z-p.Z)<1&&CombatParser.Close(a.R,p.R-.4f)&&CombatParser.Close(a.G,p.G-.4f)&&CombatParser.Close(a.B,p.B-.4f));
                var middle=fresh.FirstOrDefault(a=>!used.Contains(a.Slot)&&a.Slot<p.Slot&&a.Value==p.Value&&Math.Abs(a.X-p.X)<.1&&Math.Abs(a.Y-p.Y)<.1&&Math.Abs(a.Z-p.Z-10)<1&&CombatParser.Close(a.R,p.R-.2f)&&CombatParser.Close(a.G,p.G-.2f)&&CombatParser.Close(a.B,p.B-.2f));
                stacked=dark is not null&&middle is not null;
                if(stacked){compact=false;used.Add(dark!.Slot);used.Add(middle!.Slot);}
            }
            used.Add(p.Slot);var owner=owners[p.Slot]; result.Add(new(p.Value,kind,stacked,compact,owner.Id,owner.Type,owner.Name));
        }
        // Keep every live point as a baseline, even if it isn't on the selected target.
        previous=points.ToDictionary(point=>point.Slot);previousTargets=targets.ToDictionary(target=>target.Id);context=next;lastTick=tick;return result;
    }
    private static bool Near(DamagePoint point, CombatTarget target, CombatTarget? before)
    {
        if(before is null)return Math.Abs(point.X-target.X)<=3&&Math.Abs(point.Y-target.Y)<=3;
        float dx=target.X-before.X,dy=target.Y-before.Y,length=dx*dx+dy*dy;
        // Implausible teleports are not treated as a swept damage region.
        if(length>10000)return Math.Abs(point.X-target.X)<=3&&Math.Abs(point.Y-target.Y)<=3;
        float t=length<=0?0:Math.Clamp(((point.X-before.X)*dx+(point.Y-before.Y)*dy)/length,0,1);
        return Math.Abs(point.X-(before.X+t*dx))<=3&&Math.Abs(point.Y-(before.Y+t*dy))<=3;
    }

}

public static class CombatFastSampler
{
    // Refresh only the slots seen in the last full 100 ms scan. Identity and
    // position must survive two reads; a recycled slot is not a target.
    public static List<CombatTarget> Refresh(uint table,IReadOnlyList<MonsterObservation> monsters,
        IReadOnlyList<CombatTarget> targets,Func<uint,int,byte[]> read)
    {
        var result=new List<CombatTarget>();
        var identities=monsters.Where(m=>m.Alive&&m.Visible).ToDictionary(m=>m.Slot);
        foreach(var target in targets)
        {
            if(!identities.TryGetValue(target.Id,out var monster))continue;
            uint address=checked(table+(uint)(target.Id*BlessClientProfile.CharacterSize));
            var a=read(address,BlessClientProfile.CharacterSize);var b=read(address,BlessClientProfile.CharacterSize);
            if(a.Length!=BlessClientProfile.CharacterSize||b.Length!=a.Length||a[BlessClientProfile.Live]!=1||b[BlessClientProfile.Live]!=1||
               a[BlessClientProfile.Kind]!=2||b[BlessClientProfile.Kind]!=2||a[BlessClientProfile.Visible]!=1||b[BlessClientProfile.Visible]!=1||
               !a.AsSpan(BlessClientProfile.Key,2).SequenceEqual(b.AsSpan(BlessClientProfile.Key,2))||
               System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(BlessClientProfile.Key,2))!=monster.Id||
               !a.AsSpan(BlessClientProfile.MonsterType,2).SequenceEqual(b.AsSpan(BlessClientProfile.MonsterType,2))||
               System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(BlessClientProfile.MonsterType,2))!=monster.Type||
               !a.AsSpan(BlessClientProfile.Name,BlessClientProfile.NameSize).SequenceEqual(b.AsSpan(BlessClientProfile.Name,BlessClientProfile.NameSize))||
               BlessMemoryParser.AsciiName(b.AsSpan(BlessClientProfile.Name,BlessClientProfile.NameSize))!=monster.Name)continue;
            float deadA=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(a,BlessClientProfile.Dead));
            float deadB=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,BlessClientProfile.Dead));
            if(deadA!=0||deadB!=0)continue;
            int at=0x40c;
            if(!a.AsSpan(at,8).SequenceEqual(b.AsSpan(at,8)))continue;
            float x=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,at));
            float y=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,at+4));
            if(!float.IsFinite(x)||!float.IsFinite(y)||x is <0 or >30000||y is <0 or >30000)continue;
            result.Add(target with {X=x,Y=y});
        }
        return result;
    }
}
