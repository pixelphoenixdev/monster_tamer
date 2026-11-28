using CreatureGame.Creatures;

namespace CreatureGame.Care
{
    /// <summary>
    /// What the wellness effects from sleeping well are worth. Every place a boost applies asks
    /// here for its multiplier, so the numbers live in <see cref="CareRules"/> and nowhere else.
    /// </summary>
    public static class Wellness
    {
        /// <summary>The boost one kind of effect gives to one thing, as a fraction (0.05 = +5%).</summary>
        public static float Boost(WellnessKind kind, WellnessStat stat, CareRules rules) => kind switch
        {
            WellnessKind.Refreshed => stat switch
            {
                WellnessStat.MaxStamina or WellnessStat.StaminaRegen or WellnessStat.HpRegen or WellnessStat.Training => rules.refreshedBoost,
                _ => 0f,
            },
            WellnessKind.EarlyRiser => stat switch
            {
                WellnessStat.Training => rules.earlyRiserTrainingBoost,
                WellnessStat.StaminaRegen or WellnessStat.HpRegen or WellnessStat.FatigueRegen => rules.earlyRiserRegenBoost,
                WellnessStat.MaxHP or WellnessStat.MaxStamina => rules.earlyRiserMaxBoost,
                _ => 0f,
            },
            _ => 0f,
        };

        /// <summary>
        /// The combined multiplier on one thing from every effect still running at
        /// <paramref name="nowHours"/>. Different kinds stack multiplicatively. 1 when there are none.
        /// </summary>
        public static float Multiplier(CreatureState creature, float nowHours, WellnessStat stat, CareRules rules)
        {
            float multiplier = 1f;
            foreach (var effect in creature.Wellness)
                if (nowHours < effect.expiresAtHour)
                    multiplier *= 1f + Boost(effect.kind, stat, rules);
            return multiplier;
        }

        public static string DisplayName(WellnessKind kind) => kind switch
        {
            WellnessKind.EarlyRiser => "Early Riser",
            _ => kind.ToString(),
        };
    }
}
