// Compiled with the installed .NET Framework x86 compiler. Never loads game files.
using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

public static class PacketDiagnosticFixture
{
    [DllImport("kernel32", SetLastError=true)] static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protect);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Receive(uint opcode, IntPtr frame, int length, uint flags);
    static volatile bool stop;
    static int total;
    static Receive receive;
    static void SendLoop()
    {
        byte[] c1 = { 0xc1, 5, 0xdc, 1, 2 };
        byte[] c2 = { 0xc2, 0, 6, 0xf7, 3, 4 };
        IntPtr buffer = Marshal.AllocHGlobal(6);
        try
        {
            while (!stop)
            {
                byte[] bytes = (Interlocked.Increment(ref total) & 1) == 0 ? c1 : c2;
                Marshal.Copy(bytes, 0, buffer, bytes.Length);
                receive(bytes[bytes[0] == 0xc1 ? 2 : 3], buffer, bytes.Length, 0);
                Thread.Sleep(50);
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    public static int Main(string[] args)
    {
        if (IntPtr.Size != 4) return 4;
        // A private native RET stub, independent of all game code and addresses.
        IntPtr allocation = VirtualAlloc(IntPtr.Zero, new UIntPtr(0x1000), 0x3000, 0x40);
        if (allocation == IntPtr.Zero) return 5;
        Marshal.WriteByte(allocation, 0xc3);
        receive = (Receive)Marshal.GetDelegateForFunctionPointer(allocation, typeof(Receive));
        string output = args[0];
        File.WriteAllText(output + ".ready", Process.GetCurrentProcess().Id.ToString() + "\n" + allocation.ToInt32().ToString("X8"));
        var clock = Stopwatch.StartNew();
        Thread first = new Thread(SendLoop); first.Start();
        Thread second = null;
        while (clock.Elapsed.TotalSeconds < 12)
        {
            if (clock.Elapsed.TotalSeconds > 4 && second == null) { second = new Thread(SendLoop); second.Start(); }
            Thread.Sleep(50);
        }
        stop = true; first.Join(); if (second != null) second.Join();
        File.WriteAllText(output + ".done", total.ToString());
        return 0;
    }
}
