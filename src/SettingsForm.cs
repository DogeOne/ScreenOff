using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class SettingsForm : Form {
    readonly Button capture, save, start;
    readonly Label hint, backup;
    readonly CheckBox always;
    readonly string file;
    readonly Color ink = Color.FromArgb(27, 36, 60);
    readonly Color muted = Color.FromArgb(79, 92, 119);
    readonly Color blue = Color.FromArgb(44, 79, 199);
    readonly Color pale = Color.FromArgb(235, 240, 255);
    readonly Color error = Color.FromArgb(175, 49, 49);
    readonly Font heading, bold, shortcutFont;
    Keys choice;
    bool listening, available;
    internal Preferences Selected { get; private set; }
    internal bool StartNow { get; private set; }

    static string T(string zh, string en) { return Ui.T(zh, en); }

    Label Caption(string text, int x, int y, int width, int height, Font font, Color color) {
        Label label = new Label {
            Text = text, Font = font, ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false,
            Bounds = new Rectangle(x, y, width, height)
        };
        Controls.Add(label);
        return label;
    }

    Button ActionButton(string text, int x, int y, int width, int height, Color bg, Color fg) {
        Button button = new Button {
            Text = text, FlatStyle = FlatStyle.Flat, BackColor = bg, ForeColor = fg,
            Font = bold, Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
            Bounds = new Rectangle(x, y, width, height)
        };
        button.FlatAppearance.BorderSize = 0;
        Controls.Add(button);
        return button;
    }

    internal SettingsForm(Preferences current, string path, Icon icon) {
        file = path;
        Text = T("一键熄屏 · 设置", "ScreenOff · Settings");
        if (icon != null) Icon = icon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        string family = Ui.Chinese ? "Microsoft YaHei UI" : "Segoe UI";
        Font = new Font(family, 10);
        heading = new Font(family, 17, FontStyle.Bold);
        bold = new Font(family, 10, FontStyle.Bold);
        shortcutFont = new Font("Segoe UI", 14, FontStyle.Bold);
        ClientSize = new Size(484, 408);
        if (icon != null) {
            var moon = new PictureBox { Bounds = new Rectangle(24, 25, 48, 48), SizeMode = PictureBoxSizeMode.Zoom };
            moon.Image = icon.ToBitmap();
            moon.Disposed += delegate { moon.Image.Dispose(); };
            Controls.Add(moon);
        }
        Caption(Ui.Title, 86, 17, 370, 36, heading, ink);
        Caption(T("关闭所有屏幕，电脑继续运行。桌面仍可操作。",
                  "All displays off. The PC stays awake and unlocked."), 87, 51, 382, 27, Font, muted);
        Caption(T("退出熄屏的快捷键", "Restore shortcut"), 24, 96, 250, 26, bold, ink);
        var reset = ActionButton(T("恢复默认", "Reset"), 350, 93, 108, 30, Color.White, blue);
        capture = ActionButton("", 26, 130, 432, 54, pale, blue);
        capture.Font = shortcutFont;
        capture.AccessibleName = T("更改退出快捷键", "Change restore shortcut");
        capture.Click += delegate { BeginCapture(); };
        reset.Click += delegate { Choose(Shortcut.Default); };
        hint = Caption("", 24, 188, 436, 44, Font, muted);
        backup = Caption("", 24, 231, 436, 26, Font, muted);
        always = new CheckBox {
            Text = T("每次启动先显示设置", "Show settings on every launch"),
            Bounds = new Rectangle(28, 272, 426, 26), ForeColor = ink, Checked = current != null && current.Ask
        };
        Controls.Add(always);
        Caption(T("按住 Shift 再启动，随时可以改键。", "Hold Shift when opening the app to change this later."),
                24, 300, 438, 26, Font, muted);
        save = ActionButton(T("仅保存", "Save only"), 26, 345, 153, 42, Color.FromArgb(239,242,247), ink);
        start = ActionButton(T("保存并熄屏", "Save and turn off displays"), 191, 345, 267, 42, blue, Color.White);
        save.Click += delegate { Commit(false); };
        start.Click += delegate { Commit(true); };
        capture.TabIndex = 0;
        reset.TabIndex = 1;
        always.TabIndex = 2;
        save.TabIndex = 3;
        start.TabIndex = 4;
        choice = current == null ? Shortcut.Default : current.Key;
        Shown += delegate { Choose(choice); };
        Deactivate += delegate { if (listening) Choose(choice); };
        ResumeLayout(true);
    }

    internal void BeginCapture() {
        listening = true;
        capture.Text = T("请按下新快捷键", "Press the new shortcut");
        capture.Font = bold;
        hint.ForeColor = muted;
        hint.Text = Shortcut.Invalid;
        save.Enabled = start.Enabled = false;
    }

    internal void Choose(Keys value) {
        listening = false;
        choice = value;
        capture.Font = shortcutFont;
        capture.Text = Shortcut.Label(value);
        available = Shortcut.Available(Handle, choice);
        hint.Text = available ? T("点击上方按键即可更改。", "Click the shortcut above to change it.")
                              : Shortcut.Conflict(choice);
        Keys alternate = Keys.None;
        foreach (var key in new[] { Shortcut.Backup, Shortcut.Alternative }) {
            if (key != choice && Shortcut.Available(Handle, key)) { alternate = key; break; }
        }
        if (alternate == Keys.None) {
            available = false;
            backup.Text = T("两个备用键都不可用，请先释放一个。", "Both backup shortcuts are unavailable.");
        } else backup.Text = T("备用恢复键    ", "Backup shortcut    ") + Shortcut.Label(alternate);
        hint.ForeColor = available ? muted : error;
        backup.ForeColor = alternate == Keys.None ? error : muted;
        save.Enabled = start.Enabled = available;
    }

    internal bool AcceptKey(Keys key) {
        if (!listening) return false;
        if (Shortcut.IsModifier(key)) return true;
        if ((key & Keys.KeyCode) == Keys.Tab) { Choose(choice); return false; }
        if (!Shortcut.Valid(key) || Win.WindowsKey) {
            hint.Text = Shortcut.Invalid;
            hint.ForeColor = error;
            return true;
        }
        Choose(key);
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (AcceptKey(keyData)) return true;
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal void Commit(bool run) {
        if (listening) return;
        Choose(choice);
        if (!available) return;
        var settings = new Preferences(choice, always.Checked);
        try { settings.Save(file); }
        catch (Exception e) {
            MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Selected = settings;
        StartNow = run;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if (disposing) {
            if (heading != null) heading.Dispose();
            if (bold != null) bold.Dispose();
            if (shortcutFont != null) shortcutFont.Dispose();
        }
    }
}
