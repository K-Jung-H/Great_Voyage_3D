using System;

namespace GreatVoyage
{
    [Serializable]
    public sealed class TimeSnapshot
    {
        internal const int CurrentVersion = 1;
        public int version;
        public TimeRuleRecord rules;
        public long totalSeconds;
        public double fractionalSecond;
    }
}
