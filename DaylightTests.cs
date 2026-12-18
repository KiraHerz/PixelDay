namespace PixelDay
{
    using System;

    public static class DaylightTests
    {
        static void Check(DateTime time, Phase expected, string name)
        {
            var actual = Daylight.At(time);
            if (actual != expected || Daylight.Name(actual) != name)
                throw new Exception(time.ToString("O") + " expected " + expected + ", got " + actual);
        }

        public static void Main()
        {
            var today = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Local);
            Check(today.AddHours(6).AddTicks(-1), Phase.Night, "Ночь");
            Check(today.AddHours(6), Phase.Morning, "Утро");
            Check(today.AddHours(11).AddTicks(-1), Phase.Morning, "Утро");
            Check(today.AddHours(11), Phase.Day, "День");
            Check(today.AddHours(17).AddTicks(-1), Phase.Day, "День");
            Check(today.AddHours(17), Phase.Evening, "Вечер");
            Check(today.AddHours(22).AddTicks(-1), Phase.Evening, "Вечер");
            Check(today.AddHours(22), Phase.Night, "Ночь");
            Check(today.AddDays(1).AddTicks(-1), Phase.Night, "Ночь");
            Check(today.AddDays(1), Phase.Night, "Ночь");
            Check(today.AddDays(1).AddHours(6), Phase.Morning, "Утро");
            Console.WriteLine("Passed 11 daylight checks.");
        }
    }
}
