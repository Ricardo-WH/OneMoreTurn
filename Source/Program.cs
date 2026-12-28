using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

[assembly: AssemblyTitle("One More Turn")]
[assembly: AssemblyDescription("夜间游戏提醒")]
[assembly: AssemblyProduct("One More Turn")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace OneMoreTurn
{
    internal sealed class GameReminder
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string mode = args.Length == 0 ? "" : args[0];
            if (mode == "--enable" || mode == "--disable") return Schedule.Configure(mode == "--enable");
            if (mode == "--clock-test") return ClockTest();
            bool demo = mode == "--demo";
            if (!demo && !Night.InHours(DateTime.Now)) return 0;
            bool first;
            using (var gate = new Mutex(true, @"Local\OneMoreTurn.v1." + (demo ? "Preview" : "Live"), out first))
            {
                if (!first) return 0;
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var program = new GameReminder(demo);
                    app.Startup += delegate { program.Start(); };
                    app.SessionEnding += delegate { program.ending = true; };
                    return app.Run();
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        // Manual preview only. It never registers a task, changes the clock or opens a reminder.
        private static int ClockTest()
        {
            bool first;
            using (var gate = new Mutex(true, @"Local\OneMoreTurn.v1.ClockTest", out first))
            {
                if (!first) return 0;
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var overlay = new ClockWindow();
                    var watch = new Stopwatch();
                    var ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                    long last = -1;
                    Action draw = delegate
                    {
                        if (watch.Elapsed.TotalSeconds >= Layout.TrialSeconds)
                        {
                            ticker.Stop();
                            app.Shutdown();
                            return;
                        }
                        DateTime now = DateTime.Now;
                        long second = now.Ticks / TimeSpan.TicksPerSecond;
                        if (second == last) return;
                        last = second;
                        overlay.Display(now, false);
                        if (!overlay.IsVisible) overlay.Show();
                        Desktop.Place(overlay, IntPtr.Zero, false, true);
                    };
                    ticker.Tick += delegate { draw(); };
                    app.Startup += delegate { watch.Start(); draw(); ticker.Start(); };
                    return app.Run();
                }
                finally { gate.ReleaseMutex(); }
            }
        }

        private readonly bool preview;
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private readonly Night rules = new Night();
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
        private readonly ClockWindow clock = new ClockWindow();
        private readonly ReminderWindow panel;
        private readonly DateTime previewDay = DateTime.Today;
        private long previewStarted;
        private int previewStage = -1;
        private long lastSecond = -1;
        private bool playing, ending, refreshing;
        private IntPtr game;
        private DateTime presentedSlot = DateTime.MinValue;

        private DateTime Now()
        {
            if (!preview) return DateTime.Now;
            if (previewStage < 0)
            {
                long t = elapsed.ElapsedMilliseconds - previewStarted;
                if (t < 4000) return previewDay.AddMilliseconds(t - 4000);
                previewStage = 0;
                previewStarted = elapsed.ElapsedMilliseconds;
            }
            // Skip the wait between the three demonstrations, but never auto-acknowledge.
            return previewDay.AddMinutes(previewStage * 5).AddMilliseconds(
                Math.Min(299999L, elapsed.ElapsedMilliseconds - previewStarted));
        }

        private GameReminder(bool demo)
        {
            preview = demo;
            panel = new ReminderWindow(demo);
            panel.Closing += (sender, e) => { if (!ending && !preview) e.Cancel = true; };
            panel.Closed += delegate { if (preview && !ending) Exit(); };
            panel.PreviewKeyDown += (sender, e) =>
            {
                if (preview && e.Key == Key.Escape) { e.Handled = true; Exit(); }
            };
            panel.Pad.MouseLeftButtonDown += (sender, e) =>
            {
                e.Handled = true;
                Refresh();
                if (!rules.PromptVisible || !panel.IsVisible || ending) return;
                if (panel.Pad.CaptureMouse())
                {
                    rules.Begin(elapsed.ElapsedMilliseconds);
                    timer.Interval = TimeSpan.FromMilliseconds(32);
                    panel.DrawStatus(Now(), rules, elapsed.ElapsedMilliseconds);
                }
            };
            panel.Pad.MouseLeftButtonUp += (sender, e) =>
            {
                e.Handled = true;
                if (!rules.Pressed || ending) return;
                DateTime now = Now();
                rules.Update(now, playing);
                if (!panel.PointerInside()) rules.Cancel();
                if (rules.Advance(elapsed.ElapsedMilliseconds, true)) Acknowledged();
                Release();
                Refresh();
            };
            panel.Pad.LostMouseCapture += delegate { rules.Cancel(); };
            panel.Deactivated += delegate { Release(); };
            timer.Tick += delegate { Refresh(); };
        }

        private void Start()
        {
            previewStarted = elapsed.ElapsedMilliseconds;
            timer.Interval = TimeSpan.FromMilliseconds(200);
            timer.Start();
            Refresh();
        }

        private void Release()
        {
            rules.Cancel();
            if (panel.Pad.IsMouseCaptured) panel.Pad.ReleaseMouseCapture();
        }

        private void Acknowledged()
        {
            Release();
            panel.Hide();
            if (preview)
            {
                previewStarted = elapsed.ElapsedMilliseconds;
                if (++previewStage >= 3) Exit();
            }
        }

        private void Exit()
        {
            if (ending) return;
            ending = true;
            timer.Stop();
            Release();
            Application.Current.Shutdown();
        }

        private void Refresh()
        {
            if (ending || refreshing) return;
            refreshing = true;
            try
            {
                DateTime now = Now();
                if (!Night.InHours(now)) { Exit(); return; }
                long second = now.Ticks / TimeSpan.TicksPerSecond;
                bool scan = second != lastSecond;
                if (scan)
                {
                    lastSecond = second;
                    if (preview) playing = true;
                    else playing = Desktop.FindGame(out game);
                }
                rules.Update(now, playing);
                if (rules.ClockVisible)
                {
                    if (scan || !clock.IsVisible)
                    {
                        clock.Display(now, preview);
                        bool first = !clock.IsVisible;
                        if (first) clock.Show();
                        Desktop.Place(clock, game, false, true);
                    }
                }
                else if (clock.IsVisible) clock.Hide();

                if (!rules.PromptVisible)
                {
                    if (panel.IsVisible) { Release(); panel.Hide(); }
                    return;
                }

                if (rules.Pressed)
                {
                    if (!panel.Pad.IsMouseCaptured || Mouse.LeftButton != MouseButtonState.Pressed || !panel.PointerInside())
                        Release();
                    else if (rules.Advance(elapsed.ElapsedMilliseconds, false))
                    {
                        Acknowledged();
                        return;
                    }
                }

                bool announce = !panel.IsVisible || presentedSlot != rules.CurrentSlot;
                if (announce || scan || rules.Pressed || panel.WasPressed)
                    panel.DrawStatus(now, rules, elapsed.ElapsedMilliseconds);
                if (!panel.IsVisible) panel.Show();
                if (announce || scan)
                {
                    bool gameOnTop = game != IntPtr.Zero && game == Desktop.GetForegroundWindow();
                    Desktop.Place(panel, game, true, announce || gameOnTop);
                }
                if (announce)
                {
                    presentedSlot = rules.CurrentSlot;
                    if (!rules.Pressed) Desktop.RequestFocus(panel);
                }
            }
            finally
            {
                TimeSpan interval = TimeSpan.FromMilliseconds(rules.Pressed ? 32 : (playing ? 200 : 750));
                if (timer.Interval != interval) timer.Interval = interval;
                refreshing = false;
            }
        }
    }
}
