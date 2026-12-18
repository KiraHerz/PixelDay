using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace PixelDay
{
    public class Entry
    {
        public string Id, Text;
        public DateTime Day;
        public bool Important;
        internal int PreviousIndex = -1;
        internal DateTime RemovedOn;
    }

    public class WeekInfo
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public int Done { get; set; }
        public int Open { get; set; }
    }

    public class DailyCount
    {
        [XmlAttribute] public DateTime Day { get; set; }
        [XmlAttribute] public int Count { get; set; }
    }

    public class Planner
    {
        const double DefaultWidth = 344;
        public List<Entry> Items { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        [XmlIgnore] public double WindowWidth { get; set; }
        [XmlIgnore] public double WindowHeight { get; set; } // Zero selects automatic height.

        // A malformed size must not prevent the task list from loading.
        [XmlElement("WindowWidth")]
        public string StoredWidth
        {
            get { return XmlConvert.ToString(WindowWidth); }
            set { WindowWidth = ReadSize(value, DefaultWidth); }
        }

        [XmlElement("WindowHeight")]
        public string StoredHeight
        {
            get { return XmlConvert.ToString(WindowHeight); }
            set { WindowHeight = ReadSize(value, 0); }
        }

        static double ReadSize(string text, double fallback)
        {
            double size;
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out size)
                && size >= 1 && size <= 10000 ? size : fallback;
        }

        public bool Folded { get; set; }
        public DateTime DismissedFriday { get; set; }
        public DateTime FirstDay { get; set; }
        public List<DailyCount> Counts { get; set; }
        public WeekInfo FridayReport { get; set; }
        [XmlIgnore] public bool RecoveredFromBackup { get; private set; }
        DateTime activeDay;

        public Planner()
        {
            Items = new List<Entry>();
            Counts = new List<DailyCount>();
            Left = Top = double.NaN;
            WindowWidth = DefaultWidth;
        }

        // Use local calendar dates without UTC conversions at serialization time.
        static DateTime Date(DateTime value)
        {
            return DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified);
        }

        public Entry Add(string text, DateTime day, bool important)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Введите текст задачи.");
            var item = new Entry
            {
                Id = Guid.NewGuid().ToString("N"),
                Text = text.Trim(),
                Day = Date(day),
                Important = important
            };
            Items.Add(item);
            return item;
        }

        bool Remove(Entry item)
        {
            int index = Items.IndexOf(item);
            if (index < 0) return false;
            item.PreviousIndex = index;
            item.RemovedOn = activeDay;
            Items.RemoveAt(index);
            return true;
        }

        public void Delete(Entry item)
        {
            Remove(item);
        }

        public void Complete(Entry item, DateTime now)
        {
            Tick(now);
            if (!Remove(item)) return;
            DateTime day = Date(now);
            var count = Counts.Find(c => c.Day == day);
            if (count == null)
            {
                count = new DailyCount { Day = day };
                Counts.Add(count);
            }
            count.Count++;
        }

        public void Undo(Entry item, DateTime? completedOn)
        {
            if (item == null || Items.Any(e => e.Id == item.Id)) return;
            if (item.PreviousIndex >= 0 && item.PreviousIndex < Items.Count)
                Items.Insert(item.PreviousIndex, item);
            else Items.Add(item);
            // Undo can briefly remain available across Friday midnight.
            if (FridayReport != null && item.RemovedOn == FridayReport.End && item.Day.Date <= item.RemovedOn)
                FridayReport.Open++;
            if (!completedOn.HasValue) return;
            DateTime day = Date(completedOn.Value);
            var count = Counts.Find(c => c.Day == day);
            if (count != null && --count.Count == 0) Counts.Remove(count);
            if (FridayReport != null && day == FridayReport.End && FridayReport.Done > 0)
                FridayReport.Done--;
        }

        public int DoneOn(DateTime day)
        {
            var count = Counts.Find(c => c.Day == day.Date);
            return count == null ? 0 : count.Count;
        }

        public int DueCount(DateTime day)
        {
            return Items.Count(i => i.Day.Date <= day.Date);
        }

        public DateTime LastFriday(DateTime now)
        {
            int days = ((int)now.DayOfWeek + 2) % 7;
            return Date(now).AddDays(-days);
        }

        WeekInfo Summary(DateTime start, DateTime end)
        {
            return new WeekInfo
            {
                Start = start,
                End = end,
                Done = Counts.Where(c => c.Day >= start && c.Day <= end).Sum(c => c.Count),
                Open = DueCount(end)
            };
        }

        public void Tick(DateTime now)
        {
            DateTime today = Date(now);
            activeDay = today;
            if (FirstDay == DateTime.MinValue) FirstDay = today;
            DateTime friday = LastFriday(today);
            // Freeze the open count before any weekend or next-week edits.
            // A missed Friday can be reconstructed from the last saved open list.
            if (friday == today)
                FridayReport = null;
            else if (friday >= FirstDay && (FridayReport == null || FridayReport.End != friday))
                FridayReport = Summary(friday.AddDays(-4), friday);
            Counts.RemoveAll(c => c.Day < today.AddDays(-6));
        }

        public WeekInfo Week(DateTime now)
        {
            DateTime friday = LastFriday(now);
            if (FirstDay > friday && now.DayOfWeek >= DayOfWeek.Monday && now.DayOfWeek <= DayOfWeek.Thursday)
                return CurrentWeek(now);
            if (FridayReport != null && FridayReport.End == friday)
                return FridayReport;
            return Summary(friday.AddDays(-4), friday);
        }

        public WeekInfo CurrentWeek(DateTime now)
        {
            if (now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday)
                return Week(now);
            DateTime today = Date(now);
            return Summary(today.AddDays(1 - (int)today.DayOfWeek), today);
        }

        public bool ShouldShowWeek(DateTime now)
        {
            DateTime friday = LastFriday(now);
            if (FirstDay == DateTime.MinValue || FirstDay > friday || DismissedFriday.Date >= friday)
                return false;
            if (FirstDay != friday) return true;
            var report = Week(now);
            return report.Done != 0 || report.Open != 0;
        }

        static readonly XmlSerializer Serializer = new XmlSerializer(typeof(Planner));

        void Validate()
        {
            if (Items == null || Counts == null || double.IsInfinity(Left) || double.IsInfinity(Top) ||
                Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.Id) ||
                    string.IsNullOrWhiteSpace(i.Text) || i.Day == DateTime.MinValue) ||
                Items.GroupBy(i => i.Id).Any(group => group.Count() > 1) ||
                Counts.Any(c => c == null || c.Day == DateTime.MinValue || c.Count <= 0) ||
                Counts.GroupBy(c => c.Day).Any(group => group.Count() > 1) ||
                (FridayReport != null && (FridayReport.Done < 0 || FridayReport.Open < 0 ||
                    FridayReport.End.DayOfWeek != DayOfWeek.Friday ||
                    (FridayReport.End - FridayReport.Start).TotalDays != 4)))
                throw new InvalidDataException("Проверьте файл с задачами.");
        }

        static Planner ReadFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                if (reader.MoveToContent() != XmlNodeType.Element || reader.IsEmptyElement)
                    throw new InvalidDataException("Файл с задачами пуст.");
                var state = (Planner)Serializer.Deserialize(reader);
                if (state == null) throw new InvalidDataException("Файл с задачами пуст.");
                state.Validate();
                return state;
            }
        }

        public static Planner Load(string path)
        {
            string backup = path + ".bak";
            if (!File.Exists(path) && !File.Exists(backup)) return new Planner();
            Exception failure = null;
            if (File.Exists(path))
            {
                try { return ReadFile(path); }
                catch (InvalidOperationException ex) { failure = ex; }
                catch (InvalidDataException ex) { failure = ex; }
                catch (XmlException ex) { failure = ex; }
            }
            if (File.Exists(backup))
            {
                try
                {
                    var state = ReadFile(backup);
                    state.RecoveredFromBackup = true;
                    return state;
                }
                catch (InvalidOperationException ex) { failure = ex; }
                catch (InvalidDataException ex) { failure = ex; }
                catch (XmlException ex) { failure = ex; }
            }
            throw new InvalidDataException("Не удалось прочитать задачи. Исходные файлы оставлены без изменений.", failure);
        }

        public void Save(string path)
        {
            Validate();
            string dest = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
                        Serializer.Serialize(writer, this);
                    stream.Flush(true);
                }
                if (File.Exists(dest))
                {
                    string previous = RecoveredFromBackup ? dest + ".damaged-" + Guid.NewGuid().ToString("N") : dest + ".bak";
                    File.Replace(temp, dest, previous);
                }
                else File.Move(temp, dest);
                RecoveredFromBackup = false;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
