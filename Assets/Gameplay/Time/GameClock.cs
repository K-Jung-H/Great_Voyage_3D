using System;

namespace GreatVoyage
{
    [Flags]
    public enum ClockBoundary
    {
        None = 0,
        Minute = 1,
        Hour = 2,
        Period = 4,
        Day = 8,
        Week = 16,
        Month = 32,
        Year = 64
    }

    public sealed class GameClock
    {
        private long totalSeconds;
        public TimeRules Rules { get; private set; }
        public GameDateTime Now => new(Rules, totalSeconds);
        public double FractionalSecond { get; private set; }
        public event Action<GameDateTime, ClockBoundary> BoundaryCrossed;

        public GameClock(TimeRules rules)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            totalSeconds = rules.StartSeconds;
        }

        internal TimeSnapshot Capture() => new()
        {
            version = TimeSnapshot.CurrentVersion,
            rules = Rules.Capture(),
            totalSeconds = totalSeconds,
            fractionalSecond = FractionalSecond
        };

        internal bool TryRestore(TimeSnapshot snapshot, out string error)
        {
            if (snapshot == null || snapshot.version != TimeSnapshot.CurrentVersion || snapshot.rules == null)
            {
                error = "Missing or unsupported time snapshot.";
                return false;
            }

            TimeRules candidate;
            try
            {
                candidate = snapshot.rules.CreateRules();
            }
            catch (Exception exception) when (exception is ArgumentException or OverflowException)
            {
                error = exception.Message;
                return false;
            }

            if (snapshot.totalSeconds < candidate.StartSeconds || snapshot.totalSeconds > long.MaxValue - 86400 ||
                !double.IsFinite(snapshot.fractionalSecond) || snapshot.fractionalSecond < 0 ||
                snapshot.fractionalSecond >= 1)
            {
                error = "Invalid saved world time.";
                return false;
            }

            // 기존 구독을 유지하고 복원 이전의 경계는 다시 통지하지 않는다.
            Rules = candidate;
            totalSeconds = snapshot.totalSeconds;
            FractionalSecond = snapshot.fractionalSecond;
            error = null;
            return true;
        }

        internal void Apply(GameClock candidate)
        {
            Rules = candidate.Rules;
            totalSeconds = candidate.totalSeconds;
            FractionalSecond = candidate.FractionalSecond;
        }

        public void Advance(double simulationSeconds)
        {
            if (!double.IsFinite(simulationSeconds) || simulationSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(simulationSeconds));
            if (simulationSeconds == 0)
                return;

            long previous = totalSeconds;
            double elapsed = simulationSeconds * Rules.WorldSecondsPerSecond + FractionalSecond;
            // 프레임 분할의 반올림 오차로 정각 알림이 한 프레임 늦어지지 않게 한다.
            double nearest = Math.Round(elapsed);
            if (nearest > 0 && Math.Abs(elapsed - nearest) < 1e-10)
                elapsed = nearest;
            long whole = checked((long)Math.Floor(elapsed));
            totalSeconds = checked(previous + whole);
            FractionalSecond = elapsed - whole;
            if (BoundaryCrossed == null)
                return;

            // 같은 분에 겹치는 경계는 하나의 알림에 담는다.
            long lastMinute = totalSeconds / 60;
            for (long minute = previous / 60 + 1; minute <= lastMinute; minute++)
            {
                var time = new GameDateTime(Rules, minute * 60);
                BoundaryCrossed?.Invoke(time, GetBoundaries(time));
            }
        }

        private ClockBoundary GetBoundaries(GameDateTime time)
        {
            var flags = ClockBoundary.Minute;
            if (time.Minute != 0)
                return flags;

            flags |= ClockBoundary.Hour;
            if (time.Period != Rules.PeriodAt((time.Hour + 23) % 24))
                flags |= ClockBoundary.Period;
            if (time.Hour != 0)
                return flags;

            flags |= ClockBoundary.Day;
            if (time.Weekday == 1)
                flags |= ClockBoundary.Week;
            if (time.Day == 1)
            {
                flags |= ClockBoundary.Month;
                if (time.Month == 1)
                    flags |= ClockBoundary.Year;
            }
            return flags;
        }
    }
}
