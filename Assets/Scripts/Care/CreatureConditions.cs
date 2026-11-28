using CreatureGame.Creatures;

namespace CreatureGame.Care
{
    /// <summary>
    /// How the creature's condition changes what it brings to a fight: Sleepy dulls Attack,
    /// Defense and Stamina; Injured weakens every combat stat; waking well lifts max HP and
    /// Stamina. All are multipliers on the battle copy of the stats, never the stats themselves,
    /// so nothing is lost when the condition passes.
    /// </summary>
    public static class CreatureConditions
    {
        static readonly StatId[] SleepyStats = { StatId.Attack, StatId.Defense, StatId.Stamina };
        static readonly StatId[] InjuredStats = { StatId.MaxHP, StatId.Stamina, StatId.Attack, StatId.Defense, StatId.Speed };

        /// <summary>Applies the conditions to a battle copy of the stats, in place. They stack multiplicatively.</summary>
        public static void Apply(CreatureStats stats, bool sleepy, bool injured, float maxHpMultiplier, float maxStaminaMultiplier, CareRules rules)
        {
            if (sleepy)
                Scale(stats, SleepyStats, 1f - rules.sleepyPenalty);
            if (injured)
                Scale(stats, InjuredStats, 1f - rules.injuredPenalty);

            stats.Set(StatId.MaxHP, stats.Get(StatId.MaxHP) * maxHpMultiplier);
            stats.Set(StatId.Stamina, stats.Get(StatId.Stamina) * maxStaminaMultiplier);
        }

        static void Scale(CreatureStats stats, StatId[] ids, float factor)
        {
            foreach (var id in ids)
                stats.Set(id, stats.Get(id) * factor);
        }
    }
}
