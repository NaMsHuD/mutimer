using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuTimer;

public sealed record EquipmentOption(int Code,int Value);
public sealed record EquippedItem(int Slot,int Type,int Level,string? Name,int Durability,int Excellent,int AncientVersion,int AncientStatOption,bool Luck,bool Skill,bool TwoHand,
    int DamageMin,int DamageMax,int Defense,int MagicDefense,int Speed,int MagicPower,Dictionary<string,int> Requirements,int RequiredLevel,IReadOnlyList<EquipmentOption> Options,int HarmonyOption,int HarmonyLevel,bool Option380,IReadOnlyList<int> Sockets)
{
    public object Wire()=>new {slot=Slot,type=Type,level=Level,name=Name,durability=Durability,excellent_flags=Excellent,ancient_version=AncientVersion,ancient_stat_option=AncientStatOption,luck=Luck,skill=Skill,two_hand=TwoHand,
        damage_min=DamageMin,damage_max=DamageMax,defense=Defense,magic_defense=MagicDefense,speed=Speed,magic_power=MagicPower,requirements=Requirements,required_level=RequiredLevel,options=Options.Select(o=>new {code=o.Code,value=o.Value}),harmony_option=HarmonyOption,harmony_level=HarmonyLevel,option_380=Option380,sockets=Sockets};
}
public sealed record AncientSet(int Id,string Name,int EquippedPieces,int FullAt);
public sealed record EquipmentSnapshot(IReadOnlyList<EquippedItem> Items,Dictionary<string,int> AddedStats,IReadOnlyList<AncientSet> Sets,IReadOnlyList<EquipmentOption> AncientOptions,bool AncientReadable,uint AvailablePoints,int AttackSpeed,int MagicSpeed)
{
    public object Wire()=>new {items=Items.Select(i=>i.Wire()),added_stats=AddedStats,ancient_sets=Sets.Select(s=>new {id=s.Id,name=s.Name,equipped_pieces=s.EquippedPieces,full_at=s.FullAt}),ancient_options=AncientOptions.Select(o=>new {code=o.Code,value=o.Value}),ancient_readable=AncientReadable,complete_combat_options=false,available_points=AvailablePoints,attack_speed=AttackSpeed,magic_speed=MagicSpeed};
}
public static class EquipmentParser
{
    // Exact 0042a530 / 0075edc0: CHARACTER_MACHINE equipment at +1118h,
    // 12 packed 65h-byte records. Ancients: 0042de90 / 0042d210 / 0042ab90.
    public static uint MachinePointer=>BlessClientProfile.Current.MachinePointer;
    public static uint AncientPointer=>BlessClientProfile.Current.AncientPointer;
    public const int ItemSize=0x65,Count=12,ItemsOffset=0x1118,AncientSize=0x9cd4;
    public static readonly string[] StatKeys={"strength","agility","vitality","energy","command"};
    public static IReadOnlyList<EquippedItem> Items(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,Func<int,string?> name)
    {
        if(a.Length!=Count*ItemSize||a.Length!=b.Length)throw new InvalidDataException("Equipment table is incomplete.");
        var items=new List<EquippedItem>();
        for(int slot=0;slot<Count;slot++){
            var x=a.Slice(slot*ItemSize,ItemSize);var y=b.Slice(slot*ItemSize,ItemSize);
            if(!x[..2].SequenceEqual(y[..2]))throw new InvalidDataException("Equipment identity changed.");int type=BinaryPrimitives.ReadInt16LittleEndian(y);
            if(type==-1)continue;
            if(type is <0 or >8191||!x[..0x5b].SequenceEqual(y[..0x5b])||y[8]>1||y[0x25]>8||y[0x4f]>5||y[0x49]>1)throw new InvalidDataException("Equipment options changed or are invalid.");
            int encoded=BlessMemoryParser.Int32(y,2);if(encoded is <0 or >255)throw new InvalidDataException("Equipment level is invalid.");
            var req=new Dictionary<string,int>();int[] offsets={0x19,0x1b,0x1f,0x1d,0x21};for(int k=0;k<5;k++)req[StatKeys[k]]=W(y,offsets[k]);
            var options=new List<EquipmentOption>();for(int k=0;k<y[0x25];k++)options.Add(new(y[0x26+k],W(y,0x2e+2*k)));
            items.Add(new(slot,type,encoded>>3&15,name(type),y[0x16],y[0x17]&63,y[0x18]&3,y[0x18]>>2&3,(encoded&4)!=0,(encoded&128)!=0,y[8]!=0,W(y,9),W(y,11),W(y,14),W(y,16),y[0x13],y[0x12],req,W(y,0x23),options,W(y,0x45),W(y,0x47),y[0x49]!=0,y.Slice(0x4a,y[0x4f]).ToArray().Select(v=>(int)v).ToArray()));
        }
        return items;
    }
    public static Dictionary<string,int> AddedStats(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)
    {
        if(a.Length!=14||!a.SequenceEqual(b))throw new InvalidDataException("Added stats changed.");int[] offsets={0,2,4,6,12};var result=new Dictionary<string,int>();for(int k=0;k<5;k++)result[StatKeys[k]]=W(b,offsets[k]);return result;
    }
    public static (IReadOnlyList<AncientSet> Sets,IReadOnlyList<EquipmentOption> Options) Ancients(IReadOnlyList<EquippedItem> items,ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)
    {
        if(a.Length!=AncientSize||a.Length!=b.Length||!a[..0x9b44].SequenceEqual(b[..0x9b44])||!a.Slice(0x9be0,0x34).SequenceEqual(b.Slice(0x9be0,0x34))||!a.Slice(0x9c24,0x80).SequenceEqual(b.Slice(0x9c24,0x80)))throw new InvalidDataException("Ancient tables changed or are incomplete.");
        if(BlessMemoryParser.UInt32(b,0)!=BlessClientProfile.Current.AncientVtable)throw new InvalidDataException("Unsupported ancient table.");
        int count=b[0x9be0]+b[0x9be1];if(count>16)throw new InvalidDataException("Ancient option count is invalid.");
        var options=new List<EquipmentOption>();for(int k=0;k<count;k++){int code=b[0x9be4+3*k],value=BlessMemoryParser.Int32(b,0x9c24+8*k);if(value is <0 or >1000000)throw new InvalidDataException("Ancient option value is invalid.");options.Add(new(code,value));}
        var groups=new Dictionary<int,List<EquippedItem>>();foreach(var item in items.Where(i=>i.Durability>0&&i.Slot is not (7 or 8)&&i.AncientVersion is 1 or 2)){
            int id=b[4+item.Type*4+item.AncientVersion-1];if(id is 0 or 255)continue;if(id>63)throw new InvalidDataException("Ancient set index is invalid.");
            if(!groups.TryGetValue(id,out var pieces))groups[id]=pieces=new();
            if(item.Slot is 1 or 11&&pieces.Any(i=>i.Slot==item.Slot-1&&i.Type==item.Type&&i.AncientVersion==item.AncientVersion))continue;
            pieces.Add(item);
        }
        var sets=new List<AncientSet>();foreach(var g in groups){int at=0x8004+g.Key*0x6d;string? label=BlessMemoryParser.AsciiName(b.Slice(at,64));int fullAt=b[at+0x5c]-1;if(label is null||fullAt is <2 or >12)throw new InvalidDataException("Ancient set definition is invalid.");sets.Add(new(g.Key,label,g.Value.Count,fullAt));}
        return (sets,options);
    }
    public static EquipmentSnapshot Read(Func<uint,int,byte[]> read,uint attributes)
    {
        uint machine=BlessMemoryParser.UInt32(read(MachinePointer,4),0);if(!BlessMapNames.ValidPointer(machine))throw new InvalidDataException("Equipment is unavailable.");
        var ia=read(machine+ItemsOffset,Count*ItemSize);var ib=read(machine+ItemsOffset,Count*ItemSize);var items=Items(ia,ib,type=>WorldParser.Name(type,read));
        var pa=read(attributes+0x9c,4);var pb=read(attributes+0x9c,4);if(!pa.AsSpan().SequenceEqual(pb))throw new InvalidDataException("Unallocated points changed.");uint available=BlessMemoryParser.UInt32(pb,0);
        var sa=read(attributes+0x78,14);var sb=read(attributes+0x78,14);if(!sa.AsSpan().SequenceEqual(sb))throw new InvalidDataException("Speed counters changed.");
        var aa=read(attributes+0x44,14);var ab=read(attributes+0x44,14);var added=AddedStats(aa,ab);
        IReadOnlyList<AncientSet> sets=Array.Empty<AncientSet>();IReadOnlyList<EquipmentOption> options=Array.Empty<EquipmentOption>();bool ancientReadable=false;
        try{uint root=BlessMemoryParser.UInt32(read(AncientPointer,4),0);if(BlessMapNames.ValidPointer(root)){(sets,options)=Ancients(items,read(root,AncientSize),read(root,AncientSize));ancientReadable=root==BlessMemoryParser.UInt32(read(AncientPointer,4),0);}}catch(Exception e)when(e is InvalidDataException or System.ComponentModel.Win32Exception){}
        _=Items(ib,read(machine+ItemsOffset,Count*ItemSize),type=>items.FirstOrDefault(i=>i.Type==type)?.Name);_=AddedStats(ab,read(attributes+0x44,14));
        if(!pb.AsSpan().SequenceEqual(read(attributes+0x9c,4))||!sb.AsSpan().SequenceEqual(read(attributes+0x78,14)))throw new InvalidDataException("Equipment/stat sample changed.");
        if(machine!=BlessMemoryParser.UInt32(read(MachinePointer,4),0)||attributes!=BlessMemoryParser.UInt32(read(ClientExtraParser.AttributesPointer,4),0))throw new InvalidDataException("Character equipment context changed.");
        return new(items,added,ancientReadable?sets:Array.Empty<AncientSet>(),ancientReadable?options:Array.Empty<EquipmentOption>(),ancientReadable,available,W(sb,0),W(sb,12));
    }
    private static int W(ReadOnlySpan<byte> b,int at)=>BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(at,2));
}
