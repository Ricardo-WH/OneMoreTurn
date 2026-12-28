using System;
using System.Collections.Generic;

namespace OneMoreTurn
{
    public static class GameNames
    {
        // Exact basenames only. Never match a generic launcher or a prefix such as "cod*".
        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "victoria3", "victoria3_win_console", "Warhammer3",
            "cod", "cod22-cod", "cod23-cod", "cod24-cod", "cod25-cod",
            "sp22-cod", "sp23-cod", "sp24-cod", "sp25-cod",
            "ModernWarfare", "BlackOpsColdWar", "BlackOps3", "BlackOps4",
            "BlackOps", "BlackOpsMP", "iw3sp", "iw3mp", "iw4sp", "iw4mp",
            "iw5sp", "iw5mp", "t6sp", "t6mp", "t6zm"
        };

        public static bool IsGame(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return false;
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return Names.Contains(name);
        }
    }

    // Screen and window dimensions are in physical pixels after DPI scaling.
    public static class Layout
    {
        public const int ClockWidth = 184;
        public const int ClockHeight = 48;
        public const int ClockFont = 28;
        public const int TrialSeconds = 60;

        public static int Horizontal(int left, int available, int width)
        {
            return left + Math.Max(0, (available - width) / 2);
        }
        public static int Vertical(int top, int available, int height, bool isPrompt)
        {
            int free = Math.Max(0, available - height);
            return top + (isPrompt ? free / 2 : Math.Min(free, Math.Max(1, height / 6)));
        }
    }

    // A local wall clock controls the schedule. A monotonic clock measures a single press.
    public sealed class Night
    {
        public const int Start = 23;
        public const int End = 6;
        public const int Step = 5;
        public static bool InHours(DateTime local) { return local.Hour >= Start || local.Hour < End; }
        public static bool Overdue(DateTime local) { return local.Hour < End; }
        public static DateTime Slot(DateTime local)
        {
            return local.Date.AddMinutes(local.Hour * 60 + local.Minute / Step * Step);
        }

        public bool ShouldExit { get; private set; }
        public bool ClockVisible { get; private set; }
        public bool PromptVisible { get; private set; }
        public bool Pressed { get; private set; }
        public int Seconds { get; private set; }
        public DateTime CurrentSlot { get; private set; }
        private DateTime acknowledged = DateTime.MinValue;
        private long started;

        public void Update(DateTime now, bool playing)
        {
            ShouldExit = !InHours(now);
            ClockVisible = !ShouldExit && playing;
            CurrentSlot = Slot(now);
            PromptVisible = ClockVisible && Overdue(now) && acknowledged != CurrentSlot;
            if (!PromptVisible) Pressed = false;
            // A press spanning a five-minute boundary keeps its original duration.
            // An unattended reminder is updated in place, never stacked.
            if (!Pressed) Seconds = PromptVisible ? (int)CurrentSlot.TimeOfDay.TotalMinutes : 0;
        }

        public void Begin(long milliseconds)
        {
            if (!PromptVisible || Pressed) return;
            Pressed = true;
            started = milliseconds;
        }

        public long Remaining(long milliseconds)
        {
            long full = Seconds * 1000L;
            return Pressed ? Math.Max(0, full - Math.Max(0, milliseconds - started)) : full;
        }

        public void Cancel()
        {
            Pressed = false;
            if (PromptVisible) Seconds = (int)CurrentSlot.TimeOfDay.TotalMinutes;
        }

        // A zero-second reminder needs a deliberate click (down followed by up).
        public bool Advance(long milliseconds, bool released)
        {
            if (!Pressed) return false;
            if ((Seconds > 0 || released) && Remaining(milliseconds) == 0)
            {
                Pressed = false;
                acknowledged = CurrentSlot;
                PromptVisible = false;
                return true;
            }
            if (released) Cancel();
            return false;
        }
    }
}
