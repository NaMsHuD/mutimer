using System;

namespace MuTimer;

public sealed record WorldPoint(float X, float Y, float Z)
{
}
public static class WorldParser
{
    public const uint ItemNamesPointer=0x084b9954;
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
    public static string? Name(int type,Func<uint,int,byte[]> read)
    {
        if(type is <0 or >8191)return null;
        uint root=BlessMemoryParser.UInt32(read(ItemNamesPointer,4),0);if(!BlessMapNames.ValidPointer(root))return null;
        uint address=checked(root+(uint)type*0x54);
        var a=read(address,30);var b=read(address,30);
        return a.AsSpan().SequenceEqual(b)&&root==BlessMemoryParser.UInt32(read(ItemNamesPointer,4),0)?BlessMemoryParser.AsciiName(b):null;
    }
}
