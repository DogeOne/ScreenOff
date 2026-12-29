using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class Session : NativeWindow, IDisposable {
    internal const int Restore = 0x8001, RestoreCommand = 0x8002, BackupId = 917;
    const int PowerBroadcast = 0x218, SessionChange = 0x2B1;
    const int Suspend = 0x04, ResumeSuspend = 0x07, ResumeAutomatic = 0x12, SettingChange = 0x8013;
    internal static readonly Guid SessionStatus = new Guid("2b84c20e-ad23-4ddf-93db-05ffbd7efca5");
    internal static readonly Guid ConsoleStatus = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Timer timer = new Timer();
    internal readonly Policy Plan = new Policy();
    readonly Keys primary;
    Guid status;
    bool hot, watch, awake, disposed, running, ownsLoop;
    IntPtr cookie, hook;
    Win.Filter keyboard;
    uint previous;
    Action request;
    internal string Reason { get { return Plan.StopReason; } }
    internal Keys Emergency { get; private set; }
    internal Guid Status { get { return status; } }

    internal Session(Keys key) {
        if (!Shortcut.Valid(key)) throw new ArgumentException(Shortcut.Invalid);
        primary = key;
    }

    IntPtr Key(int code, IntPtr msg, IntPtr ptr) {
        if (code == 0 && Plan.CanTurnOff && (msg.ToInt64() == 0x100 || msg.ToInt64() == 0x104)) {
            int vk = Marshal.ReadInt32(ptr);
            if (vk == (int)(primary & Keys.KeyCode) &&
                Shortcut.Matches(primary, vk, Marshal.ReadInt32(ptr, 8), Win.Held(), Win.WindowsKey) &&
                Win.PostMessageW(Handle, Restore, IntPtr.Zero, IntPtr.Zero)) return (IntPtr)1;
        }
        return Win.CallNextHookEx(IntPtr.Zero, code, msg, ptr);
    }

    internal static void CheckDesktop() {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT || Environment.OSVersion.Version.Major < 10)
            throw new InvalidOperationException(Ui.T("需要 Windows 10 或 11。", "Windows 10 or 11 is required."));
        using (Process current = Process.GetCurrentProcess()) {
            if (!Environment.UserInteractive || SystemInformation.TerminalServerSession ||
                (uint)current.SessionId != Win.WTSGetActiveConsoleSessionId() || SystemInformation.MonitorCount < 1)
                throw new InvalidOperationException(Ui.T("请在连接了显示器的本地桌面运行。", "Use a local desktop with an active display."));
        }
    }

    internal void Prepare() {
        CheckDesktop();
        CreateHandle(new CreateParams { Caption = "ScreenOff", ExStyle = 0x80 });
        if (!Shortcut.Available(Handle, primary))
            throw new InvalidOperationException(Shortcut.Conflict(primary));
        foreach (var candidate in new[] { Shortcut.Backup, Shortcut.Alternative }) {
            if (primary == candidate || !Shortcut.Register(Handle, BackupId, candidate)) continue;
            Emergency = candidate;
            hot = true;
            break;
        }
        if (!hot) throw new InvalidOperationException(Ui.T("两个备用快捷键均不可用，已取消熄屏。",
            "Neither backup shortcut is available. The display will stay on."));
        watch = Win.WTSRegisterSessionNotification(Handle, 0);
        if (!watch) throw new InvalidOperationException(Ui.T("无法监听锁屏状态。", "Cannot monitor session lock."));
        status = SessionStatus;
        cookie = Win.RegisterPowerSettingNotification(Handle, ref status, 0);
        if (cookie == IntPtr.Zero) {
            status = ConsoleStatus;
            cookie = Win.RegisterPowerSettingNotification(Handle, ref status, 0);
        }
        if (cookie == IntPtr.Zero) throw new InvalidOperationException(Ui.T("无法监听屏幕状态。", "Display notifications unavailable."));
        keyboard = Key;
        hook = Win.SetWindowsHookExW(13, keyboard, Win.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new InvalidOperationException(Ui.T("无法启用退出键。", "Cannot enable the exit shortcut."));
    }

    internal void Begin(Action off) {
        if (!hot || hook == IntPtr.Zero || disposed || running || off == null) throw new InvalidOperationException();
        awake = Win.SetThreadExecutionState(0x80000001) != 0;
        if (!awake) throw new InvalidOperationException(Ui.T("无法阻止空闲睡眠。", "Cannot prevent idle sleep."));
        running = true;
        request = off;
        Plan.Start(clock.ElapsedMilliseconds);
        timer.Tick += delegate { Pump(); };
        Pump();
    }

    internal void RunLoop() {
        if (Reason != null) return;
        ownsLoop = true;
        try { Application.Run(); }
        finally { ownsLoop = false; }
    }

    internal void End(string why) {
        if (disposed) return;
        Plan.Stop(why);
        timer.Stop();
        if (running && ownsLoop) Application.ExitThread();
    }

    void Pump() {
        timer.Stop();
        if (!running || disposed || !Plan.CanTurnOff) return;
        long now = clock.ElapsedMilliseconds;
        if (Plan.Due(now, unchecked(Win.GetTickCount() - Win.InputStamp()))) {
            previous = Win.InputStamp();
            request();
        }
        int delay = Plan.Wait(clock.ElapsedMilliseconds);
        if (delay > 0) { timer.Interval = delay; timer.Start(); }
    }

    void ReleaseShortcuts() {
        if (hook != IntPtr.Zero && Win.UnhookWindowsHookEx(hook)) hook = IntPtr.Zero;
        if (hot && Win.UnregisterHotKey(Handle, BackupId)) hot = false;
    }

    internal static string SystemExit(int message, long code) {
        if (message == PowerBroadcast && (code == Suspend || code == ResumeSuspend || code == ResumeAutomatic))
            return "power";
        if (message == SessionChange && (code == 2 || code == 4 || code == 6 || code == 8)) return "session";
        if (message == 0x10 || (message == 0x16 && code != 0)) return "close";
        return null;
    }

    protected override void WndProc(ref Message m) {
        long code = m.WParam.ToInt64();
        if (m.Msg == PowerBroadcast && code == SettingChange && m.LParam != IntPtr.Zero && !disposed && Plan.CanTurnOff) {
            Guid g = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
            if (g == status && Marshal.ReadInt32(m.LParam, 16) >= 4) {
                int state = Marshal.ReadInt32(m.LParam, 20);
                Plan.State(state, clock.ElapsedMilliseconds, Win.Recent(previous, Win.InputStamp()));
                Pump();
                m.Result = new IntPtr(1);
                return;
            }
        }
        string reason = SystemExit(m.Msg, code);
        if (reason != null) End(reason);
        else if (m.Msg == SessionChange && code == 7 && !disposed) {
            // Keep the execution state until unlock, but leave the lock screen alone.
            Plan.Pause();
            timer.Stop();
            ReleaseShortcuts();
        }
        else if (m.Msg == RestoreCommand) End("restore");
        else if (m.Msg == Restore && Plan.CanTurnOff) End("shortcut");
        else if (m.Msg == 0x312 && code == BackupId && Plan.CanTurnOff) End("backup");
        else { base.WndProc(ref m); return; }
        m.Result = m.Msg == PowerBroadcast ? new IntPtr(1) : IntPtr.Zero;
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        running = false;
        timer.Dispose();
        ReleaseShortcuts();
        if (awake) Win.SetThreadExecutionState(0x80000000);
        if (cookie != IntPtr.Zero) Win.UnregisterPowerSettingNotification(cookie);
        if (watch) Win.WTSUnRegisterSessionNotification(Handle);
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
