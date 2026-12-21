namespace GreatVoyage
{
    public readonly struct GameDateTime
    {
        public long TotalSeconds { get; }
        public long Year { get; }
        public int Month { get; }
        public int Day { get; }
        public int Weekday { get; }
        public int Hour => (int)(TotalSeconds / 3600 % 24);
        public int Minute => (int)(TotalSeconds / 60 % 60);
        public int Second => (int)(TotalSeconds % 60);
        public TimePeriod Period { get; }

        internal GameDateTime(TimeRules rules, long seconds)
        {
            TotalSeconds = seconds;
            long days = seconds / 86400;
            long months = days / rules.DaysPerMonth;
            Year = months / rules.MonthsPerYear + 1;
            Month = (int)(months % rules.MonthsPerYear) + 1;
            Day = (int)(days % rules.DaysPerMonth) + 1;
            long elapsedDays = days - rules.StartSeconds / 86400;
            Weekday = (int)((elapsedDays + rules.StartWeekday - 1) % rules.DaysPerWeek) + 1;
            Period = rules.PeriodAt((int)(seconds / 3600 % 24));
        }
    }
}
