using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MuTimer;

public sealed class GlobalShortcuts : IDisposable
{
    private readonly Window window;
    private readonly Action show,stop,toggleDps;
    private HwndSource? source;
    private bool enabled;
    private bool dpsEnabled;
    public GlobalShortcuts(Window window,Action show,Action stop,Action toggleDps){this.window=window;this.show=show;this.stop=stop;this.toggleDps=toggleDps;}
    public void ConfigureDps(bool value)
    {
        if(value==dpsEnabled)return;var hwnd=new WindowInteropHelper(window).Handle;
        if(!value){UnregisterHotKey(hwnd,9813);dpsEnabled=false;ReleaseSource();return;}
        if(!RegisterHotKey(hwnd,9813,0x4003,0x44))throw new InvalidOperationException("Ctrl+Alt+D is already registered by another app.");
        try{EnsureSource(hwnd);dpsEnabled=true;}catch{UnregisterHotKey(hwnd,9813);throw;}
    }
    private void EnsureSource(IntPtr hwnd){if(source is not null)return;source=HwndSource.FromHwnd(hwnd)??throw new InvalidOperationException("Global shortcuts require the initialized MuTimer window.");source.AddHook(Receive);}
    private void ReleaseSource(){if(!enabled&&!dpsEnabled){source?.RemoveHook(Receive);source=null;}}
    public void Configure(bool value)
    {
        if(value==enabled)return;
        var hwnd=new WindowInteropHelper(window).Handle;
        if(!value){UnregisterHotKey(hwnd,9811);UnregisterHotKey(hwnd,9812);enabled=false;ReleaseSource();return;}
        if(!RegisterHotKey(hwnd,9811,0x4003,0x4d))throw new InvalidOperationException("Ctrl+Alt+M is already registered by another app.");
        if(!RegisterHotKey(hwnd,9812,0x4003,0x50)){UnregisterHotKey(hwnd,9811);throw new InvalidOperationException("Ctrl+Alt+P is already registered by another app.");}
        try{EnsureSource(hwnd);enabled=true;}catch{UnregisterHotKey(hwnd,9811);UnregisterHotKey(hwnd,9812);throw;}
    }
    private IntPtr Receive(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled)
    {
        if(message==0x312){if(enabled&&w.ToInt32()==9811){show();handled=true;}if(enabled&&w.ToInt32()==9812){stop();handled=true;}if(dpsEnabled&&w.ToInt32()==9813){toggleDps();handled=true;}}
        return IntPtr.Zero;
    }
    public void Dispose(){var hwnd=new WindowInteropHelper(window).Handle;UnregisterHotKey(hwnd,9811);UnregisterHotKey(hwnd,9812);UnregisterHotKey(hwnd,9813);source?.RemoveHook(Receive);source=null;enabled=dpsEnabled=false;}
    [DllImport("user32.dll",SetLastError=true)]private static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]private static extern bool UnregisterHotKey(IntPtr hwnd,int id);
}
