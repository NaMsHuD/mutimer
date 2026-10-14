using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MuTimer.PacketDiagnostics;

internal static class Native
{
    [DllImport("kernel32", SetLastError=true)] public static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32", SetLastError=true)] public static extern bool CloseHandle(nint handle);
    [DllImport("kernel32", SetLastError=true)] public static extern bool IsWow64Process(nint process, out bool wow64);
    [DllImport("kernel32", SetLastError=true)] public static extern bool CheckRemoteDebuggerPresent(nint process, out bool present);
    [DllImport("kernel32", SetLastError=true)] public static extern bool ReadProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint read);
    [DllImport("kernel32", SetLastError=true, CharSet=CharSet.Unicode)] public static extern bool QueryFullProcessImageName(nint process, uint flags, System.Text.StringBuilder path, ref uint size);
    [DllImport("kernel32", SetLastError=true)] public static extern bool DebugActiveProcess(int pid);
    [DllImport("kernel32", SetLastError=true)] public static extern bool DebugActiveProcessStop(int pid);
    [DllImport("kernel32", SetLastError=true)] public static extern bool DebugSetProcessKillOnExit(bool kill);
    [DllImport("kernel32", SetLastError=true)] public static extern bool WaitForDebugEventEx(byte[] debugEvent, uint milliseconds);
    [DllImport("kernel32", SetLastError=true)] public static extern bool ContinueDebugEvent(uint pid, uint tid, uint status);
    [DllImport("kernel32", SetLastError=true)] public static extern bool Wow64GetThreadContext(nint thread, byte[] context);
    [DllImport("kernel32", SetLastError=true)] public static extern bool Wow64SetThreadContext(nint thread, byte[] context);
    [DllImport("kernel32", SetLastError=true)] public static extern uint SuspendThread(nint thread);
    [DllImport("kernel32", SetLastError=true)] public static extern uint ResumeThread(nint thread);
    [DllImport("kernel32", SetLastError=true)] public static extern uint WaitForSingleObject(nint handle, uint milliseconds);
    [DllImport("kernel32", SetLastError=true)] public static extern bool DuplicateHandle(nint sourceProcess, nint source, nint targetProcess, out nint target, uint access, bool inherit, uint options);
    public static uint U32(byte[] data, int offset) => BitConverter.ToUInt32(data, offset);
    public static nint Pointer(byte[] data, int offset) => (nint)BitConverter.ToInt64(data, offset);
    public static void Put(byte[] data, int offset, uint value) => BitConverter.GetBytes(value).CopyTo(data, offset);
    public static void Check(bool success, string operation) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error(), operation); }
    public static byte[] Read(nint process, uint address, int length)
    {
        if (!ValidReadRange(address,length)) throw new InvalidDataException($"Invalid read range: {address:X8}+{length}");
        var result = new byte[length];
        Check(ReadProcessMemory(process, (nint)address, result, (nuint)length, out nuint read) && read == (nuint)length, "ReadProcessMemory");
        return result;
    }
    // The exact x86 executable is LARGEADDRESSAWARE (PE characteristics 0123).
    // WOW64 frame buffers may legitimately be above 2 GiB; do not sign-truncate them.
    public static bool ValidReadRange(uint address,int length)=>length is >=0 and <=65535&&address>=0x10000&&(ulong)address+(uint)length<=0x100000000UL;
    public static byte[] Context(nint thread)
    {
        var result = new byte[716]; Put(result, 0, 0x10017);
        Check(Wow64GetThreadContext(thread, result), "Wow64GetThreadContext"); return result;
    }
}
