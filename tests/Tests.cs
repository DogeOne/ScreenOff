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
        if (p.Due(799) || !p.Due(800)) throw new Exception("Initial request");
        return p;
    }

    static void CheckPolicy() {
        var dark = new Policy();
        dark.Start(0);
        dark.State(0, 50, false);
        Check(!dark.Due(810) && dark.Wait(810) < 0, "Initially dark display gets no duplicate command");
        Check(dark.State(1, 5000, false) && dark.Due(5000), "Respond to first wake from an initially dark session");
        Policy p=Init();
        p.State(0,945,false); p.State(0,1800,false);p.State(2,3300,false);
        Check(!p.Due(86400000)&&p.Requests==1&&p.StopReason==null,"No repeated commands during 24 h off");
        p=Init();
        for(int t=1000;t<5000;t+=30){p.State(1,t,false);p.Due(t);}
        p.Due(5900);
        Check(p.Requests==1&&p.StopReason==null&&p.Wait(5900)==-1,"Missing OFF ack does not trigger more OFF requests");
        p=Init();p.State(0,970,false);
        p.State(1,8800,true);p.Due(8800);p.State(0,8950,false);
        p.State(1,16800,true);p.Due(16800);
        Check(p.StopReason==null&&p.Requests==3,"Both spaced idle pulses re-darken; no automatic restore");
        p=Init();p.State(0,910,false);
        long instant=1190;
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
        p=Init();p.State(0,980,false);
        for(int i=1;i<=6;i++){
            long at=800+600*i;
            p.State(1,at,true);
            if(i<=5){if(!p.Due(at))throw new Exception("burst");p.State(0,at+120,false);}
        }
        Check(!p.Due(6200,20)&&p.Wait(6200)==1480,"Rapid input extends wait until quiet");
        Check(p.Due(7680,1500)&&p.StopReason==null,"Re-darkens after input stops");
        p=Init();p.State(0,968,false);
        bool sparse=true;
        for(int i=1;i<=60;i++){
            long at=i*48000+800;
            p.State(1,at,true);sparse&=p.Due(at);p.State(0,at+130,false);
        }
        Check(sparse&&p.Requests==61&&p.StopReason==null,"Repeated wake every 48 s stays armed");
        p=Init();p.State(0,998,false);
        Check(!p.State(0,1010,false)&&!p.State(2,1020,false)&&p.State(1,1030,false)&&!p.State(1,1050,true),"Exactly one wake record per edge");
        p.State(0,1120,false);
        Check(!p.Due(1550)&&p.Wait(1550)==-1,"External OFF cancels pending retry");
        p=Init();
        foreach(int at in new int[]{2150,2640,3140,3640}){p.State(0,at-200,false);p.State(1,at,true);p.Due(at);}
        p.State(0,3790,false);
        Check(p.Requests==5&&p.StopReason==null&&p.Wait(120000)==-1,"Short AI input burst: four wakes handled in sequence");
        p=Init();p.State(0,950,false);p.State(1,1100,true);p.Stop("cancel");
        Check(!p.Due(1600)&&p.Requests==1,"Stop cancels already scheduled retries");

        p=Init();p.Due(6900);p.State(0,7500,false);
        Check(p.State(1,13500,false)&&p.Due(13500)&&p.Requests==2,"Late acknowledgement still enables correction");
        p=Init();
        for(int i=0;i<53;i++) {
            long at=1200+630*i;
            p.State(0,at,false);p.State(1,at+120,true);p.Due(at+120);
        }
        Check(p.Requests==6 && p.StopReason==null,"Synthetic burst is bounded; no exit");
        p.Stop("shortcut");
        Check(!p.Due(199000)&&p.Wait(199000)==-1,"Exit cancels a delayed retry");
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
            Check(signal == 0 && calls == 1 && session.Reason == "shortcut", "Restore signal exits a live message loop with mock output");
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
            Pump(960);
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
            Win.PostMessageW(session.Handle,0x2b1,(IntPtr)7,IntPtr.Zero);
            Pump(60);
            Check(session.Reason=="session","Lock terminates the session");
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
