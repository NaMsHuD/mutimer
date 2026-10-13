using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MuTimer;

public sealed record WorldPoint(float X, float Y, float Z)
{
    public double HorizontalDistance(WorldPoint p)=>Math.Sqrt(Math.Pow(X-p.X,2)+Math.Pow(Y-p.Y,2));
    public double Distance(WorldPoint p) => Math.Sqrt(Math.Pow(X-p.X,2)+Math.Pow(Y-p.Y,2)+Math.Pow(Z-p.Z,2));
    public object TileWire() => new { x=X/100.0, y=Y/100.0 };
}
public sealed record GroundDrop(int Slot, int Type, int Level, string? Name, bool Visible, WorldPoint Position)
{
    public object Wire(WorldPoint? hero,IReadOnlySet<string>? filters=null) => new {selected=filters is not null&&ValuableItems.Match(Name,Level) is string filter&&filters.Contains(filter),id=Slot,type=Type,level=Level,name=Name,visible=Visible,position=Position.TileWire(),distance=hero is null?(double?)null:hero.Distance(Position)/100,filter=ValuableItems.Match(Name,Level)};
}
public sealed record PickupOptions(bool Armed, IReadOnlySet<string> Filters,int IntervalMs=800,int RetryMs=2000,double Radius=3,bool UseFilters=true)
{
    public bool SamePolicy(PickupOptions other)=>Armed==other.Armed&&IntervalMs==other.IntervalMs&&RetryMs==other.RetryMs&&Radius==other.Radius&&UseFilters==other.UseFilters&&Filters.SetEquals(other.Filters);
}
public sealed record PickupDecision(string Status, GroundDrop? Drop=null);
public sealed record PickupPulse(bool Sent,bool KeyObserved,bool RequestObserved);
public sealed record PickupCandidate(GroundDrop Drop,double? Distance,string Reason,bool Eligible)
{
    public object Wire()=>new {item=Drop.Wire(null),distance=Distance,reason=Reason,eligible=Eligible};
}
public sealed record PickupPlan(PickupDecision Decision,IReadOnlyList<PickupCandidate> Candidates)
{
    public object Wire()=>new {detected=Candidates.Count,eligible=Candidates.Count(c=>c.Eligible),selected=Decision.Drop?.Slot,candidates=Candidates.Take(200).Select(c=>c.Wire()).ToArray(),interaction="Windows Space · native first-slot selection"};
}

public static class ValuableItems
{
    private static string Normalize(string name) => Regex.Replace(name.ToLowerInvariant().Replace("'","").Replace("’",""),@"\s+"," ").Trim();
    public static readonly string[] Jewels={"Chaos","Bless","Soul","Life","Creation","Harmony","Guardian","Goldsmith","Ancient Harmony","Luck"};
    public static readonly IReadOnlySet<string> Ids = new HashSet<string>(Jewels.Select(name=>"jewel-"+name.ToLowerInvariant().Replace(' ','-')).Concat(new[]{"gemstone","satan","devil-eye-5","devil-eye-6","devil-key-5","devil-key-6","archangel-scroll-5","archangel-scroll-6","blood-bone-6","blood-bone-7","splinter-armor","blessing-guardian","claw-beast"}));
    public static string? Match(string? name,int level)
    {
        if(name is null||level is <0 or >15)return null;
        string n=Normalize(name);
        foreach(string jewel in Jewels) if(n=="jewel of "+jewel.ToLowerInvariant())return "jewel-"+jewel.ToLowerInvariant().Replace(' ','-');
        if(n=="gemstone")return "gemstone";
        if(n is "satan" or "imp")return "satan";
        if(n is "devils eye" or "devil eye" && level is 5 or 6)return "devil-eye-"+level;
        if(n is "devils key" or "devil key" && level is 5 or 6)return "devil-key-"+level;
        if(n is "scroll of archangel" or "scroll of the archangel" && level is 5 or 6)return "archangel-scroll-"+level;
        if(n is "blood bone" or "bloodbone" && level is 6 or 7)return "blood-bone-"+level;
        return n switch {"splinter of armor" or "splinter armor" or "spliner armor"=>"splinter-armor","bless of guardian" or "blessing of guardian"=>"blessing-guardian","claw of beast"=>"claw-beast",_=>null};
    }
    public static PickupDecision Decide(PickupOptions options,WorldPoint? hero,IReadOnlyList<GroundDrop> drops,bool foreground,bool stationary,bool builtinOff,bool chatFocused,bool busy,bool keyHeld)
    {
        // Kept as a compatibility entry point. The built-in toggle is not an
        // action gate: only an actual pending request prevents another pulse.
        return PickupController.Plan(options,hero,drops,foreground,stationary,chatFocused,busy,keyHeld).Decision;
    }
}
public static class PickupController
{
    public static PickupPlan Plan(PickupOptions options,WorldPoint? hero,IReadOnlyList<GroundDrop> drops,bool foreground,bool stationary,bool chatFocused,bool busy,bool keyHeld)
    {
        var candidates=drops.OrderBy(d=>d.Slot).Select(d=>{
            double? distance=hero?.Distance(d.Position)/100;
            string? filter=ValuableItems.Match(d.Name,d.Level);
            string reason=!d.Visible?"not-visible":distance is null?"hero-unreadable":!double.IsFinite(distance.Value)?"invalid-distance":distance>=3?"outside-native-range":distance>=Math.Clamp(options.Radius,.5,3)?"outside-radius":options.UseFilters&&d.Name is null?"name-unavailable":options.UseFilters&&(filter is null||!options.Filters.Contains(filter))?"filter-rejected":"eligible";
            return new PickupCandidate(d,distance,reason,reason=="eligible");
        }).ToArray();
        // Space scans by slot. Showing every candidate explains why a matching
        // later item cannot be safely selected through this ordinary hotkey.
        var first=candidates.FirstOrDefault(c=>c.Drop.Visible&&c.Distance is >=0 and <3);
        string status=!options.Armed?"off":!foreground?"background":hero is null?"hero-unreadable":!stationary?"moving":chatFocused||keyHeld?"user-input":busy?"waiting-server":first is null?"no-drop":first.Reason=="outside-radius"?"outside-radius":!first.Eligible?"blocked-item":"ready";
        return new(new(status,first?.Drop),candidates);
    }
}
public static class WorldParser
{
    // Exact uploaded build: 00533fd0 / 007d60c0 / 007c2940.
    public const uint Drops=0x085e1fd8, ItemNamesPointer=0x084b9954, Terrain=0x089b2490, UiRoot=0x00a71a68, PendingPickup=0x009e97f8, GameWindow=0x05ae31d8;
    public const int DropSize=0x2d0, DropCount=1000, DropTableSize=DropSize*DropCount, TerrainSize=256*256*2;
    public static bool SpaceMouseArea(ReadOnlySpan<byte> mouse)
    {
        if(mouse.Length!=8)return false;
        int x=BlessMemoryParser.Int32(mouse,0),y=BlessMemoryParser.Int32(mouse,4);
        return x>=0&&x<260&&y>=0&&y<429;
    }
    private static float F(ReadOnlySpan<byte> b,int at)=>BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,at));
    public static WorldPoint? Hero(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,int offset,bool requireStationary=true)
    {
        if(offset<0||offset+BlessClientProfile.CharacterSize>a.Length||b.Length!=a.Length)return null;
        a=a.Slice(offset,BlessClientProfile.CharacterSize);b=b.Slice(offset,BlessClientProfile.CharacterSize);
        if(a[BlessClientProfile.Live]!=1||b[BlessClientProfile.Live]!=1||F(a,0x34)!=0||F(b,0x34)!=0||!a.Slice(BlessClientProfile.Key,2).SequenceEqual(b.Slice(BlessClientProfile.Key,2))||!a.Slice(BlessClientProfile.Name,32).SequenceEqual(b.Slice(BlessClientProfile.Name,32))||(requireStationary&&(!a.Slice(BlessClientProfile.TileX,8).SequenceEqual(b.Slice(BlessClientProfile.TileX,8))||!a.Slice(0x40c,8).SequenceEqual(b.Slice(0x40c,8)))))return null;
        var point=Point(b,0x40c);int x=BlessMemoryParser.Int32(b,BlessClientProfile.TileX),y=BlessMemoryParser.Int32(b,BlessClientProfile.TileY);
        return point is not null&&x is >=0 and <=255&&y is >=0 and <=255&&Math.Abs(point.X-(x+0.5f)*100)<=100&&Math.Abs(point.Y-(y+0.5f)*100)<=100?point:null;
    }
    private static WorldPoint? Point(ReadOnlySpan<byte> b,int at)
    {
        float x=F(b,at),y=F(b,at+4),z=F(b,at+8);
        return float.IsFinite(x)&&float.IsFinite(y)&&float.IsFinite(z)&&x is >=0 and <25600&&y is >=0 and <25600&&z is >=-10000 and <=10000?new(x,y,z):null;
    }
    public static List<GroundDrop> Ground(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,Func<int,string?> name)
    {
        if(a.Length!=DropTableSize||a.Length!=b.Length)throw new InvalidDataException("Incomplete ground-item table.");
        var result=new List<GroundDrop>();
        for(int slot=0;slot<DropCount;slot++)
        {
            var x=a.Slice(slot*DropSize,DropSize);var y=b.Slice(slot*DropSize,DropSize);
            if(x[0x70]>1||y[0x70]>1||x[0x70]!=y[0x70])throw new InvalidDataException("Ground items changed during observation.");
            if(y[0x70]==0)continue;
            if(x[0x78]>1||y[0x78]>1||x[0x78]!=y[0x78]||!x.Slice(2,6).SequenceEqual(y.Slice(2,6))||!x.Slice(0x174,12).SequenceEqual(y.Slice(0x174,12)))throw new InvalidDataException("Ground-item identity or position changed.");
            var point=Point(y,0x174);if(point is null)throw new InvalidDataException("Ground-item coordinates are unreadable.");
            int type=BinaryPrimitives.ReadUInt16LittleEndian(y.Slice(2,2));
            // Zen uses the same DWORD for its amount, not a level.
            int level=type==0x1c0f?0:(BlessMemoryParser.Int32(y,4)>>3)&15;
            result.Add(new(slot,type,level,type==0x1c0f?"Zen":name(type),y[0x78]==1,point));
        }
        return result;
    }
    public static string? Name(int type,Func<uint,int,byte[]> read)
    {
        if(type is <0 or >8191)return null;
        uint root=BlessMemoryParser.UInt32(read(ItemNamesPointer,4),0);if(!BlessMapNames.ValidPointer(root))return null;
        uint address=checked(root+(uint)type*0x54);
        var a=read(address,30);var b=read(address,30);
        return a.AsSpan().SequenceEqual(b)&&root==BlessMemoryParser.UInt32(read(ItemNamesPointer,4),0)?BlessMemoryParser.AsciiName(b):null;
    }
    public static byte[]? TerrainFlags(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)
    {
        if(a.Length!=TerrainSize||a.Length!=b.Length||!a.SequenceEqual(b))return null;
        var flags=new byte[65536];
        for(int i=0;i<flags.Length;i++){ushort value=BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(i*2,2));if(value>127)return null;flags[i]=(byte)(value&13);}
        return flags;
    }
}
