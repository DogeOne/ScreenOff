using System;
using System.Collections.Generic;

// Explicit OFF -> ON edges drive retries. All times are monotonic milliseconds.
// A quiet or unresponsive display must never receive periodic power commands.
internal sealed class Policy {
    const int StartupDelay = 1500, MinInterval = 450, QuietPeriod = 1500;
    const int ShortWindow = 12000, LongWindow = 120000;
    readonly Queue<long> wakes = new Queue<long>();
    long due = -1, last = -10000, offSince = -1;
    int state = -1, pressure;
    bool started, settling;

    // The switch thread also checks these before acting on queued work.
    volatile bool paused;
    volatile string stopReason;
    internal string StopReason { get { return stopReason; } }
    internal bool CanTurnOff { get { return !paused && stopReason == null; } }
    internal bool ShouldWake {
        get {
            string reason = stopReason;
            return !paused && (reason == "shortcut" || reason == "backup" || reason == "tray" || reason == "restore");
        }
    }
    internal int Requests { get; private set; }

    internal void Start(long now) {
        if (started || !CanTurnOff) return;
        started = true;
        due = now + StartupDelay;
    }

    // Lock is one-way. Unlock ends this session instead of restarting it.
    internal void Pause() {
        paused = true;
        due = -1;
    }

    internal void Stop(string reason) {
        if (stopReason == null) stopReason = reason;
        due = -1;
    }

    internal bool State(int value, long now, bool fresh) {
        if (!CanTurnOff || (value != 0 && value != 1) || value == state) return false;
        int previous = state;
        state = value;
        if (!started) return false;
        if (value == 0) {
            // The session might already be dark when startup notifications arrive.
            due = -1;
            offSince = now;
            settling = false;
            return false;
        }
        if (previous != 0 || offSince < 0) return false;
        long quiet = now - offSince;
        offSince = -1;
        if (quiet >= ShortWindow) {
            wakes.Clear();
            pressure = 0;
        }
        while (wakes.Count != 0 && wakes.Peek() <= now - LongWindow) wakes.Dequeue();
        wakes.Enqueue(now);
        int burst = 0;
        foreach (long when in wakes) if (when > now - ShortWindow) burst++;

        // Retry isolated wakes promptly. Back off under sustained contention without
        // treating a wake as the user's request to stop the session.
        if (burst >= 6 || wakes.Count >= 11 || (pressure > 0 && quiet < 1800)) {
            pressure = Math.Min(5, pressure + 1);
            due = now + (1800L << (pressure - 1));
            settling = fresh;
        } else {
            pressure = 0;
            due = Math.Max(now, last + MinInterval);
            settling = false;
        }
        return true;
    }

    internal bool Due(long now, uint idleMs = uint.MaxValue) {
        if (!CanTurnOff || due < 0 || now < due) return false;
        if (settling && idleMs < QuietPeriod) {
            due = now + (QuietPeriod - idleMs);
            return false;
        }
        due = -1;
        settling = false;
        if (state == 0) return false;
        Requests++;
        last = now;
        return true;
    }

    internal int Wait(long now) {
        return due < 0 || !CanTurnOff ? -1 : (int)Math.Max(1, due - now);
    }
}
