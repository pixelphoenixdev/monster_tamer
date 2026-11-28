using System;
using System.Collections.Generic;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>A stat the creature must have reached for a branch to be taken.</summary>
    [Serializable]
    public struct StatRequirement
    {
        public StatId stat;
        public float minimum;

        public bool IsMet(CreatureStats stats) => stats.Get(stat) >= minimum;
    }

    /// <summary>
    /// One possible outcome of a life-stage transition (GDD §5.2). Branches are checked in the
    /// order listed on the species, and the first one whose requirements are all met wins.
    /// The player is never told why.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Evolution Branch", fileName = "Branch")]
    public class EvolutionBranchDefinition : GameDefinition
    {
        [SerializeField] CreatureSpeciesDefinition result;
        [SerializeField] List<StatRequirement> requirements = new();
        [SerializeField, Tooltip("Taken when nothing else matches. Keep exactly one per form.")]
        bool isFallback;

        [SerializeField, TextArea, Tooltip("Shown on the Evolution Chart once the player has learned enough.")]
        string hint;

        public CreatureSpeciesDefinition Result => result;
        public IReadOnlyList<StatRequirement> Requirements => requirements;
        public bool IsFallback => isFallback;
        public string Hint => hint;

        public bool IsMet(CreatureStats stats)
        {
            foreach (var requirement in requirements)
                if (!requirement.IsMet(stats))
                    return false;
            return true;
        }

        internal void Init(CreatureSpeciesDefinition result, bool isFallback, string hint, params StatRequirement[] requirements)
        {
            this.result = result;
            this.isFallback = isFallback;
            this.hint = hint;
            this.requirements = new List<StatRequirement>(requirements);
        }
    }
}
