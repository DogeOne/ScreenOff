using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal static class Ui {
    internal static bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    internal static string T(string zh, string en) { return Chinese ? zh : en; }
    internal static string Title { get { return T("一键熄屏", "ScreenOff"); } }
}

internal static class Shortcut {
    internal const Keys Default = Keys.Escape;
    internal const Keys Backup = Keys.Control | Keys.Alt | Keys.B;
    internal const Keys Alternative = Keys.Control | Keys.Shift | Keys.F11;
    internal const Keys Modifiers = Keys.Control | Keys.Shift | Keys.Alt;

    internal static bool IsModifier(Keys key) {
        switch (key & Keys.KeyCode) {
            case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey:
            case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey:
            case Keys.Menu: case Keys.LMenu: case Keys.RMenu:
                return true;
            default: return false;
        }
    }

    internal static bool Valid(Keys chord) {
        if ((chord & ~(Keys.KeyCode | Modifiers)) != 0) return false;
        Keys key = chord & Keys.KeyCode;
        bool command = (chord & (Keys.Control | Keys.Alt)) != 0;
        if (key == Keys.Escape) return chord == Default;
        if (key == Keys.F12) return false;
        if (key == Keys.F4 && (chord & Keys.Alt) != 0) return false;
        if (key >= Keys.F1 && key <= Keys.F24) return true;
        return command && ((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9));
    }

    internal static bool Matches(Keys chord, int vk, int flags, Keys held, bool windowsKey) {
        // The primary trigger is physical. Do not treat an injected Esc as a user exit.
        return (flags & 0x12) == 0 && !windowsKey &&
               vk == (int)(chord & Keys.KeyCode) && held == (chord & Modifiers);
    }

    internal static string Label(Keys chord) {
        Keys key = chord & Keys.KeyCode;
        string name = key == Keys.Escape ? "Esc" :
            key >= Keys.D0 && key <= Keys.D9 ? ((int)key - (int)Keys.D0).ToString(CultureInfo.InvariantCulture)
            : key.ToString();
        return ((chord & Keys.Control) != 0 ? "Ctrl + " : "") +
               ((chord & Keys.Alt) != 0 ? "Alt + " : "") +
               ((chord & Keys.Shift) != 0 ? "Shift + " : "") + name;
    }

    internal static uint NativeModifiers(Keys chord) {
        return 0x4000u | ((chord & Keys.Alt) != 0 ? 1u : 0u) |
                         ((chord & Keys.Control) != 0 ? 2u : 0u) |
                         ((chord & Keys.Shift) != 0 ? 4u : 0u);
    }

    internal static bool Register(IntPtr h, int id, Keys chord) {
        return Valid(chord) && Win.RegisterHotKey(h, id, NativeModifiers(chord), (uint)(chord & Keys.KeyCode));
    }

    // Probe for a global conflict. Release the reservation immediately, so the
    // physical-key filter can pass simulated input through to foreground apps.
    internal static bool Available(IntPtr h, Keys chord) {
        const int probe = 918;
        if (!Register(h, probe, chord)) return false;
        return Win.UnregisterHotKey(h, probe);
    }

    internal static string Conflict(Keys chord) {
        return Label(chord) + Ui.T(" 已被占用或被系统保留，请换一个快捷键。",
            " is already registered or reserved. Choose another shortcut.");
    }

    internal static string Invalid {
        get { return Ui.T("请选择 Esc、F1–F11、F13–F24，或 Ctrl / Alt 加字母或数字。",
            "Use Esc, F1–F11, F13–F24 or Ctrl / Alt with a letter or digit."); }
    }
}

internal sealed class Preferences {
    internal readonly Keys Key;
    internal readonly bool Ask;
    internal Preferences(Keys key, bool ask) {
        if (!Shortcut.Valid(key)) throw new ArgumentException(Shortcut.Invalid);
        Key = key;
        Ask = ask;
    }

    internal static string FileName {
        get {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(dir)) throw new IOException(Ui.T("找不到本地应用数据目录。", "Local AppData is unavailable."));
            return Path.Combine(dir, "ScreenOff", "settings.ini");
        }
    }

    internal string Encode() {
        return "hotkey=" + ((int)Key).ToString(CultureInfo.InvariantCulture) +
               "\r\nshowSettings=" + (Ask ? "1" : "0") + "\r\n";
    }

    internal static Preferences Parse(string text) {
        string[] lines = text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n');
        int value;
        if (lines.Length != 2 || !lines[0].StartsWith("hotkey=", StringComparison.Ordinal) ||
            !int.TryParse(lines[0].Substring(7), NumberStyles.None, CultureInfo.InvariantCulture, out value) ||
            !Shortcut.Valid((Keys)value) ||
            (lines[1] != "showSettings=0" && lines[1] != "showSettings=1")) return null;
        return new Preferences((Keys)value, lines[1] == "showSettings=1");
    }

    internal static Preferences Load(string path) {
        if (!File.Exists(path) || new FileInfo(path).Length > 128) return null;
        return Parse(File.ReadAllText(path));
    }

    internal void Save(string path) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllText(tmp, Encode(), Encoding.ASCII);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        } finally {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
