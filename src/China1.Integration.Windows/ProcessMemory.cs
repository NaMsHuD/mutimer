using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace China1.Integration.Windows;

internal sealed class ProcessMemory : IDisposable
{
    private readonly SafeProcessHandle handle;

    public ProcessMemory(int processId)
    {
        handle = OpenProcess(0x1010, false, processId);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows denied read-only access to Main.exe.");
    }

    public string ImagePath()
    {
        var capacity = 32768;
        var buffer = new char[capacity];
        if (!QueryFullProcessImageName(handle, 0, buffer, ref capacity)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Main.exe path is unavailable.");
        return new string(buffer, 0, capacity);
    }

    public byte[] Read(uint address, int count)
    {
        if (address < 0x10000 || count is < 0 or > 16 * 1024 * 1024) throw new InvalidDataException("Memory request is outside the observer bounds.");
        var buffer = new byte[count];
        if (!ReadProcessMemory(handle, (nint)address, buffer, (nuint)count, out nuint read) || read != (nuint)count)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not read {count} bytes at 0x{address:X8}.");
        return buffer;
    }

    public void Dispose() => handle.Dispose();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] buffer, nuint size, out nuint read);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, [Out] char[] path, ref int size);
}
