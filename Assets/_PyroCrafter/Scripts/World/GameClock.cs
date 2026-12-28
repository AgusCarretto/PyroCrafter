using System;
using UnityEngine;

namespace PyroCrafter.World
{
    /// <summary>Which day it is and what time. Plain data, so it can go into the save file later.</summary>
    [Serializable]
    public sealed class GameClock
    {
        private const double HoursPerDay = 24.0;

        [SerializeField] private int day = 1;
        // A float would lose minutes after adding thousands of tiny frames.
        [SerializeField] private double hour;

        public GameClock(float startHour) => hour = startHour;

        public int Day => day;
        public float Hour => (float)hour;
        /// <summary>False only for a damaged save.</summary>
        public bool IsValid => day >= 1 && hour is >= 0.0 and < HoursPerDay;
        public int MinuteOfDay => (int)(hour * 60.0);

        public void Advance(double hours)
        {
            hour += hours;
            while (hour >= HoursPerDay)
            {
                hour -= HoursPerDay;
                day++;
            }
        }

        /// <summary>
        /// Jumps ahead to the next time the clock shows that hour. The day only changes if midnight is crossed.
        /// </summary>
        public void SkipTo(float targetHour)
        {
            if (targetHour <= hour) day++;
            hour = targetHour;
        }
    }
}
