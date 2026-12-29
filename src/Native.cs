using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

internal static class Win {
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] public static extern uint WTSGetActiveConsoleSessionId();
    public static bool Down(Keys key) { return GetAsyncKeyState((int)key) < 0; }
    public static Keys Held() {
        return (Down(Keys.ControlKey) ? Keys.Control : Keys.None) |
               (Down(Keys.Menu) ? Keys.Alt : Keys.None) |
               (Down(Keys.ShiftKey) ? Keys.Shift : Keys.None);
    }
    public static bool WindowsKey { get { return Down(Keys.LWin) || Down(Keys.RWin); } }
    public delegate IntPtr Filter(int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetWindowsHookExW(int n,Filter p,IntPtr module,uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint state);
    [DllImport("wtsapi32.dll")] public static extern bool WTSRegisterSessionNotification(IntPtr h,uint flags);
    [DllImport("wtsapi32.dll")] public static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr h,ref Guid id,int flags);
    [DllImport("user32.dll")] public static extern bool UnregisterPowerSettingNotification(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] public static extern IntPtr DefWindowProcW(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
    [DllImport("kernel32.dll")] public static extern uint GetTickCount();
    [StructLayout(LayoutKind.Sequential)] private struct Last { public uint size,stamp; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref Last value);
    public static uint InputStamp(){
        Last v=new Last{size=8};
        return GetLastInputInfo(ref v)?v.stamp:0;
    }
    public static bool Recent(uint prev,uint current) {
        return current!=prev && unchecked(GetTickCount()-current)<1100;
    }
    public static void Display(bool on) {
        Win.DefWindowProcW(GetDesktopWindow(),0x112,new IntPtr(0xF170),new IntPtr(on?-1:2));
    }
}


// Keep the message pump responsive while the driver handles monitor power.
internal sealed class SwitchWorker:IDisposable {
    readonly AutoResetEvent signal=new AutoResetEvent(false);
    readonly Thread thread;
    readonly Policy plan;
    volatile bool quit, sent;
    internal SwitchWorker(Policy plan){
        this.plan=plan;
        thread=new Thread(Loop){IsBackground=true};
        thread.Start();
    }
    internal void Off(){if(!quit)signal.Set();}
    void Loop(){
        for(;;){
            signal.WaitOne();
            if(quit)break;
            if(!plan.CanTurnOff)continue;
            sent=true;
            Win.Display(false);
        }
        if(sent && plan.ShouldWake){ Win.Display(true); Win.SetThreadExecutionState(3); }
    }
    public void Dispose() {
        quit=true; signal.Set();
        if(thread.Join(3000))signal.Dispose();
        else if(sent && plan.ShouldWake) Win.SetThreadExecutionState(3);
    }
}
