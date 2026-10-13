using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MuTimer;

public interface IPickupInput
{
    bool IsForeground(int pid);
    bool UserKeysHeld();
    bool SendSpace(bool up);
}

// Input uses the normal Space hotkey only; no mouse movement, packets, hooks,
// remote calls or game-memory writes. The analyzed handler bypasses walking.
public sealed class StationaryPickup
{
    private int pressing;
    private readonly IPickupInput input;
    public StationaryPickup(IPickupInput? input=null)=>this.input=input??new WindowsInput();
    private sealed class WindowsInput : IPickupInput
    {
        public bool IsForeground(int pid){GetWindowThreadProcessId(GetForegroundWindow(),out uint owner);return owner==pid;}
        public bool UserKeysHeld()=>UserKeyHeld();
        public bool SendSpace(bool up)=>Send(up);
    }
    public bool Pressing=>Volatile.Read(ref pressing)!=0;
    public static bool UserKeyHeld()=>new[]{0x20,0x10,0x11,0x12,0x5b,0x5c}.Any(key=>(GetAsyncKeyState(key)&0x8000)!=0);
    public static bool Foreground(Func<uint,int,byte[]> read,int pid)
    {
        var window=GetForegroundWindow();GetWindowThreadProcessId(window,out uint owner);uint main=BlessMemoryParser.UInt32(read(WorldParser.GameWindow,4),0);
        return owner==pid&&main!=0&&unchecked((uint)window.ToInt64())==main;
    }
    public static bool ChatFocused(Func<uint,int,byte[]> read,int pid)
    {
        uint chat=BlessMemoryParser.UInt32(read(WorldParser.UiRoot+0x1c,4),0);
        if(!BlessMapNames.ValidPointer(chat))return true;
        var controls=read(chat+0x24,8);var info=new GuiThreadInfo{Size=(uint)Marshal.SizeOf<GuiThreadInfo>()};
        var window=GetForegroundWindow();uint thread=GetWindowThreadProcessId(window,out uint owner);
        if(owner!=pid||!GetGUIThreadInfo(thread,ref info))return true;
        for(int i=0;i<2;i++){uint control=BlessMemoryParser.UInt32(controls,i*4);if(!BlessMapNames.ValidPointer(control))return true;uint edit=BlessMemoryParser.UInt32(read(control+0x70,4),0);if(edit==0||unchecked((uint)info.Focus.ToInt64())==edit)return true;}
        return false;
    }
    public static bool BuiltinOff(Func<uint,int,byte[]> read)
    {
        uint clicker=BlessMemoryParser.UInt32(read(WorldParser.UiRoot+0xb4,4),0);
        if(!BlessMapNames.ValidPointer(clicker))throw new System.IO.InvalidDataException("Built-in picker state is unavailable.");byte value=read(clicker+0x139,1)[0];if(value>1)throw new System.IO.InvalidDataException("Built-in picker flag is unreadable.");return value==0;
    }
    public async Task<PickupPulse> Pulse(int pid,CancellationToken token,Func<bool> eligible,Func<(int Key,int Pending)> observed,int expectedSlot,Func<bool>? beforeSend=null)
    {
        if(Interlocked.Exchange(ref pressing,1)!=0)return new(false,false,false);
        bool down=false;
        try {
            token.ThrowIfCancellationRequested();
            if(!input.IsForeground(pid)||input.UserKeysHeld()||!eligible()||beforeSend is not null&&!beforeSend())return new(false,false,false);
            down=input.SendSpace(false);if(!down)throw new Win32Exception(Marshal.GetLastWin32Error(),"Windows refused the Space input.");
            bool keySeen=false,requestSeen=false;
            // This client samples the high bit of GetAsyncKeyState once per frame.
            // Keep the key down for up to 200 ms, observing its own key-state table.
            for(int elapsed=0;elapsed<200;elapsed+=20){await Task.Delay(20,token);if(!eligible())break;var state=observed();keySeen|=state.Key is 2 or 3;requestSeen|=state.Pending==expectedSlot;if(state.Pending>=0)break;}
            return new(true,keySeen,requestSeen);
        } finally {bool released=!down||input.SendSpace(true);Interlocked.Exchange(ref pressing,0);if(!released)throw new Win32Exception(Marshal.GetLastWin32Error(),"Windows could not release Space. Press and release Space manually.");}
    }
    public static bool MouseInWorld(Func<uint,int,byte[]> read)
    {
        return PickupViewport.Read(read).AllowsSpace;
    }
    private static bool Send(bool up)=>SendInput(1,new[]{new KeyboardInput{Type=1,Key=0x20,Flags=up?2u:0u}},Marshal.SizeOf<KeyboardInput>())==1;
    [StructLayout(LayoutKind.Explicit,Size=40)] private struct KeyboardInput {[FieldOffset(0)] public uint Type;[FieldOffset(8)] public ushort Key;[FieldOffset(12)] public uint Flags;}
    [StructLayout(LayoutKind.Sequential)] private struct GuiThreadInfo {public uint Size,Flags;public IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll",SetLastError=true)] private static extern uint SendInput(uint count,KeyboardInput[] input,int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool GetGUIThreadInfo(uint thread,ref GuiThreadInfo info);
}
