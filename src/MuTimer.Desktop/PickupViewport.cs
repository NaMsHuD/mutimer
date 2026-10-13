using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MuTimer;

public sealed record PickupViewport(int Width,int X,int Y,bool Verified,string? Error=null)
{
    public bool AllowsSpace=>X>=0&&X<Width&&Y>=0&&Y<429;
    public static int WidthFor(IReadOnlySet<int> visible)
    {
        bool V(int id)=>visible.Contains(id);
        if(V(13)&&new[]{16,12,8,9,7,14,15,61}.Any(V)||V(16)&&new[]{4,69,11}.Any(V)||V(27))return 260;
        return new[]{13,16,3,21,6,22,23,24,4,18,10,5,25,26,19,20,59,60,63,73,68,69,70,66,75,74}.Any(V)?450:640;
    }
    public static PickupViewport Read(Func<uint,int,byte[]> read)
    {
        var mouse=read(0x08b1eaf0,8);int x=BlessMemoryParser.Int32(mouse,0),y=BlessMemoryParser.Int32(mouse,4);
        try {
            // Exact 00593d10 -> 00544a30 map lookup; CNewUIObj IsVisible at
            // vtable +18h is 004ba940: mov al,[ecx+8]; ret.
            if(!read(0x004ba940,4).AsSpan().SequenceEqual(new byte[]{0x8a,0x41,8,0xc3}))throw new InvalidDataException();
            uint manager=U(read(WorldParser.UiRoot,4),0);if(!BlessMapNames.ValidPointer(manager))throw new InvalidDataException("UI manager pointer is unreadable.");
            uint head=U(read(manager+0xc,4),0);if(!BlessMapNames.ValidPointer(head))throw new InvalidDataException();
            uint root=U(read(head,12),4);var pending=new Stack<uint>();pending.Push(root);var seen=new HashSet<uint>();var visible=new HashSet<int>();
            while(pending.Count>0){uint node=pending.Pop();if(node==head)continue;if(!BlessMapNames.ValidPointer(node)||!seen.Add(node)||seen.Count>256)throw new InvalidDataException();
                var b=read(node,24);if(b[0xd]!=0)throw new InvalidDataException();int id=BlessMemoryParser.Int32(b,0x10);uint item=U(b,0x14);
                if(item!=0&&new[]{13,16,12,8,9,7,14,15,61,4,69,11,27,3,21,6,22,23,24,18,10,5,25,26,19,20,59,60,63,73,68,70,66,75,74}.Contains(id)){if(!BlessMapNames.ValidPointer(item))throw new InvalidDataException();uint vt=U(read(item,4),0);if(!BlessMapNames.ValidPointer(vt))throw new InvalidDataException($"UI {id}: invalid vtable.");uint getter=U(read(vt+0x18,4),0);if(!BlessMapNames.ValidPointer(getter))throw new InvalidDataException($"UI {id}: invalid visibility getter.");var code=read(getter,8);int displacement;if(code[0]==0x8a&&code[1]==0x41&&code[3]==0xc3)displacement=(sbyte)code[2];else if(code[0]==0x8a&&code[1]==0x81&&code[6]==0xc3)displacement=BlessMemoryParser.Int32(code,2);else throw new InvalidDataException($"UI {id}: unsupported visibility getter 0x{getter:X8}.");if(displacement is <0 or >4096)throw new InvalidDataException($"UI {id}: unsupported visibility field.");byte flag=read(item+(uint)displacement,1)[0];if(flag>1)throw new InvalidDataException();if(flag==1)visible.Add(id);}
                pending.Push(U(b,0));pending.Push(U(b,8));
            }
            if(manager!=U(read(WorldParser.UiRoot,4),0)||head!=U(read(manager+0xc,4),0))throw new InvalidDataException();
            return new(WidthFor(visible),x,y,true);
        }catch(Exception e)when(e is InvalidDataException or System.ComponentModel.Win32Exception){return new(260,x,y,false,e.Message);}
    }
    private static uint U(byte[] b,int at)=>BlessMemoryParser.UInt32(b,at);
}
