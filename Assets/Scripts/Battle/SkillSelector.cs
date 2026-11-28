using System;
using System.Collections.Generic;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>How sharply a creature turns a command into the best-matching skill (GDD §6.4).</summary>
    [Serializable]
    public class InterpretationSettings
    {
        [Tooltip("Precision added by 100 Mastery of the command, on top of Intelligence / 100.")]
        public float masteryWeight = 0.3f;

        [Min(0.001f), Tooltip("Choice temperature at full precision. Near 0 = always the best match.")]
        public float sharpTemperature = 0.02f;

        [Min(0.001f), Tooltip("Choice temperature at zero precision. Higher = closer to random.")]
        public float dimTemperature = 1.5f;

        [Range(0f, 3f), Tooltip("Multiplier on all interpretation noise, for tuning. 0 = always the best match.")]
        public float noiseMultiplier = 1f;

        [Range(0f, 1f), Tooltip("How much a well-practised skill is favoured when the creature picks one.")]
        public float masteryPull = 0.35f;
    }

    /// <summary>The skill a creature picked for a command, and the one that would have fit best.</summary>
    public readonly struct SkillChoice
    {
        public readonly SkillDefinition Chosen;
        /// <summary>Best-scoring candidate. Null when there were no candidates.</summary>
        public readonly SkillDefinition Best;
        public readonly int CandidateCount;

        public SkillChoice(SkillDefinition chosen, SkillDefinition best, int candidateCount)
        {
            Chosen = chosen;
            Best = best;
            CandidateCount = candidateCount;
        }

        /// <summary>No equipped skill was usable, so the creature fell back to its basic attack.</summary>
        public bool IsFallback => Chosen != null && CandidateCount == 0;
        public bool Matched => Chosen != null && Chosen == Best;

        public static SkillChoice Fallback(SkillDefinition basicAttack) => new(basicAttack, null, 0);
    }

    public static class SkillSelector
    {
        /// <summary>Higher is a better match for the criterion.</summary>
        public static float Score(SkillDefinition skill, SkillCriterion criterion) => criterion switch
        {
            SkillCriterion.FastestCast => -skill.CastTime,
            SkillCriterion.LowestCost => -skill.StaminaCost,
            _ => skill.Power,
        };

        public static SkillDefinition Best(IReadOnlyList<SkillDefinition> candidates, SkillCriterion criterion)
        {
            SkillDefinition best = null;
            float bestScore = float.NegativeInfinity;
            foreach (var skill in candidates)
            {
                float score = Score(skill, criterion);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = skill;
                }
            }
            return best;
        }

        /// <summary>0-1: how precisely the creature interprets a command.</summary>
        public static float Precision(float intelligence, float mastery, InterpretationSettings settings) =>
            Mathf.Clamp01(intelligence / 100f + settings.masteryWeight * mastery / 100f);

        public static float Temperature(float precision, InterpretationSettings settings) =>
            Mathf.Lerp(settings.dimTemperature, settings.sharpTemperature, precision) * settings.noiseMultiplier;

        /// <summary>
        /// Picks a candidate with probability weighted toward better scores. Low temperature
        /// almost always gives the best match; high temperature approaches a uniform pick.
        /// </summary>
        /// <param name="random01">A uniform random number in [0, 1).</param>
        /// <param name="masteryOf">0-100 mastery of each skill, pulling the creature towards what it knows well.</param>
        public static SkillDefinition Choose(IReadOnlyList<SkillDefinition> candidates, SkillCriterion criterion, float temperature, float random01,
            Func<SkillDefinition, float> masteryOf = null, float masteryPull = 0f)
        {
            if (candidates.Count == 0)
                return null;
            if (candidates.Count == 1)
                return candidates[0];

            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            foreach (var skill in candidates)
            {
                float score = Score(skill, criterion);
                min = Mathf.Min(min, score);
                max = Mathf.Max(max, score);
            }

            float range = max - min;
            float Normalized(SkillDefinition skill)
            {
                float score = range > 0f ? (Score(skill, criterion) - min) / range : 1f;
                if (masteryOf != null && masteryPull > 0f)
                    score += masteryPull * masteryOf(skill) / CreatureStats.MasteryMax;
                return score;
            }

            if (temperature <= 0f)
            {
                SkillDefinition best = null;
                float bestScore = float.NegativeInfinity;
                foreach (var skill in candidates)
                {
                    float score = Normalized(skill);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = skill;
                    }
                }
                return best;
            }

            if (range <= 0f && (masteryOf == null || masteryPull <= 0f))
                return candidates[Mathf.Min((int)(random01 * candidates.Count), candidates.Count - 1)];

            // Scores normalized to [0, 1], shifted so the best weight is 1 and nothing overflows.
            Span<float> weights = stackalloc float[candidates.Count];
            float highest = float.NegativeInfinity;
            for (int i = 0; i < candidates.Count; i++)
                highest = Mathf.Max(highest, Normalized(candidates[i]));

            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                weights[i] = Mathf.Exp((Normalized(candidates[i]) - highest) / temperature);
                total += weights[i];
            }

            float threshold = random01 * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                threshold -= weights[i];
                if (threshold < 0f)
                    return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }
    }
}
