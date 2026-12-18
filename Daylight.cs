using System;

namespace PixelDay
{
    internal enum Phase { Morning, Day, Evening, Night }

    internal static class Daylight
    {
        internal static Phase At(DateTime localTime)
        {
            int hour = localTime.Hour;
            if (hour < 6 || hour >= 22) return Phase.Night;
            if (hour < 11) return Phase.Morning;
            if (hour < 17) return Phase.Day;
            return Phase.Evening;
        }

        internal static string Name(Phase p)
        {
            switch (p)
            {
                case Phase.Morning: return "Утро";
                case Phase.Day: return "День";
                case Phase.Evening: return "Вечер";
                case Phase.Night: return "Ночь";
                default: throw new ArgumentOutOfRangeException("p");
            }
        }
    }
}
