using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuTimer;
public static class ActiveBuffParser
{
    // 00430b77 / 0042fb90: CHARACTER +4f4h owns a std::set<int>.
    // Head pointer +4f8h, count +4fch. 008291f0 maps these IDs to tooltip slots.
    public static readonly IReadOnlyDictionary<string,int> SourceIds=new Dictionary<string,int>{{"power",129},{"buff130",130},{"set",131},{"guild",132},{"creep",133},{"twohand",62},{"siege",14}};
    public static IReadOnlySet<int> Read(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,int heroOffset,Func<uint,int,byte[]> read)
    {
        int at=heroOffset+0x4f8;if(heroOffset<0||a.Length!=b.Length||at+8>a.Length||!a.Slice(at,8).SequenceEqual(b.Slice(at,8)))throw new InvalidDataException("Active buff context changed.");
        uint head=BlessMemoryParser.UInt32(b,at);int count=BlessMemoryParser.Int32(b,at+4);if(!BlessMapNames.ValidPointer(head)||count is <0 or >256)throw new InvalidDataException("Active buff collection is unavailable.");
        HashSet<int> Snapshot(){var header=read(head,20);uint root=BlessMemoryParser.UInt32(header,4);var pending=new Stack<uint>();var seen=new HashSet<uint>();var ids=new HashSet<int>();pending.Push(root);
            while(pending.Count>0){uint node=pending.Pop();if(node==head)continue;if(!BlessMapNames.ValidPointer(node)||!seen.Add(node)||seen.Count>256)throw new InvalidDataException("Invalid active buff tree.");var bytes=read(node,20);int id=BlessMemoryParser.Int32(bytes,0x10);if(bytes[0xd]!=0||id is <1 or >512||!ids.Add(id))throw new InvalidDataException("Invalid active buff ID.");pending.Push(BlessMemoryParser.UInt32(bytes,0));pending.Push(BlessMemoryParser.UInt32(bytes,8));}
            if(ids.Count!=count||!header.AsSpan().SequenceEqual(read(head,20)))throw new InvalidDataException("Active buffs changed during observation.");return ids;}
        var first=Snapshot();var second=Snapshot();if(!first.SetEquals(second))throw new InvalidDataException("Active buff membership changed.");return second;
    }
}
