using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Tests {
    static int count;
    static void Check(bool condition, string message) {
        if (!condition) throw new Exception(message);
        Console.WriteLine("PASS  " + message);
        count++;
    }

    static Policy Init() {
        var p = new Policy();
        p.Start(0);
        p.State(1, 50, false);
        if (p.Due(1499) || !p.Due(1500)) throw new Exception("Initial request");
        return p;
    }

    static void CheckPolicy() {
        var dark = new Policy();
        dark.Start(0);
        dark.State(0, 50, false);
        Check(!dark.Due(1510) && dark.Wait(1510) < 0, "Initially dark display gets no duplicate command");
        Check(dark.State(1, 5000, false) && dark.Due(5000), "Respond to first wake from an initially dark session");
        Policy p=Init();
        Check(p.Requests==1 && p.Wait(1500)<0, "First request at 1500 ms");
        p.State(0,1645,false); p.State(0,1800,false);p.State(2,3300,false);
        Check(!p.Due(86400000)&&p.Requests==1&&p.StopReason==null,"No repeated commands during 24 h off");
        p=Init();
        for(int t=1700;t<5000;t+=30){p.State(1,t,false);p.Due(t);}
        p.Due(5900);
        Check(p.Requests==1&&p.StopReason==null&&p.Wait(5900)==-1,"Missing OFF ack does not trigger more OFF requests");
        p=Init();p.State(0,1670,false);
        p.State(1,8800,true);p.Due(8800);p.State(0,8950,false);
        p.State(1,16800,true);p.Due(16800);
        Check(p.StopReason==null&&p.Requests==3,"Both spaced idle pulses re-darken; no automatic restore");
        p=Init();p.State(0,1610,false);
        long instant=1890;
        for(int i=1;i<=35;i++){
            p.State(1,instant,false);
            int delay=p.Wait(instant);
            if(delay<0 || delay>30000 || (i>=6&&delay<1800))throw new Exception("unbounded retry or exit");
            instant+=delay;
            if(!p.Due(instant))throw new Exception("retry not issued");
            p.State(0,instant+120,false);
            instant+=340;
        }
        Check(p.StopReason==null && instant>600000,"Continuous conflict backs off without exit or rapid cycling");
        p.State(1,instant+20000,true);
        Check(p.Due(instant+20000)&&p.StopReason==null,"Retry budget recovers after stable OFF");
        p=Init();p.State(0,1680,false);
        for(int i=1;i<=6;i++){
            long at=1500+600*i;
            p.State(1,at,true);
            if(i<=5){if(!p.Due(at))throw new Exception("burst");p.State(0,at+120,false);}
        }
        Check(!p.Due(6900,20)&&p.Wait(6900)==1480,"Rapid input extends wait until quiet");
        Check(p.Due(8380,1500)&&p.StopReason==null,"Re-darkens after input stops");
        p=Init();p.State(0,1668,false);
        bool sparse=true;
        for(int i=1;i<=60;i++){
            long at=i*48000+1500;
            p.State(1,at,true);sparse&=p.Due(at);p.State(0,at+130,false);
        }
        Check(sparse&&p.Requests==61&&p.StopReason==null,"Repeated wake every 48 s stays armed");
        p=Init();p.State(0,1698,false);
        Check(!p.State(0,1710,false)&&!p.State(2,1720,false)&&p.State(1,1730,false)&&!p.State(1,1750,true),"Exactly one wake record per edge");
        p.State(0,1820,false);
        Check(!p.Due(2250)&&p.Wait(2250)==-1,"External OFF cancels pending retry");
        p=Init();
        foreach(int at in new int[]{2150,2640,3140,3640}){p.State(0,at-200,false);p.State(1,at,true);p.Due(at);}
        p.State(0,3790,false);
        Check(p.Requests==5&&p.StopReason==null&&p.Wait(120000)==-1,"Short AI input burst: four wakes handled in sequence");
        p=Init();p.State(0,1650,false);p.State(1,1800,true);p.Stop("cancel");
        Check(!p.Due(2300)&&p.Requests==1,"Stop cancels already scheduled retries");

        p=Init();p.Due(6900);p.State(0,7500,false);
        Check(p.State(1,13500,false)&&p.Due(13500)&&p.Requests==2,"Late acknowledgement still enables correction");
        p=Init();
        for(int i=0;i<53;i++) {
            long at=1900+630*i;
            p.State(0,at,false);p.State(1,at+120,true);p.Due(at+120);
        }
        Check(p.Requests==6 && p.StopReason==null,"Synthetic burst is bounded; no exit");
        p.Stop("shortcut");
        Check(!p.Due(199000)&&p.Wait(199000)==-1,"Exit cancels a delayed retry");
    }

    static void CheckSessionPolicy() {
        var p = new Policy();
        p.Start(0);
        p.Pause();
        Check(!p.Due(1500) && p.Wait(1500) < 0 && p.Requests == 0, "Lock cancels startup");
        p = Init();
        p.State(0,1600,false);
        p.State(1,1700,true);
        Check(p.Wait(1700)==250, "Retry pending before lock");
        p.Pause();
        p.Pause();
        Check(!p.CanTurnOff && p.Wait(1700)<0 && !p.Due(1950) && p.StopReason==null, "Lock pauses retries without ending the session");
        p.State(0,2100,false);
        Check(!p.State(1,3100,true) && !p.Due(4000) && p.Requests==1, "Lock ignores OFF and ON notifications");
        p.Stop(Session.SystemExit(0x2B1,8));
        Check(p.StopReason=="session" && !p.ShouldWake, "Unlock ends the paused session silently");

        foreach (string reason in new[] { "shortcut", "backup", "tray", "restore" }) {
            p = Init();
            p.Stop(reason);
            Check(p.ShouldWake && !p.CanTurnOff, "Explicit restore wakes the display: "+reason);
            p = Init();
            p.Pause();
            p.Stop(reason);
            Check(!p.ShouldWake, "No wake while locked: "+reason);
        }
        Check(Session.SystemExit(0x2B1,7)==null && Session.SystemExit(0x218,0x8013)==null &&
              Session.SystemExit(0x218,0xA)==null && Session.SystemExit(0x16,0)==null,
              "Lock, display and power setting changes, and canceled shutdown do not exit");
        foreach (int code in new[] {2,4,6,8}) CheckSilentExit(0x2B1,code,"session");
        foreach (int code in new[] {4,7,0x12}) CheckSilentExit(0x218,code,"power");
        CheckSilentExit(0x10,0,"close");
        CheckSilentExit(0x16,1,"close");
        Check(!Init().ShouldWake, "Unexpected teardown does not wake the display");
    }

    static void CheckSilentExit(int message, int code, string expected) {
        Policy p = Init();
        p.Stop(Session.SystemExit(message,code));
        p.Stop("shortcut");
        Check(p.StopReason==expected && !p.ShouldWake && !p.CanTurnOff,
              "Silent exit despite a late shortcut: "+expected+" "+code);
    }

    static void CheckPowerInfo() {
        const PowerLineStatus ac = PowerLineStatus.Online, dc = PowerLineStatus.Offline;
        Check(PowerInfo.Format(ac,1800,false,true)=="当前电源：已接电 · 系统睡眠：30 分钟\n熄屏期间会请求 Windows 阻止空闲睡眠。",
              "Chinese AC summary with minutes");
        Check(PowerInfo.Format(ac,7200,false,false)=="Plugged in · Sleep after 2 hr\nScreenOff requests that Windows stay awake.",
              "English AC summary with hours");
        Check(PowerInfo.Format(ac,0,true,true)=="当前电源：已接电 · 系统睡眠：从不" &&
              PowerInfo.Format(dc,0,true,false)=="On battery · Sleep: Never", "Never has no timeout warning");
        Check(PowerInfo.Format(dc,900,true,true)=="当前电源：使用电池 · 系统睡眠：15 分钟\n长任务建议插电或将睡眠设为“从不”。" &&
              PowerInfo.Format(dc,3600,true,false)=="On battery · Sleep after 1 hr\nFor long tasks, plug in or set sleep to Never.",
              "Battery advice on Modern Standby in both languages");
        Check(PowerInfo.Format(dc,5400,false,true)=="当前电源：使用电池 · 系统睡眠：90 分钟\n长任务建议插电。" &&
              PowerInfo.Format(dc,30,false,false)=="On battery · Sleep after 30 sec\nPlug in for long tasks.",
              "General battery advice and non-hour timeouts");
        Check(PowerInfo.Format(PowerLineStatus.Unknown,900,true,true)=="电源设置由 Windows 管理，本程序不会修改电源计划。" &&
              PowerInfo.Format(ac,null,false,false)=="Windows manages power settings. ScreenOff leaves your plan unchanged.",
              "Unknown source or unavailable sleep timeout falls back safely");
    }

    static void CheckPreferences(string path) {
        Keys k = Keys.Control | Keys.Alt | Keys.M;
        var prefs = new Preferences(k, false);
        Check(Preferences.Parse(prefs.Encode()).Key == k, "Settings round trip");
        Check(Preferences.Parse("hotkey=27\nshowSettings=1\n").Ask, "Read LF settings");
        Check(Preferences.Parse("hotkey=9999999999999999\nshowSettings=0") == null &&
              Preferences.Parse("hotkey=65\nshowSettings=0") == null &&
              Preferences.Parse("hotkey=27\nshowSettings=1\nmore") == null, "Reject unsafe or malformed settings");
        Check(Program.ShowSettings(null,false,false) && Program.ShowSettings(prefs,true,false) &&
              Program.ShowSettings(prefs,false,true) && !Program.ShowSettings(prefs,false,false) &&
              Program.ShowSettings(new Preferences(k,true),false,false), "First start, explicit settings, Shift and ask mode");
        Check(Preferences.Load(path)==null, "Clean start");
        prefs.Save(path);
        Check(Preferences.Load(path).Key==k, "Persist a custom shortcut");
        new Preferences(Keys.Escape,true).Save(path);
        Check(Preferences.Load(path).Key==Keys.Escape && Preferences.Load(path).Ask, "Replace settings atomically");
        File.WriteAllText(path, new string('x', 129));
        Check(Preferences.Load(path)==null, "Oversized configuration falls back to setup");
    }

    static void CheckKeys() {
        const Keys custom = Keys.Control | Keys.Alt | Keys.M;
        Check(Shortcut.Default==Keys.Escape && Shortcut.Valid(Keys.Escape),"Default Esc");
        Check(Shortcut.Matches(Keys.Escape,27,0,Keys.None,false),"Physical Esc");
        Check(!Shortcut.Matches(Keys.Escape,27,16,Keys.None,false) &&
              !Shortcut.Matches(custom,77,18,Keys.Control|Keys.Alt,false),"Injected input is not a primary exit");
        Check(Shortcut.Matches(custom,77,0x20,Keys.Control|Keys.Alt,false) &&
              !Shortcut.Matches(custom,77,0,Keys.Control,false) &&
              !Shortcut.Matches(custom,77,0,Keys.Control|Keys.Alt|Keys.Shift,false) &&
              !Shortcut.Matches(custom,77,0,Keys.Control|Keys.Alt,true) &&
              !Shortcut.Matches(custom,27,0,Keys.None,false), "Exact modifiers, no unintended exit");
        Check(Shortcut.Valid(Keys.F7) && Shortcut.Valid(Keys.F24) && Shortcut.Valid(Keys.Control|Keys.D0) &&
              Shortcut.Valid(Keys.Shift|Keys.Alt|Keys.X), "Function keys and chords");
        Check(!Shortcut.Valid(Keys.A) && !Shortcut.Valid(Keys.Shift|Keys.A) &&
              !Shortcut.Valid(Keys.Alt|Keys.F4) && !Shortcut.Valid(Keys.F12) &&
              !Shortcut.Valid(Keys.Alt|Keys.Tab) && !Shortcut.Valid(Keys.LWin) &&
              !Shortcut.Valid(Keys.Control|Keys.Escape) && !Shortcut.Valid((Keys)0x100001b),
              "Block reserved keys and unmodified typing");
        Check(Shortcut.NativeModifiers(custom)==0x4003 && Shortcut.NativeModifiers(Keys.Shift|Keys.F6)==0x4004,
              "Native modifier mapping");
        Check(Shortcut.Label(custom)=="Ctrl + Alt + M" && Shortcut.Label(Keys.Control|Keys.D3)=="Ctrl + 3",
              "Human-readable labels");
        int chords=0;
        for (int mod=0;mod<8;mod++) {
            for (int key=0;key<256;key++) {
                Keys k=(Keys)((mod << 16) | key);
                if (!Shortcut.Valid(k)) continue;
                Keys modifiers=k&Shortcut.Modifiers;
                if (!Shortcut.Matches(k,key,0,modifiers,false) ||
                    Shortcut.Matches(k,key,0x10,modifiers,false) ||
                    Preferences.Parse(new Preferences(k,false).Encode()).Key!=k)
                    throw new Exception("Chord mismatch " + k);
                chords++;
            }
        }
        Check(chords>300,"All supported chords round trip ("+chords+")");
    }

    static void Pump(int ms) {
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<ms) { Application.DoEvents();System.Threading.Thread.Sleep(10); }
    }
    [DllImport("user32.dll")]static extern IntPtr SendMessageW(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    static void DisplayMessage(Session session,int value) {
        IntPtr p=Marshal.AllocHGlobal(24);
        try {
            Marshal.Copy(session.Status.ToByteArray(),0,p,16);
            Marshal.WriteInt32(p,16,4);
            Marshal.WriteInt32(p,20,value);
            SendMessageW(session.Handle,0x218,(IntPtr)0x8013,p);
        } finally { Marshal.FreeHGlobal(p); }
    }

    static void Desktop(string path) {
        Keys custom = Keys.None;
        foreach (var key in new[] { Keys.M, Keys.J, Keys.Y, Keys.P, Keys.D6 }) {
            var option = Keys.Control | Keys.Alt | key;
            if (Shortcut.Available(IntPtr.Zero, option)) { custom=option; break; }
        }
        Check(custom!=Keys.None, "Find a free test shortcut");
        using (var setup = new SettingsForm(null, path, null)) {
            setup.ShowInTaskbar = false;
            setup.Opacity = 0;
            setup.Shown += delegate {
                setup.BeginInvoke(new Action(delegate {
                    setup.BeginCapture();
                    setup.AcceptKey(custom);
                    setup.Commit(true);
                    if (setup.Selected == null) setup.Close();
                }));
            };
            Check(setup.ShowDialog() == DialogResult.OK && setup.StartNow && setup.Selected.Key == custom,
                  "Settings dialog can hand off to the session loop");
        }
        using(var session = new Session(custom))
        using(var watchdog = new Timer { Interval = 3500 }) {
            int signal = -1, calls = 0;
            session.Prepare();
            watchdog.Tick += delegate { session.End("test timeout"); };
            watchdog.Start();
            Program.Run(session, null, custom, delegate { calls++; signal = Program.Restore(); });
            Console.WriteLine("Restore status={0} requests={1} reason={2}", signal, calls, session.Reason ?? "none");
            Check(signal == 0 && calls == 1 && session.Reason == "restore", "Restore signal exits a live message loop with mock output");
        }
        using(var form=new SettingsForm(null,path,null)) {
            form.BeginCapture();
            Check(form.AcceptKey(Keys.A) && form.AcceptKey(custom), "Reject bare A, accept "+Shortcut.Label(custom));
            form.Commit(false);
            Check(form.Selected!=null && !form.StartNow && Preferences.Load(path).Key==custom, "Save only never starts display power");
        }
        using(var form=new SettingsForm(Preferences.Load(path),path,null)) {
            form.BeginCapture();
            form.AcceptKey(Keys.F7);
            form.Commit(true);
            Check(form.Selected!=null && form.StartNow && Preferences.Load(path).Key==Keys.F7, "Save-and-start returns the selected key");
        }
        using(var session=new Session(custom)) {
            int off=0;
            session.Prepare();
            session.Begin(delegate{off++;});
            Pump(1700);
            Check(off==1,"Initial simulated request");
            DisplayMessage(session,0);
            Pump(20);
            DisplayMessage(session,1);
            Pump(480);
            Check(off==2,"Real Windows notification dispatch using simulated display output");
            Win.PostMessageW(session.Handle,Session.Restore,IntPtr.Zero,IntPtr.Zero);
            Pump(80);
            Check(session.Reason=="shortcut","Primary restore message");
        }
        using(var session=new Session(Shortcut.Backup)) {
            session.Prepare();
            Check(session.Emergency==Shortcut.Alternative,"Independent backup when the primary uses the usual backup");
            Win.PostMessageW(session.Handle,0x312,(IntPtr)Session.BackupId,IntPtr.Zero);
            Pump(60);
            Check(session.Reason=="backup","Backup restore message");
        }
        using(var session=new Session(Keys.Escape)) {
            session.Prepare();
            int off=0;
            session.Begin(delegate { off++; });
            Win.PostMessageW(session.Handle,0x2b1,(IntPtr)7,IntPtr.Zero);
            Pump(60);
            DisplayMessage(session,0);
            DisplayMessage(session,1);
            Pump(1600);
            Check(session.Reason==null && !session.Plan.CanTurnOff && off==0,"Lock suspends display control");
            Win.PostMessageW(session.Handle,0x2b1,(IntPtr)8,IntPtr.Zero);
            Pump(60);
            Check(session.Reason=="session" && !session.Plan.ShouldWake,"Unlock terminates without waking");
        }
        Check(Shortcut.Register(IntPtr.Zero,344,Shortcut.Backup),"Previous hotkeys released");
        try {
            using(var session=new Session(Keys.Escape)) {
                session.Prepare();
                Check(session.Emergency==Shortcut.Alternative,"Backup fallback on conflict");
            }
            using(var session=new Session(Shortcut.Backup)) {
                bool failed=false;
                try { session.Prepare(); } catch(InvalidOperationException) { failed=true; }
                Check(failed,"Conflicting primary prevents start");
            }
        } finally { Win.UnregisterHotKey(IntPtr.Zero,344); }

    }

    [STAThread] static int Main(string[] args) {
        string file=Path.Combine(Path.GetTempPath(),"ScreenOff-test-"+Guid.NewGuid().ToString("N")+".ini");
        try {
            CheckKeys();
            CheckPolicy();
            CheckSessionPolicy();
            CheckPowerInfo();
            CheckPreferences(file);
            if (args.Length==1 && args[0]=="--desktop") Desktop(file);
            Console.WriteLine("Passed {0} tests in a {1}-bit process.",count,IntPtr.Size*8);
            return 0;
        } catch(Exception e) {
            Console.Error.WriteLine(e);
            return 1;
        } finally {
            if(File.Exists(file))File.Delete(file);
        }
    }
}
