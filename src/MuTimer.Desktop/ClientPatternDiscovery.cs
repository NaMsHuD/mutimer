using System;
using System.Buffers.Binary;

namespace MuTimer;

// Discovery only. A matching instruction shape does not make an unknown .text
// section compatible: ClientCompatibility.Check must still reject that build.
public sealed record ClientPatternDiscovery(uint DeathHandlerCode, uint CharactersPointerCandidate, uint HeroPointerCandidate);

public static class ClientCodePatterns
{
    private static readonly byte[] Prefix=Convert.FromHexString("0fb64b030fb64304c1e10803c851e8");
    private static readonly byte[] Middle=Convert.FromHexString("69f870050000b800010000033d");
    private static readonly byte[] Suffix=Convert.FromHexString("c747340000803f");

    public static ClientPatternDiscovery? Discover(ReadOnlySpan<byte> text,uint sectionAddress)
    {
        int found=-1;
        for(int i=0;i<=text.Length-43;i++)
        {
            if(!text.Slice(i,Prefix.Length).SequenceEqual(Prefix)||
               !text.Slice(i+19,Middle.Length).SequenceEqual(Middle)||
               !text.Slice(i+36,Suffix.Length).SequenceEqual(Suffix))continue;
            if(found>=0)return null; // Ambiguous code is never accepted.
            found=i;
        }
        if(found<0)return null;
        uint table=BinaryPrimitives.ReadUInt32LittleEndian(text.Slice(found+32,4));
        if(table<0x10000||table>0x7ffefffb||sectionAddress>uint.MaxValue-(uint)found)return null;
        return new(sectionAddress+(uint)found,table,table+4);
    }
}
