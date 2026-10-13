using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace MuTimer;
public sealed record OpponentObservation(int Id,string? ReceivedName,int? X,int? Y,uint? Resource8c,uint? Resource90,int? ClassId=null,IReadOnlyList<object>? VisualEquipment=null)
{
    // These are the client's received fields, not recovered identities or fresh server telemetry.
    public object Wire(double? distance=null)=>new {id=Id,received_name=ReceivedName,name_is_unknown=ReceivedName?.Equals("Unknown",StringComparison.OrdinalIgnoreCase)==true,x=X,y=Y,distance_tiles=distance,class_id=ClassId,level=(int?)null,guild=(string?)null,current_target=(string?)null,equipment=VisualEquipment is null?null:(object)new{items=VisualEquipment,source="Received rendered gear · attributes unavailable"},equipment_verified=VisualEquipment is not null,gear_score=(double?)null,dps=(double?)null,total_damage=(double?)null,raw_8c=Resource8c,raw_90=Resource90};
    public static double? Distance(OpponentObservation player,WorldPoint? hero)=>hero is not null&&player.X.HasValue&&player.Y.HasValue?Math.Sqrt(Math.Pow(player.X.Value+.5-hero.X/100,2)+Math.Pow(player.Y.Value+.5-hero.Y/100,2)):null;
}
public static class OpponentParser
{
    private static IReadOnlyList<object> VisualGear(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,Func<int,string?> name)
    {
        var items=new List<object>();int[] offsets={0x1c4,0x1e4,0x124,0x144,0x164,0x184,0x1a4,0x204,0x224};
        for(int slot=0;slot<offsets.Length;slot++){int at=offsets[slot];if(!a.Slice(at,4).SequenceEqual(b.Slice(at,4)))continue;int model=BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(at,2)),type=model-0x63f;if(type is <0 or >8191||b[at+2]>15)continue;items.Add(new{slot,type,name=name(type),level=(int)b[at+2],excellent_flags=b[at+3]&63,ancient_version=(int?)null,visual_only=true,model_id=model});}
        return items;
    }
    public static IReadOnlyList<OpponentObservation> Read(ReadOnlySpan<byte> first,ReadOnlySpan<byte> second,int heroOffset,Func<int,string?>? itemName=null)
    {
        if(first.Length!=BlessClientProfile.TableSize||second.Length!=first.Length)throw new InvalidDataException("Incomplete opponent observation.");
        var found=new List<OpponentObservation>();
        for(int offset=0;offset<first.Length;offset+=BlessClientProfile.CharacterSize)
        {
            if(offset==heroOffset)continue;
            var a=first.Slice(offset,BlessClientProfile.CharacterSize);var b=second.Slice(offset,BlessClientProfile.CharacterSize);
            if(a[BlessClientProfile.Live]!=1||b[BlessClientProfile.Live]!=1||a[BlessClientProfile.Visible]!=1||b[BlessClientProfile.Visible]!=1||(a[BlessClientProfile.Kind] is not (1 or 128))||b[BlessClientProfile.Kind]!=a[BlessClientProfile.Kind]||!a.Slice(BlessClientProfile.Key,2).SequenceEqual(b.Slice(BlessClientProfile.Key,2)))continue;
            int key=BinaryPrimitives.ReadInt16LittleEndian(b.Slice(BlessClientProfile.Key,2));if(key<0)continue;
            string? name=null;var na=a.Slice(BlessClientProfile.Name,11);var nb=b.Slice(BlessClientProfile.Name,11);if(na.SequenceEqual(nb)&&nb.IndexOf((byte)0)>0)name=BlessMemoryParser.AsciiName(nb);
            if(b[BlessClientProfile.Kind]==128)name="Unknown";
            int x=BlessMemoryParser.Int32(b,BlessClientProfile.TileX),y=BlessMemoryParser.Int32(b,BlessClientProfile.TileY);bool position=x is >=0 and <=255&&y is >=0 and <=255&&x==BlessMemoryParser.Int32(a,BlessClientProfile.TileX)&&y==BlessMemoryParser.Int32(a,BlessClientProfile.TileY);
            uint? hp=a.Slice(0x8c,4).SequenceEqual(b.Slice(0x8c,4))?BlessMemoryParser.UInt32(b,0x8c):null;
            uint? mana=a.Slice(0x90,4).SequenceEqual(b.Slice(0x90,4))?BlessMemoryParser.UInt32(b,0x90):null;
            found.Add(new(key,name,position?x:null,position?y:null,hp,mana,RenderModelParser.Class(a,b),itemName is null?null:VisualGear(a,b,itemName)));
        }
        return found.Where(item=>found.Count(other=>other.Id==item.Id)==1).ToArray();
    }
}
