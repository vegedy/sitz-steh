using System;

namespace SitzSteh
{
    public enum Posture { Sitting, Standing }

    // The clock receives monotonic seconds, so changing Windows' clock cannot shift a reminder.
    public sealed class Rhythm
    {
        public const double Hour = 3600;
        public Posture Current { get; private set; }
        public bool Paused { get; private set; }
        public double Interval { get; private set; }
        private double deadline;
        private double frozen;

        public Rhythm(Posture current, double now, double interval)
        {
            if (interval <= 0 || Double.IsNaN(interval) || Double.IsInfinity(interval))
                throw new ArgumentOutOfRangeException("interval");
            Current = current;
            Interval = interval;
            frozen = interval;
            deadline = now + interval;
        }

        public double Remaining(double now)
        {
            return Math.Max(0, Paused ? frozen : deadline - now);
        }

        public void SetNow(Posture posture, double now)
        {
            Current = posture;
            frozen = Interval;
            deadline = now + Interval;
        }

        public void SetPaused(bool paused, double now)
        {
            if (paused == Paused) return;
            if (paused) frozen = Remaining(now);
            else deadline = now + frozen;
            Paused = paused;
        }

        public bool Tick(double now)
        {
            if (Paused || now < deadline) return false;
            Current = Current == Posture.Sitting ? Posture.Standing : Posture.Sitting;
            // A delayed callback sends one reminder, never a burst of missed reminders.
            deadline = now + Interval;
            frozen = Interval;
            return true;
        }
    }
}
