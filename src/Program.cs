using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly:AssemblyTitle("ScreenOff")]
[assembly:AssemblyProduct("ScreenOff")]
[assembly:AssemblyDescription("Turn off the displays while Windows keeps running.")]
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:AssemblyFileVersion("1.4.0.0")]

internal static class Program {
    const string Instance = @"Local\ScreenSleep_Esc_Session_2026";
    const string ExitSignal = @"Local\ScreenOff_Exit_v1";

    internal static int Restore() {
        EventWaitHandle signal;
        if (!EventWaitHandle.TryOpenExisting(ExitSignal, out signal)) return 2;
        using (signal) return signal.Set() ? 0 : 2;
    }

    internal static bool ShowSettings(Preferences prefs, bool forced, bool shift) {
        return forced || shift || prefs == null || prefs.Ask;
    }

    internal static void Run(Session session, Icon icon, Keys key, Action off) {
        using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignal))
        using (var menu = new ContextMenuStrip())
        using (var tray = new NotifyIcon()) {
            IntPtr handle = session.Handle;
            RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(exit,
                delegate { Win.PostMessageW(handle, Session.RestoreCommand, IntPtr.Zero, IntPtr.Zero); },
                null, Timeout.Infinite, true);
            try {
                menu.Items.Add(Ui.T("恢复屏幕并退出", "Restore and quit"), null, delegate { session.End("tray"); });
                tray.Icon = icon ?? SystemIcons.Application;
                tray.Text = "ScreenOff " + Shortcut.Label(key) + "  /  " + Shortcut.Label(session.Emergency);
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += delegate { session.End("tray"); };
                tray.Visible = true;
                session.Begin(off);
                session.RunLoop();
            } finally {
                wait.Unregister(null);
                tray.Visible = false;
            }
        }
    }

    static int Launch(string mode) {
        bool shift = Win.Down(Keys.ShiftKey);
        if (mode == "--restore") return Restore();
        if (mode != "" && mode != "--settings" && mode != "--check") return 64;
        bool created;
        using (var mutex = new Mutex(true, Instance, out created)) {
            if (!created) return 2;
            Session.CheckDesktop();
            string file = Preferences.FileName;
            Preferences prefs = Preferences.Load(file);
            if (mode == "--check") {
                if (prefs == null && System.IO.File.Exists(file)) return 3;
                using (var check = new Session(prefs == null ? Shortcut.Default : prefs.Key)) check.Prepare();
                return 0;
            }
            using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)) {
                bool ask = ShowSettings(prefs, mode == "--settings", shift);
                for (;;) {
                    if (ask) {
                        using (var form = new SettingsForm(prefs, file, icon)) {
                            if (form.ShowDialog() != DialogResult.OK || !form.StartNow) return 0;
                            prefs = form.Selected;
                        }
                    }
                    using (var session = new Session(prefs.Key)) {
                        try { session.Prepare(); }
                        catch (InvalidOperationException ex) {
                            MessageBox.Show(ex.Message, Ui.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            ask = true;
                            continue;
                        }
                        using (var output = new SwitchWorker(session.Plan)) Run(session, icon, prefs.Key, output.Off);
                        return 0;
                    }
                }
            }
        }
    }

    [STAThread] static int Main(string[] args) {
        string mode = args.Length == 0 ? "" : args[0].ToLowerInvariant();
        if (args.Length > 1) return 64;
        try {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            return Launch(mode);
        } catch (Exception e) {
            if (mode != "--check" && mode != "--restore")
                MessageBox.Show(e.Message, Ui.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
