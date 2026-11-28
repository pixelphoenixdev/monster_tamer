using System;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Everything the compliance roll looks at (GDD §6.7). It measures willingness only;
    /// Intelligence is used afterwards, when the creature interprets the command (GDD §6.4).
    /// </summary>
    public struct ComplianceInput
    {
        /// <summary>0-100.</summary>
        public float Obedience;
        /// <summary>0-100.</summary>
        public float Loyalty;
        /// <summary>0-100. Higher is worse.</summary>
        public float Stress;
        /// <summary>0-100, mastery of this specific command.</summary>
        public float Mastery;
        /// <summary>0-1, from the command definition.</summary>
        public float Complexity;
        /// <summary>0-1, current HP over max HP.</summary>
        public float HpFraction;
    }

    /// <summary>Tunable weights for the compliance formula. First-draft values, meant to be tuned in play.</summary>
    [Serializable]
    public class ComplianceSettings
    {
        [Tooltip("Chance before any stat is considered.")]
        public float baseChance = 0.2f;

        [Tooltip("Bonus at 100 Obedience.")]
        public float obedienceWeight = 0.6f;

        [Tooltip("Bonus at 100 mastery of the command.")]
        public float masteryWeight = 0.15f;

        [Tooltip("Bonus at 100 Loyalty and 0 HP. Starts once HP drops below the duress threshold.")]
        public float loyaltyWeight = 0.2f;

        [Range(0f, 1f)]
        public float duressHpFraction = 0.5f;

        [Tooltip("Penalty at 100 Stress.")]
        public float stressWeight = 0.3f;

        [Tooltip("Penalty at complexity 1.")]
        public float complexityWeight = 0.2f;

        [Range(0f, 1f)] public float minChance = 0.05f;
        [Range(0f, 1f)] public float maxChance = 0.95f;

        [Header("Rebelling")]
        [Tooltip("Chance a disobeying creature rebels (does a different command) at 0 Obedience and 0 Loyalty.")]
        public float rebelBaseChance = 0.7f;

        [Tooltip("Rebel chance removed at 100 Obedience.")]
        public float rebelObedienceWeight = 0.4f;

        [Tooltip("Rebel chance removed at 100 Loyalty.")]
        public float rebelLoyaltyWeight = 0.4f;
    }

    /// <summary>What the creature did with a command.</summary>
    public enum CommandOutcome
    {
        /// <summary>Failed compliance; it kept to its own priorities.</summary>
        Ignored,
        Obeyed,
        /// <summary>Failed compliance and did a different command instead.</summary>
        Rebelled,
    }

    public enum Feedback
    {
        Praise,
        Scold,
    }

    /// <summary>Tunable in-battle praise/scold rules.</summary>
    [Serializable]
    public class FeedbackSettings
    {
        [Min(0f), Tooltip("Seconds after the creature obeys or rebels in which praise or a scolding counts.")]
        public float windowSeconds = 1f;

        [Min(0f), Tooltip("Obedience gained by praising an obeyed command.")]
        public float praiseObeyGain = 1f;

        [Min(0f), Tooltip("Obedience gained by scolding a rebellion.")]
        public float scoldRebelGain = 2f;

        [Min(0f), Tooltip("Obedience lost by praising a rebellion or scolding an obeyed command.")]
        public float wrongFeedbackLoss = 1f;
    }

    public static class ComplianceCalculator
    {
        /// <summary>Chance (0-1) that the creature obeys a command.</summary>
        public static float Chance(in ComplianceInput input, ComplianceSettings settings)
        {
            float duress = settings.duressHpFraction > 0f
                ? Mathf.Clamp01(1f - input.HpFraction / settings.duressHpFraction)
                : 0f;

            float chance = settings.baseChance
                + settings.obedienceWeight * input.Obedience / 100f
                + settings.masteryWeight * input.Mastery / 100f
                + settings.loyaltyWeight * input.Loyalty / 100f * duress
                - settings.stressWeight * input.Stress / 100f
                - settings.complexityWeight * input.Complexity;

            return Mathf.Clamp(chance, settings.minChance, settings.maxChance);
        }

        /// <summary>
        /// Chance (0-1) that a creature which has already failed the compliance roll rebels, doing a
        /// different command, rather than just ignoring the order. Obedience and Loyalty both curb it.
        /// </summary>
        public static float RebelChance(float obedience, float loyalty, ComplianceSettings settings) =>
            Mathf.Clamp01(settings.rebelBaseChance
                - settings.rebelObedienceWeight * obedience / 100f
                - settings.rebelLoyaltyWeight * loyalty / 100f);

        /// <summary>
        /// Obedience change from praising or scolding <paramref name="secondsSince"/> after an outcome.
        /// Praise an obeyed command or scold a rebellion and it learns; get it backwards and it
        /// learns the wrong lesson. Anything else, or too late, has no effect.
        /// </summary>
        public static float FeedbackChange(CommandOutcome outcome, Feedback feedback, float secondsSince, FeedbackSettings settings)
        {
            if (secondsSince < 0f || secondsSince > settings.windowSeconds)
                return 0f;

            return outcome switch
            {
                CommandOutcome.Obeyed => feedback == Feedback.Praise ? settings.praiseObeyGain : -settings.wrongFeedbackLoss,
                CommandOutcome.Rebelled => feedback == Feedback.Scold ? settings.scoldRebelGain : -settings.wrongFeedbackLoss,
                _ => 0f,
            };
        }

        public static ComplianceInput InputFor(CreatureStats stats, CommandDefinition command, float hpFraction) => new()
        {
            Obedience = stats.Get(StatId.Obedience),
            Loyalty = stats.Get(StatId.Loyalty),
            Stress = stats.Get(StatId.Stress),
            Mastery = stats.GetMastery(command.Id),
            Complexity = command.Complexity,
            HpFraction = hpFraction,
        };
    }
}
