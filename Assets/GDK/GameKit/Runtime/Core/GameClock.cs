using System;

namespace Ghomash.GameKit
{
    /// <summary>Injectable UTC time source. Runtime services never read DateTime.UtcNow directly when they use this clock.</summary>
    public interface IGameClock
    {
        long UtcNowTicks { get; }
        DateTime UtcNow { get; }
    }

    public sealed class SystemGameClock : IGameClock
    {
        public long UtcNowTicks { get { return DateTime.UtcNow.Ticks; } }
        public DateTime UtcNow { get { return DateTime.UtcNow; } }
    }

    /// <summary>Deterministic clock for Edit Mode checks and simulations.</summary>
    public sealed class FakeGameClock : IGameClock
    {
        private long ticks;
        public FakeGameClock() : this(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)) { }
        public FakeGameClock(DateTime utc) { ticks = DateTime.SpecifyKind(utc, DateTimeKind.Utc).Ticks; }
        public long UtcNowTicks { get { return ticks; } }
        public DateTime UtcNow { get { return new DateTime(ticks, DateTimeKind.Utc); } }
        public void SetUtc(DateTime utc) { ticks = DateTime.SpecifyKind(utc, DateTimeKind.Utc).Ticks; }
        public void Advance(TimeSpan span) { ticks += span.Ticks; }
        public void AdvanceSeconds(double seconds) { ticks += (long)(seconds * TimeSpan.TicksPerSecond); }
    }

    public static class GameClockFormat
    {
        public const string IsoRoundTrip = "O";

        public static bool TryParseUtc(string value, out long ticks)
        {
            ticks = 0L;
            if (string.IsNullOrWhiteSpace(value)) return false;
            DateTime parsed;
            if (!DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                    out parsed)) return false;
            ticks = parsed.ToUniversalTime().Ticks;
            return true;
        }

        public static string DayKey(long utcTicks)
        {
            return new DateTime(utcTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string IsoWeekKey(long utcTicks)
        {
            DateTime day = new DateTime(utcTicks, DateTimeKind.Utc).Date;
            int mondayIndex = ((int)day.DayOfWeek + 6) % 7;
            DateTime thursday = day.AddDays(3 - mondayIndex);
            int week = (thursday.DayOfYear - 1) / 7 + 1;
            return thursday.Year.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + "-W" +
                   week.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
