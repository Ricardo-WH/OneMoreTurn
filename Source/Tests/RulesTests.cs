#if TEST
using System;
using System.IO;
using System.Xml;

namespace OneMoreTurn.Tests
{
    internal static class RulesTests
    {
        private static readonly DateTime Midnight = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Local);
        private static int checks;

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        private static void Hours()
        {
            // Includes weekdays, weekends and a year boundary.
            for (int day = -1; day < 6; day++)
            {
                var now = Midnight.AddDays(day);
                for (int hour = 0; hour < 24; hour++)
                {
                    var model = new Night();
                    model.Update(now.AddHours(hour), true);
                    bool active = hour == 23 || hour < 6;
                    Check(model.ShouldExit == !active && model.ClockVisible == active &&
                          model.PromptVisible == (hour < 6), "Daily schedule " + day + "/" + hour);
                }
            }

            var n = new Night();
            n.Update(Midnight.AddHours(-1).AddTicks(-1), true);
            Check(n.ShouldExit, "22:59:59 must be inactive");
            n.Update(Midnight.AddHours(-1), false);
            Check(!n.ShouldExit && !n.ClockVisible && !n.PromptVisible, "23:00 wait for game");
            n.Update(Midnight.AddTicks(-1), true);
            Check(n.ClockVisible && !n.PromptVisible, "Clock only before midnight");
            n.Update(Midnight, true);
            Check(n.PromptVisible && n.Seconds == 0, "Midnight starts with one click");
            n.Update(Midnight.AddHours(6).AddTicks(-1), true);
            Check(n.PromptVisible && n.Seconds == 355, "Last active slot");
            n.Begin(100);
            n.Update(Midnight.AddHours(6), true);
            Check(n.ShouldExit && !n.ClockVisible && !n.PromptVisible && !n.Pressed,
                  "06:00 always exits, even during a hold");
        }

        private static void EverySlot()
        {
            var n = new Night();
            for (int minutes = 0; minutes < 360; minutes += 5)
            {
                DateTime when = Midnight.AddMinutes(minutes);
                n.Update(when, true);
                Check(n.PromptVisible && n.Seconds == minutes && n.CurrentSlot == when,
                      "Missing or incorrect slot " + minutes);
                long t = 9000000000L + minutes * 60000L;
                Check(!n.Advance(t, true), "Unsolicited mouse up");
                n.Begin(t);
                if (minutes == 0)
                {
                    Check(!n.Advance(t, false) && n.PromptVisible, "Midnight needs mouse up");
                    Check(n.Advance(t + 30, true), "Midnight click failed");
                }
                else
                {
                    long end = t + minutes * 1000L;
                    Check(n.Remaining(end - 1) == 1 && !n.Advance(end - 1, false), "Too early");
                    Check(n.Advance(end, false), "Hold never completed");
                }
                Check(!n.PromptVisible && !n.Pressed && n.ClockVisible, "Dismissal state");
                n.Update(when.AddMinutes(5).AddTicks(-1), true);
                Check(!n.PromptVisible, "Reminder repeated within slot");
            }
        }

        private static void GameTransitions()
        {
            var n = new Night();
            var t = Midnight.AddMinutes(7);
            n.Update(t, false);
            n.Begin(0);
            Check(!n.Pressed && !n.PromptVisible && !n.ClockVisible && !n.ShouldExit, "No game");
            n.Update(t, true);
            Check(n.PromptVisible && n.Seconds == 5 && n.ClockVisible, "Started mid-slot");
            n.Begin(300);
            n.Update(t.AddSeconds(2), false);
            Check(!n.Pressed && !n.ClockVisible && !n.PromptVisible, "Exit while holding");
            n.Update(t.AddSeconds(5), true);
            Check(n.PromptVisible && n.Remaining(5300) == 5000, "New game starts a fresh hold");
            n.Begin(5300);
            Check(n.Advance(10300, true), "Mouse up exactly at deadline");
            n.Update(t.AddMinutes(1), false);
            n.Update(t.AddMinutes(2), true);
            Check(!n.PromptVisible && n.ClockVisible, "No duplicate after game switch");
            n.Update(Midnight.AddMinutes(10), true);
            Check(n.PromptVisible && n.Seconds == 10, "Next wall-clock slot");
            n.Update(Midnight.AddMinutes(98), true);
            Check(n.PromptVisible && n.Seconds == 95, "Missed slots are not queued");
            n.Update(t.AddDays(1), true);
            Check(n.PromptVisible && n.Seconds == 5, "Acknowledgement is date-specific");
        }

        private static void Hold()
        {
            var n = new Night();
            n.Update(Midnight.AddMinutes(10), true);
            n.Begin(0);
            Check(!n.Advance(9999, true) && !n.Pressed && n.Remaining(9999) == 10000,
                  "Early release resets progress");
            n.Begin(10000);
            n.Begin(12000);
            Check(n.Remaining(13500) == 6500, "Repeated mouse down must not delay completion");
            n.Cancel();
            Check(!n.Pressed && n.Remaining(24000) == 10000, "Cancelled press loses progress");
            n.Update(Midnight.AddMinutes(15).AddSeconds(-1), true);
            n.Begin(25000);
            n.Update(Midnight.AddMinutes(15), true);
            Check(n.Seconds == 10 && n.Remaining(26000) == 9000, "Duration locked during hold");
            n.Cancel();
            Check(n.Seconds == 15 && !n.Pressed, "Next press uses current slot");
            n.Update(Midnight.AddMinutes(305), true);
            n.Begin(30000);
            n.Update(Midnight.AddMinutes(310), true);
            Check(n.Seconds == 305 && n.Advance(335000, false), "Hold longer than five minutes");
            n.Update(Midnight.AddMinutes(310).AddSeconds(6), true);
            Check(!n.PromptVisible, "No stacked reminder after crossing a boundary");
        }

        private static void Names()
        {
            foreach (string name in new[] { "Victoria3.exe", "victoria3", "WARHAMMER3.EXE", "cod",
                                            "COD.exe", "cod22-cod", "sp23-cod.exe", "cod24-cod" })
                Check(GameNames.IsGame(name), "Unmatched game " + name);
            foreach (string name in new[] { null, "", " ", "Codex", "code.exe", "codhelper",
                "cod.exe.exe", "dowser.exe", "Warhammer2", "Warhammer3Launcher", "Victoria3-backup" })
                Check(!GameNames.IsGame(name), "False positive " + name);
        }

        private static void TaskDefinition()
        {
            const string sid = "S-1-5-21-1000-2000-3000-1001";
            string exe = Path.GetFullPath(Path.Combine("Games & Tools", "游戏", "OneMoreTurn.exe"));
            var xml = new XmlDocument { XmlResolver = null };
            xml.LoadXml(Schedule.TaskXml(sid, exe, Midnight.AddHours(18)));
            var ns = new XmlNamespaceManager(xml.NameTable);
            ns.AddNamespace("s", "http://schemas.microsoft.com/windows/2004/02/mit/task");
            Func<string, string> value = path => xml.SelectSingleNode("/s:Task/" + path, ns)?.InnerText;
            Check(value("s:Triggers/s:CalendarTrigger/s:StartBoundary") == "2027-01-01T23:00:00",
                  "Local daily trigger must start at 23:00");
            Check(value("s:Triggers/s:CalendarTrigger/s:ScheduleByDay/s:DaysInterval") == "1",
                  "Trigger must repeat every day");
            Check(value("s:Triggers/s:LogonTrigger/s:UserId") == sid, "Login trigger");
            Check(value("s:Principals/s:Principal/s:UserId") == sid &&
                  value("s:Principals/s:Principal/s:LogonType") == "InteractiveToken" &&
                  value("s:Principals/s:Principal/s:RunLevel") == "LeastPrivilege", "Current user only");
            Check(value("s:Settings/s:MultipleInstancesPolicy") == "IgnoreNew" &&
                  value("s:Settings/s:StartWhenAvailable") == "true", "Single instance and catch-up");
            Check(value("s:Settings/s:WakeToRun") == "false", "Do not wake a sleeping PC");
            Check(value("s:Actions/s:Exec/s:Command") == exe &&
                  value("s:Actions/s:Exec/s:WorkingDirectory") == Path.GetDirectoryName(exe),
                  "Paths with spaces, ampersand and Chinese characters must round-trip");
        }

        private static void Placement()
        {
            int[] widths = { 1920, 2560, 3440, 3840, 5120 };
            foreach (int width in widths)
            foreach (int left in new[] { -width, 0, 1920 })
            foreach (int scale in new[] { 100, 125, 150, 175, 200 })
            {
                int w = Layout.ClockWidth * scale / 100;
                int h = Layout.ClockHeight * scale / 100;
                int x = Layout.Horizontal(left, width, w);
                int y = Layout.Vertical(-120, 1440, h, false);
                Check(Math.Abs(2 * (x - left) + w - width) <= 1, "Clock horizontal center");
                Check(y == -120 + 8 * scale / 100, "Clock top inset and DPI");
                Check(x >= left && x + w <= left + width && y + h < 1320, "Clock on screen");
                Check(Layout.Vertical(-120, 1440, 314, true) == 443, "Prompt remains centered");
            }
            Check(Layout.Horizontal(0, 3440, Layout.ClockWidth) == 1628, "3440px ultrawide");
            Check(Layout.Horizontal(0, 5120, Layout.ClockWidth) == 2468, "5120px ultrawide");
            Check(Layout.ClockFont == 28 && Layout.TrialSeconds == 60, "Readability and preview");
        }

        public static int Main()
        {
            Hours();
            EverySlot();
            GameTransitions();
            Hold();
            Names();
            TaskDefinition();
            Placement();
            Console.WriteLine("Passed {0} checks.", checks);
            return 0;
        }
    }
}
#endif
