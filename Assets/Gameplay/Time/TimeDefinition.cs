using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage
{
    public enum TimePeriod
    {
        Dawn = 0,
        Morning = 1,
        Afternoon = 2,
        Evening = 3,
        Night = 4
    }

    [Serializable]
    public struct PeriodStart
    {
        public TimePeriod period;
        [Range(0, 23)] public int hour;

        public PeriodStart(TimePeriod period, int hour)
        {
            this.period = period;
            this.hour = hour;
        }
    }

    [CreateAssetMenu(menuName = "Great Voyage/Rules/Time")]
    public sealed class TimeDefinition : ScriptableObject
    {
        [Header("Calendar")]
        [SerializeField, Min(1)] private int daysPerWeek = 7;
        [SerializeField, Min(1)] private int daysPerMonth = 21;
        [SerializeField, Min(1)] private int monthsPerYear = 12;
        [SerializeField, Min(.01f)] private float dayDurationMinutes = 20;
        [Header("Start")]
        [SerializeField, Min(1)] private int startYear = 1;
        [SerializeField, Min(1)] private int startMonth = 1;
        [SerializeField, Min(1)] private int startDay = 1;
        [SerializeField, Min(1), Tooltip("1 = Monday")] private int startWeekday = 1;
        [SerializeField, Range(0, 23)] private int startHour = 8;
        [SerializeField, Range(0, 59)] private int startMinute;
        [Header("Schedule")]
        [SerializeField, Range(0, 23)] private int wakeUpHour = 8;
        [SerializeField] private float[] speedLevels = { 1, 2, 3 };
        [SerializeField] private PeriodStart[] periods =
        {
            new(TimePeriod.Dawn, 4), new(TimePeriod.Morning, 6), new(TimePeriod.Afternoon, 10),
            new(TimePeriod.Evening, 17), new(TimePeriod.Night, 20)
        };

        public TimeRules CreateRules()
        {
            return new TimeRuleRecord
            {
                daysPerWeek = daysPerWeek,
                daysPerMonth = daysPerMonth,
                monthsPerYear = monthsPerYear,
                dayDurationMinutes = dayDurationMinutes,
                startYear = startYear,
                startMonth = startMonth,
                startDay = startDay,
                startWeekday = startWeekday,
                startHour = startHour,
                startMinute = startMinute,
                wakeUpHour = wakeUpHour,
                speedLevels = speedLevels,
                periods = periods
            }.CreateRules();
        }
    }

    [Serializable]
    public sealed class TimeRuleRecord
    {
        public int daysPerWeek;
        public int daysPerMonth;
        public int monthsPerYear;
        public float dayDurationMinutes;
        public int startYear;
        public int startMonth;
        public int startDay;
        public int startWeekday;
        public int startHour;
        public int startMinute;
        public int wakeUpHour;
        public float[] speedLevels;
        public PeriodStart[] periods;

        internal TimeRuleRecord Copy()
        {
            var copy = (TimeRuleRecord)MemberwiseClone();
            copy.speedLevels = (float[])speedLevels.Clone();
            copy.periods = (PeriodStart[])periods.Clone();
            return copy;
        }

        internal TimeRules CreateRules()
        {
            if (daysPerWeek < 1 || daysPerMonth < 1 || monthsPerYear < 1 ||
                !float.IsFinite(dayDurationMinutes) || dayDurationMinutes < .01f)
                throw new ArgumentException("Invalid calendar or day duration.");
            if (startYear < 1 || startMonth < 1 || startMonth > monthsPerYear ||
                startDay < 1 || startDay > daysPerMonth || startWeekday < 1 || startWeekday > daysPerWeek ||
                startHour is < 0 or > 23 || startMinute is < 0 or > 59 || wakeUpHour is < 0 or > 23)
                throw new ArgumentException("Invalid starting date, time or wake-up hour.");

            var speeds = new HashSet<float>();
            if (speedLevels == null || Array.IndexOf(speedLevels, 1f) < 0)
                throw new ArgumentException("Speed levels must include 1x.");
            foreach (float speed in speedLevels)
            {
                if (!float.IsFinite(speed) || speed <= 0 || !speeds.Add(speed))
                    throw new ArgumentException("Invalid or duplicate speed.");
            }

            var names = new HashSet<TimePeriod>();
            var hours = new HashSet<int>();
            if (periods == null || periods.Length != Enum.GetValues(typeof(TimePeriod)).Length)
                throw new ArgumentException("Define each time period once.");
            foreach (var entry in periods)
            {
                if (!Enum.IsDefined(typeof(TimePeriod), entry.period) || !names.Add(entry.period) ||
                    entry.hour is < 0 or > 23 || !hours.Add(entry.hour))
                    throw new ArgumentException("Invalid or duplicate time period boundary.");
            }

            long start = checked(((((long)startYear - 1) * monthsPerYear + startMonth - 1) *
                daysPerMonth + startDay - 1) * 86400 + startHour * 3600 + startMinute * 60);
            return new TimeRules(this, start);
        }
    }

    public sealed class TimeRules
    {
        public int DaysPerWeek { get; }
        public int DaysPerMonth { get; }
        public int MonthsPerYear { get; }
        public long StartSeconds { get; }
        public int StartWeekday { get; }
        public double WorldSecondsPerSecond { get; }
        public int WakeUpHour { get; }
        public IReadOnlyList<float> SpeedLevels { get; }
        private readonly TimePeriod[] hourly = new TimePeriod[24];

        private readonly TimeRuleRecord applied;

        internal TimeRuleRecord Capture() => applied.Copy();

        internal TimeRules(TimeRuleRecord record, long start)
        {
            applied = record.Copy();
            DaysPerWeek = applied.daysPerWeek;
            DaysPerMonth = applied.daysPerMonth;
            MonthsPerYear = applied.monthsPerYear;
            StartSeconds = start;
            StartWeekday = applied.startWeekday;
            WorldSecondsPerSecond = 1440d / applied.dayDurationMinutes;
            WakeUpHour = applied.wakeUpHour;
            SpeedLevels = Array.AsReadOnly(applied.speedLevels);

            var ordered = (PeriodStart[])applied.periods.Clone();
            Array.Sort(ordered, (a, b) => a.hour.CompareTo(b.hour));
            int next = 0;
            var current = ordered[ordered.Length - 1].period;
            for (int hour = 0; hour < hourly.Length; hour++)
            {
                if (next < ordered.Length && ordered[next].hour == hour)
                {
                    current = ordered[next++].period;
                }
                hourly[hour] = current;
            }
        }

        internal TimePeriod PeriodAt(int hour) => hourly[hour];
    }
}
