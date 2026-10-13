using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MuTimer;

public sealed class GlobalShortcuts : IDisposable
{
    private readonly Window window;
    private readonly Action show,stop;
    private HwndSource? source;
    private bool enabled;
    public GlobalShortcuts(Window window,Action show,Action stop){this.window=window;this.show=show;this.stop=stop;}
    public void Configure(bool value)
    {
        if(value==enabled)return;
        var hwnd=new WindowInteropHelper(window).Handle;
        if(!value){Dispose();return;}
        if(!RegisterHotKey(hwnd,9811,0x4003,0x4d))throw new InvalidOperationException("Ctrl+Alt+M is already registered by another app.");
        if(!RegisterHotKey(hwnd,9812,0x4003,0x50)){UnregisterHotKey(hwnd,9811);throw new InvalidOperationException("Ctrl+Alt+P is already registered by another app.");}
        source=HwndSource.FromHwnd(hwnd);if(source is null){UnregisterHotKey(hwnd,9811);UnregisterHotKey(hwnd,9812);throw new InvalidOperationException("Global shortcuts require the initialized MuTimer window.");}source.AddHook(Receive);enabled=true;
    }
    private IntPtr Receive(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled)
    {
        if(message==0x312&&enabled){if(w.ToInt32()==9811){show();handled=true;}if(w.ToInt32()==9812){stop();handled=true;}}
        return IntPtr.Zero;
    }
    public void Dispose(){var hwnd=new WindowInteropHelper(window).Handle;UnregisterHotKey(hwnd,9811);UnregisterHotKey(hwnd,9812);source?.RemoveHook(Receive);source=null;enabled=false;}
    [DllImport("user32.dll",SetLastError=true)]private static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]private static extern bool UnregisterHotKey(IntPtr hwnd,int id);
}
