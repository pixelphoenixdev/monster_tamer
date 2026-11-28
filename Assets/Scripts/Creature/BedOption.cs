namespace CreatureGame.Creatures
{
    /// <summary>
    /// The ways to put the creature to bed. Also kept on the creature while it sleeps, so waking
    /// up knows what kind of sleep it was, even after a reload.
    /// </summary>
    public enum BedOption
    {
        /// <summary>A short rest, any time.</summary>
        Nap,
        /// <summary>A night's sleep, until the wake hour. Any time from bedtime until the small hours.</summary>
        UntilMorning,
        /// <summary>Sleeps off all its Sleepiness and Fatigue, whatever the time.</summary>
        UntilRefreshed,
    }
}
