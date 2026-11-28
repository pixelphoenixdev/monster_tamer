using System;
using UnityEngine;

namespace CreatureGame.Core
{
    /// <summary>
    /// Central game time: a whole-day counter (drives aging) plus an hour-of-day clock
    /// (drives fatigue, sleep and day/night). Real time only moves the clock while it is
    /// unpaused; <see cref="AdvanceHours"/> always moves it, for actions that cost time.
    /// </summary>
    public class GameClock
    {
        public const float HoursPerDay = 24f;

        float hour;

        /// <summary>Raised with the new day number when the clock passes midnight.</summary>
        public event Action<int> DayStarted;

        /// <summary>Raised with the new whole hour (0-23) each time an hour boundary is crossed.</summary>
        public event Action<int> HourChanged;

        /// <summary>Raised with the game hours that passed, once per tick or advance.</summary>
        public event Action<float> Advanced;

        public GameClock(float realSecondsPerGameDay, int day = 1, float hour = 6f)
        {
            if (realSecondsPerGameDay <= 0f)
                throw new ArgumentOutOfRangeException(nameof(realSecondsPerGameDay));
            if (hour < 0f || hour >= HoursPerDay)
                throw new ArgumentOutOfRangeException(nameof(hour));

            RealSecondsPerGameDay = realSecondsPerGameDay;
            Day = day;
            this.hour = hour;
        }

        public float RealSecondsPerGameDay { get; set; }
        public int Day { get; private set; }

        /// <summary>Hour of the day in [0, 24).</summary>
        public float Hour => hour;

        /// <summary>Game hours since the start of day 1, for timestamps like buff expiry.</summary>
        public float TotalHours => (Day - 1) * HoursPerDay + hour;

        /// <summary>Hour of the day normalized to [0, 1), handy for lighting curves.</summary>
        public float DayFraction => hour / HoursPerDay;

        public bool IsPaused { get; private set; }

        /// <summary>Jumps straight to a time without firing any events, for loading a save.</summary>
        public void SetTime(int day, float hour)
        {
            if (hour < 0f || hour >= HoursPerDay)
                throw new ArgumentOutOfRangeException(nameof(hour));

            Day = Mathf.Max(1, day);
            this.hour = hour;
        }

        public void Pause() => IsPaused = true;
        public void Resume() => IsPaused = false;

        /// <summary>Moves the clock forward by real elapsed seconds, unless paused.</summary>
        public void Tick(float realDeltaSeconds)
        {
            if (IsPaused || realDeltaSeconds <= 0f)
                return;

            AdvanceHours(realDeltaSeconds / RealSecondsPerGameDay * HoursPerDay);
        }

        /// <summary>
        /// Moves the clock forward by game hours, ignoring pause. Hour and day events fire in
        /// order for every boundary crossed, so a long advance (e.g. sleeping) behaves the same
        /// as letting the time pass.
        /// </summary>
        public void AdvanceHours(float hours)
        {
            if (hours <= 0f)
                return;

            float remaining = hours;
            while (remaining > 0f)
            {
                float nextHour = Mathf.Floor(hour) + 1f;
                float toNextHour = nextHour - hour;

                if (remaining < toNextHour)
                {
                    hour += remaining;
                    break;
                }

                remaining -= toNextHour;
                hour = nextHour;
                if (hour >= HoursPerDay)
                {
                    hour = 0f;
                    Day++;
                    DayStarted?.Invoke(Day);
                }
                HourChanged?.Invoke((int)hour);
            }

            Advanced?.Invoke(hours);
        }

        /// <summary>Advances to the next time the clock reads <paramref name="targetHour"/> (e.g. sleep until 6am).</summary>
        public void AdvanceTo(float targetHour)
        {
            if (targetHour < 0f || targetHour >= HoursPerDay)
                throw new ArgumentOutOfRangeException(nameof(targetHour));

            float hours = targetHour - hour;
            if (hours <= 0f)
                hours += HoursPerDay;
            AdvanceHours(hours);
        }
    }
}
