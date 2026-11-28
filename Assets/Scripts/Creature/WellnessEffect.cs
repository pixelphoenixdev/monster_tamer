using System;

namespace CreatureGame.Creatures
{
    /// <summary>A good night's (or day's) sleep, felt for a few hours afterwards.</summary>
    public enum WellnessKind
    {
        /// <summary>Woke from sleeping off all its Sleepiness.</summary>
        Refreshed,
        /// <summary>Woke at dawn from a night's sleep with nothing left to sleep off.</summary>
        EarlyRiser,
    }

    /// <summary>What a wellness effect can boost. Each kind boosts some of these by a percentage.</summary>
    public enum WellnessStat
    {
        MaxHP,
        MaxStamina,
        StaminaRegen,
        HpRegen,
        FatigueRegen,
        Training,
    }

    /// <summary>
    /// A timed wellness effect on the creature. Unlike a food buff it multiplies rather than adds,
    /// and reaches things that aren't stats (regen rates, training gains).
    /// </summary>
    [Serializable]
    public class WellnessEffect
    {
        public WellnessKind kind;
        /// <summary>In <see cref="Core.GameClock.TotalHours"/>.</summary>
        public float expiresAtHour;
    }
}
