using System;
using System.IO;
using System.Linq;

namespace PixelDay
{
    // Compile together with Model.cs. Test files stay in a unique local folder.
    static class ModelTests
    {
        static int checks;
        static readonly DateTime Fri = new DateTime(2026, 12, 18);

        static void Check(bool ok, string description)
        {
            if (!ok) throw new Exception(description);
            checks++;
        }

        static void FirstWeek()
        {
            var p = new Planner();
            Check(double.IsNaN(p.Top) && double.IsNaN(p.Left) && !p.Folded, "Default window placement");
            p.Tick(Fri);
            Check(!p.ShouldShowWeek(Fri) && p.DueCount(Fri) == 0, "Blank first launch on Friday");
            p.Add("Weekend", Fri.AddDays(1), true);
            Check(!p.ShouldShowWeek(Fri), "No future tasks in first report");
            p.Add("Today", Fri, false);
            Check(p.ShouldShowWeek(Fri), "First Friday can show a non-empty report");
            for (int delta = 1; delta <= 6; delta++)
            {
                var test = new Planner();
                DateTime day = Fri.AddDays(delta);
                test.Tick(day);
                test.Add("Task", day, false);
                Check(!test.ShouldShowWeek(day), "No auto-popup before first Friday");
                Check(test.LastFriday(day) == Fri, "LastFriday " + day);
                var report = test.CurrentWeek(day);
                Check(report.Start == Fri.AddDays(delta <= 2 ? -4 : 3), "Monday boundary");
                Check(report.End == (delta <= 2 ? Fri : day), "Current week through today, or Friday on weekends");
                Check(report.Open == (delta <= 2 ? 0 : 1), "Current report excludes weekend additions");
                if (delta > 2) Check(test.Week(day).End == day, "First work week preview");
            }
        }

        static void Actions()
        {
            var p = new Planner();
            p.Tick(Fri.AddDays(-4));
            bool invalid = false;
            try { p.Add("  \t ", Fri, false); } catch (ArgumentException) { invalid = true; }
            Check(invalid, "Blank text rejected");
            var a = p.Add("  Понедельник 🌱  ", Fri.AddDays(-4).AddHours(13), true);
            var b = p.Add("Пятница", Fri, false);
            var c = p.Add("Будущее", Fri.AddDays(10), true);
            Check(a.Text == "Понедельник 🌱" && a.Important && a.Day == Fri.AddDays(-4), "Text, priority, date");
            Check(p.DueCount(Fri.AddDays(-2)) == 1 && p.DueCount(Fri) == 2, "Overdue and current, no future");
            p.Delete(b);
            Check(p.Items.Count == 2 && p.DoneOn(Fri) == 0, "Delete not counted");
            p.Undo(b, null);
            p.Undo(b, null);
            Check(p.Items.SequenceEqual(new [] { a, b, c }), "Undo restores position once");
            p.Complete(a, Fri.AddHours(11));
            p.Complete(a, Fri.AddHours(12));
            Check(p.Items.Count == 2 && p.DoneOn(Fri) == 1, "Double click counted once");
            p.Undo(a, Fri.AddHours(11));
            Check(p.DoneOn(Fri) == 0 && p.Items[0] == a, "Undo completion");
            p.Complete(a, Fri.AddHours(23).AddMinutes(59));
            p.Tick(Fri.AddDays(1));
            p.Undo(a, Fri);
            Check(p.Week(Fri.AddDays(1)).Open == 2 && p.Week(Fri.AddDays(1)).Done == 0, "Undo across midnight");
            var deleted = new Planner();
            deleted.Tick(Fri);
            var item = deleted.Add("Deleted", Fri, false);
            deleted.Delete(item);
            deleted.Tick(Fri.AddDays(1));
            deleted.Undo(item, null);
            Check(deleted.Week(Fri.AddDays(1)).Open == 1, "Undo deletion across midnight");
            deleted.Delete(item);
            deleted.Undo(item, null);
            Check(deleted.Week(Fri.AddDays(1)).Open == 1, "Weekend undo does not change frozen report");
        }

        static void Weeks()
        {
            var p = new Planner();
            DateTime sat = Fri.AddDays(-6);
            DateTime mon = Fri.AddDays(-4);
            p.Tick(sat);
            p.Complete(p.Add("Sat", sat, false), sat);
            p.Complete(p.Add("Sun", mon.AddDays(-1), false), mon.AddDays(-1));
            var old = p.Add("Long overdue", sat.AddDays(-12), false);
            p.Complete(p.Add("Mon", mon, false), mon);
            p.Add("Fri", Fri, false);
            p.Add("Weekend", Fri.AddDays(1), false);
            p.Tick(Fri.AddDays(-1));
            Check(p.CurrentWeek(Fri.AddDays(-1)).Done == 1 && p.CurrentWeek(Fri.AddDays(-1)).Open == 1,
                "Monday to Thursday excludes weekend completions and future tasks");
            p.Tick(Fri);
            Check(p.ShouldShowWeek(Fri), "Friday popup");
            var report = p.Week(Fri);
            Check(report.Start == mon && report.End == Fri && report.Done == 1 && report.Open == 2, "Friday period");
            p.Complete(p.Add("Extra", Fri, false), Fri.AddHours(17));
            Check(p.Week(Fri).Done == 2 && p.Week(Fri).Open == 2, "Friday live update");
            p.DismissedFriday = p.LastFriday(Fri);
            var weekend = Fri.AddDays(1);
            p.Tick(weekend);
            p.Complete(old, weekend);
            Check(p.DoneOn(weekend) == 1, "Weekend day progress");
            Check(p.CurrentWeek(weekend).Done == 2 && p.CurrentWeek(weekend).Open == 2, "Frozen weekend report");
            Check(!p.ShouldShowWeek(weekend), "Dismiss persists");
            var nextMon = Fri.AddDays(3);
            p.Tick(nextMon);
            Check(p.CurrentWeek(nextMon).Done == 0 && p.CurrentWeek(nextMon).Open == 2, "Monday reset with carryover");
            p.Complete(p.Items[0], nextMon);
            Check(p.Week(nextMon).Done == 2 && p.Week(nextMon).Open == 2, "Prior Friday snapshot until new Friday");
            p.Tick(Fri.AddDays(7));
            Check(p.ShouldShowWeek(Fri.AddDays(7)) && p.Week(Fri.AddDays(7)).Done == 1 &&
                p.Week(Fri.AddDays(7)).Open == 1, "Next week's summary");
            p.Tick(Fri.AddDays(26));
            Check(p.Week(Fri.AddDays(26)).End == Fri.AddDays(21) && p.Week(Fri.AddDays(26)).Done == 0 &&
                p.Week(Fri.AddDays(26)).Open == 1 && p.Counts.Count == 0, "Skipped multiple weeks, bounded counts");
        }

        static void WindowSizes(string dir)
        {
            string path = Path.Combine(dir, "planner.xml.size");
            var p = Planner.Load(path);
            Check(p.WindowWidth == 344 && p.WindowHeight == 0, "Default window size");
            const string legacy = "<Planner><Items><Entry><Id>123</Id><Text>Моя задача</Text>" +
                "<Day>2026-12-18T00:00:00</Day><Important>true</Important></Entry></Items>" +
                "<Left>-23.5</Left><Top>125</Top><Folded>true</Folded></Planner>";
            File.WriteAllText(path, legacy);
            p = Planner.Load(path);
            Check(p.WindowWidth == 344 && p.WindowHeight == 0 && p.Left == -23.5 && p.Folded &&
                p.Items.Single().Text == "Моя задача", "Load earlier schema with no size fields");
            p.WindowWidth = 405.25;
            p.WindowHeight = 519.5;
            p.Save(path);
            var loaded = Planner.Load(path);
            Check(loaded.WindowWidth == 405.25 && loaded.WindowHeight == 519.5 &&
                loaded.Items.Single().Important, "Fractional DIP sizes survive restart");
            string xml = File.ReadAllText(path);
            foreach (string value in new[] { "NaN", "INF", "-INF", "-1", "0", "10001", "oops", "" })
            {
                File.WriteAllText(path, xml.Replace("405.25", value).Replace("519.5", value));
                loaded = Planner.Load(path);
                Check(!loaded.RecoveredFromBackup && loaded.Items.Single().Id == "123" &&
                    loaded.WindowWidth == 344 && loaded.WindowHeight == 0, "Ignore invalid window size " + value);
            }
            File.WriteAllText(path, xml.Replace("405.25", "10000").Replace("519.5", "bad"));
            loaded = Planner.Load(path);
            Check(loaded.WindowWidth == 10000 && loaded.WindowHeight == 0, "Independent dimension fallback");
            loaded.Save(path);
            Check(Planner.Load(path).WindowHeight == 0, "Automatic height survives restart");
        }

        static void Storage(string dir)
        {
            var path = Path.Combine(dir, "planner.xml");
            var monday = Fri.AddDays(-4);
            var p = Planner.Load(path);
            p.Tick(monday);
            p.Left = -123.5; p.Top = 93.25; p.Folded = true;
            var due = p.Add("Встреча <&> 🐱", Fri, true);
            p.Complete(p.Add("PrivateText", monday, false), monday);
            p.Add("Weekend", Fri.AddDays(1), false);
            p.Save(path);
            Check(!File.ReadAllText(path).Contains("PrivateText"), "No completed text stored");
            var q = Planner.Load(path);
            Check(q.Left == p.Left && q.Top == p.Top && q.Folded, "Window state");
            Check(q.Items[0].Text == due.Text && q.Items[0].Id == due.Id && q.Items[0].Important, "Unicode round trip");
            DateTime thursday = Fri.AddDays(6);
            q.Tick(thursday);
            Check(q.ShouldShowWeek(thursday) && q.Week(thursday).Done == 1 && q.Week(thursday).Open == 1,
                "Missed Friday reconstructed before pruning Monday");
            q.Complete(q.Items[0], thursday);
            q.DismissedFriday = q.LastFriday(thursday);
            q.Save(path);
            q = Planner.Load(path);
            Check(!q.ShouldShowWeek(thursday) && q.Week(thursday).Open == 1 && q.Week(thursday).Done == 1,
                "Frozen report and dismissal round trip");
            q.Save(path);
            File.WriteAllText(path, "<broken>");
            var restored = Planner.Load(path);
            Check(restored.RecoveredFromBackup && restored.Items.Count == 1, "Backup restored");
            restored.Save(path);
            Check(!restored.RecoveredFromBackup && Directory.GetFiles(dir, "*.damaged-*").Length == 1 &&
                Planner.Load(path).Items.Count == 1, "Original preserved after recovery");
            File.WriteAllText(path, "<Planner />");
            Check(Planner.Load(path).RecoveredFromBackup, "Incomplete XML cannot erase previous tasks");
            File.WriteAllText(path, "broken");
            File.WriteAllText(path + ".bak", "broken too");
            bool error = false;
            try { Planner.Load(path); } catch (InvalidDataException) { error = true; }
            Check(error && File.ReadAllText(path) == "broken", "Double corruption leaves originals");
        }

        static void Main()
        {
            FirstWeek();
            Actions();
            Weeks();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "model-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try { WindowSizes(dir); Storage(dir); }
            finally
            {
                foreach (string file in Directory.GetFiles(dir, "planner.xml*")) File.Delete(file);
                Directory.Delete(dir);
            }
            Console.WriteLine("Passed {0} checks.", checks);
        }
    }
}
