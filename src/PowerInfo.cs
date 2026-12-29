using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class PowerInfo {
    const int SystemPowerCapabilities = 4;

    // WinNT.h SYSTEM_POWER_CAPABILITIES has the same layout on x86 and x64.
    [StructLayout(LayoutKind.Explicit, Size = 76)]
    struct Capabilities {
        [FieldOffset(20)] public byte AoAc;
    }

    [DllImport("powrprof.dll")]
    static extern int CallNtPowerInformation(int level, IntPtr input, uint inputSize, out Capabilities output, uint size);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadACValueIndex(IntPtr root, IntPtr scheme, ref Guid group, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr scheme, ref Guid group, ref Guid setting, out uint value);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr memory);

    static bool ModernStandby() {
        try {
            Capabilities caps;
            return CallNtPowerInformation(SystemPowerCapabilities, IntPtr.Zero, 0, out caps,
                (uint)Marshal.SizeOf(typeof(Capabilities))) == 0 && caps.AoAc != 0;
        } catch (Exception) { return false; }
    }

    static uint? SleepSeconds(bool pluggedIn) {
        IntPtr scheme;
        if (PowerGetActiveScheme(IntPtr.Zero, out scheme) != 0 || scheme == IntPtr.Zero) return null;
        try {
            Guid sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
            Guid standbyIdle = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");
            uint seconds;
            uint result = pluggedIn
                ? PowerReadACValueIndex(IntPtr.Zero, scheme, ref sleep, ref standbyIdle, out seconds)
                : PowerReadDCValueIndex(IntPtr.Zero, scheme, ref sleep, ref standbyIdle, out seconds);
            return result == 0 ? (uint?)seconds : null;
        } finally { LocalFree(scheme); }
    }

    internal static string Current() {
        try {
            PowerLineStatus line = SystemInformation.PowerStatus.PowerLineStatus;
            if (line == PowerLineStatus.Online || line == PowerLineStatus.Offline) {
                uint? seconds = SleepSeconds(line == PowerLineStatus.Online);
                bool modern = line == PowerLineStatus.Offline && seconds > 0 && ModernStandby();
                return Format(line, seconds, modern, Ui.Chinese);
            }
        } catch (Exception) { /* Power information is optional. */ }
        return Format(PowerLineStatus.Unknown, null, false, Ui.Chinese);
    }

    internal static string Format(PowerLineStatus line, uint? seconds, bool modern, bool zh) {
        if (!seconds.HasValue || (line != PowerLineStatus.Online && line != PowerLineStatus.Offline))
            return zh ? "电源设置由 Windows 管理，本程序不会修改电源计划。"
                      : "Windows manages power settings. ScreenOff leaves your plan unchanged.";
        bool ac = line == PowerLineStatus.Online;
        string source = ac ? (zh ? "已接电" : "Plugged in") : (zh ? "使用电池" : "On battery");
        string summary = zh ? "当前电源：" + source + " · 系统睡眠：" : source + " · Sleep after ";
        uint value = seconds.Value;
        if (value == 0) return zh ? summary + "从不" : source + " · Sleep: Never";
        if (value % 3600 == 0) summary += (value / 3600) + (zh ? " 小时" : " hr");
        else if (value % 60 == 0) summary += (value / 60) + (zh ? " 分钟" : " min");
        else summary += value + (zh ? " 秒" : " sec");

        if (ac) return summary + (zh ? "\n熄屏期间会请求 Windows 阻止空闲睡眠。" : "\nScreenOff requests that Windows stay awake.");
        if (modern) return summary + (zh ? "\n长任务建议插电或将睡眠设为“从不”。" : "\nFor long tasks, plug in or set sleep to Never.");
        return summary + (zh ? "\n长任务建议插电。" : "\nPlug in for long tasks.");
    }
}
