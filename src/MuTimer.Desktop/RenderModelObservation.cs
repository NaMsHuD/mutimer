using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace MuTimer;
public sealed record RenderPart(int slot,int model_id,string model_name,int meshes,int bones,int actions,int level,int excellent_flags);
public sealed record CharacterRender(int model_id,int action,double frame,int raw_class,RenderPart[] parts)
{
    public object Wire()=>new{model_id,action,frame,raw_class,parts};
}
public static class RenderModelParser
{
    public static uint ModelsPointer=>BlessClientProfile.Current.ModelsPointer;
    private static readonly int[] Offsets={0x1c4,0x1e4,0x124,0x144,0x164,0x184,0x1a4,0x204};
    public static int? Class(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)=>a.Length==BlessClientProfile.CharacterSize&&b.Length==a.Length&&a[0x17]==b[0x17]&&b[0x17]<=0x3f&&(b[0x17]&7)<=6?b[0x17]&7:null;
    public static CharacterRender? Read(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,Func<uint,int,byte[]> read)
    {
        if(Class(a,b) is null||a[BlessClientProfile.Live]!=1||b[BlessClientProfile.Live]!=1||!a.Slice(BlessClientProfile.Key,2).SequenceEqual(b.Slice(BlessClientProfile.Key,2))||!a.Slice(0x338,4).SequenceEqual(b.Slice(0x338,4)))return null;
        int body=BlessMemoryParser.Int32(b,0x338);if(body!=0x637)return null;
        uint root=BlessMemoryParser.UInt32(read(ModelsPointer,4),0);if(!BlessMapNames.ValidPointer(root))return null;
        var parts=new List<RenderPart>();for(int slot=0;slot<Offsets.Length;slot++){
            int offset=Offsets[slot];if(!a.Slice(offset,4).SequenceEqual(b.Slice(offset,4)))return null;int id=System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(offset,2));if(id==65535)continue;if(id>10500)throw new InvalidDataException("Unsupported rendered model index.");
            uint address=checked(root+(uint)id*0x11c);var first=read(address,40);var second=read(address,40);if(!first.AsSpan().SequenceEqual(second))return null;string? name=BlessMemoryParser.AsciiName(second.AsSpan(0,32));int bones=System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(second.AsSpan(0x22)),meshes=System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(second.AsSpan(0x24)),actions=System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(second.AsSpan(0x26));if(name is null||bones is <1 or >200||meshes is <0 or >50||actions is <1 or >400)continue;
            parts.Add(new(slot,id,name,meshes,bones,actions,b[offset+2]&15,b[offset+3]&63));
        }
        if(root!=BlessMemoryParser.UInt32(read(ModelsPointer,4),0))return null;
        double frame=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,0x398));return double.IsFinite(frame)&&frame is >=0 and <=500&&a[0x316]==b[0x316]?new(body,b[0x316],frame,b[0x17],parts.ToArray()):null;
    }
}
// The client proves self-death only. No PvP cause is inferred from proximity.
public sealed class HeroDeathObserver
{
    private string? context;private bool? alive;
    public bool Observe(string? session,ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)
    {
        if(session is null||a.Length!=BlessClientProfile.CharacterSize||b.Length!=a.Length||a[BlessClientProfile.Live]!=1||b[BlessClientProfile.Live]!=1||!a.Slice(0x34,4).SequenceEqual(b.Slice(0x34,4))){context=null;alive=null;return false;}
        float death=BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(b,0x34));if(!float.IsFinite(death)||death<0){context=null;alive=null;return false;}bool current=death==0;if(context!=session){context=session;alive=current;return false;}bool transitioned=alive==true&&!current;alive=current;return transitioned;
    }
}
