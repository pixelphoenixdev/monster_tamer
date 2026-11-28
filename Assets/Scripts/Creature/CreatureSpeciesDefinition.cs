using System.Collections.Generic;
using CreatureGame.Battle;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>Authored data for one creature form: a life stage of one line (GDD §5.1-5.2).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Creature Species", fileName = "Species")]
    public class CreatureSpeciesDefinition : GameDefinition
    {
        [SerializeField]
        Sprite sprite;

        [SerializeField]
        Color color = Color.white;

        [SerializeField]
        LifeStage lifeStage = LifeStage.Juvenile;

        [SerializeField, Tooltip("Stats a newly created creature of this form starts with.")]
        CreatureStats baseStats = new();

        [SerializeField, Tooltip("Stat gains applied when the creature evolves into this form.")]
        List<StatChange> evolutionBonus = new();

        [SerializeField] ElementDefinition affinity;
        [SerializeField, Tooltip("Skills this form can learn. Learned on evolving into it.")]
        List<SkillDefinition> skillPool = new();

        [SerializeField] List<CommandDefinition> startingCommands = new();

        [SerializeField, Tooltip("Ways this form can evolve, in the order they're checked.")]
        List<EvolutionBranchDefinition> branches = new();

        [Header("At the base (GDD §8)")]
        [SerializeField, Tooltip("How good this species is at each base job, once captured.")]
        List<Base.JobSuitability> workSuitability = new();

        [SerializeField, Range(0.1f, 2f), Tooltip("How readily this form is caught. Above 1 is a pushover, below 1 is stubborn; the rarest forms sit lowest.")]
        float captureRate = 1f;

        public Sprite Sprite => sprite;
        public Color Color => color;
        public LifeStage LifeStage => lifeStage;
        public IReadOnlyList<StatChange> EvolutionBonus => evolutionBonus;
        public ElementDefinition Affinity => affinity;
        public IReadOnlyList<SkillDefinition> SkillPool => skillPool;
        public IReadOnlyList<CommandDefinition> StartingCommands => startingCommands;
        public IReadOnlyList<EvolutionBranchDefinition> Branches => branches;
        public IReadOnlyList<Base.JobSuitability> WorkSuitability => workSuitability;
        public float CaptureRate => captureRate;

        /// <summary>A fresh, independent copy of the base stats for a new creature.</summary>
        public CreatureStats CreateStats() => baseStats.Clone();

        /// <summary>The branch this creature's stats lead to, or the fallback (GDD §5.2).</summary>
        public EvolutionBranchDefinition ChooseBranch(CreatureStats stats)
        {
            EvolutionBranchDefinition fallback = null;
            foreach (var branch in branches)
            {
                if (branch == null || branch.Result == null)
                    continue;
                if (branch.IsFallback)
                    fallback ??= branch;
                else if (branch.IsMet(stats))
                    return branch;
            }
            return fallback;
        }
    }
}
