using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>Lifespan, inheritance and player-progression numbers (GDD §5.1, §5.7, §9).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Lifecycle Rules", fileName = "LifecycleRules")]
    public class LifecycleRules : ScriptableObject
    {
        [Header("Lifespan (in-game days)")]
        [Min(1)] public int daysAsEgg = 1;
        [Min(1)] public int daysAsJuvenile = 3;
        [Min(1)] public int daysAsAdult = 5;
        [Min(1)] public int daysAsElder = 3;

        [Header("Line")]
        [Tooltip("The form every egg of this line hatches into.")]
        public CreatureSpeciesDefinition hatchlingSpecies;

        [Header("Inheritance (GDD §5.7)")]
        [Tooltip("Growth rate an utterly unbonded creature inherits.")]
        public float talentBase = 1f;
        [Tooltip("Extra growth rate at a perfect end-of-life bond (Obedience + Loyalty).")]
        public float talentFromBond = 0.8f;
        [Tooltip("Extra growth rate per player level.")]
        public float talentPerPlayerLevel = 0.15f;
        [Min(1f)] public float talentMax = 3f;
        [Range(0f, 1f), Tooltip("Share of each combat stat the parent built up (above the hatchling's base) that its egg is born with, at talent 1. Multiplied by talent, so a well-bonded line passes down more.")]
        public float parentGrowthShare = 0.25f;
        [Min(1f), Tooltip("Evolving multiplies every combat stat by this, before the new form's own bonus. 1.2 = +20% from current.")]
        public float evolutionStatMultiplier = 1.2f;

        [Header("Wild creatures")]
        [Min(0f), Tooltip("Extra strength wild creatures fight at per day of your creature's age, so the world keeps pace as it grows.")]
        public float wildStrengthPerDay = 0.2f;

        /// <summary>Multiplier on a wild creature's strength when your creature is this many days old.</summary>
        public float WildStrengthFor(int ageDays) => 1f + wildStrengthPerDay * Mathf.Max(0, ageDays);

        [Header("Player progression (GDD §9)")]
        [Min(1)] public int xpPerLevel = 100;
        [Min(0)] public int xpPerBattle = 10;
        [Min(0), Tooltip("Extra on top of xpPerBattle for beating an enemy out in the world.")]
        public int xpPerWorldWin = 15;
        [Min(0)] public int xpPerEvolution = 25;
        [Min(0)] public int xpPerGeneration = 50;

        [Header("Evolution Chart reveal (GDD §5.2)")]
        [Tooltip("Player level at which unmet branches show that they exist.")]
        [Min(1)] public int chartExistenceLevel = 2;
        [Tooltip("Player level at which branches show a hint about what leads there.")]
        [Min(1)] public int chartHintLevel = 4;
        [Tooltip("Player level at which branches show their full requirements.")]
        [Min(1)] public int chartFullLevel = 6;
    }
}
