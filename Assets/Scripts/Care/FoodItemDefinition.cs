using System;
using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Care
{
    /// <summary>
    /// A food. Every food does three things (GDD §5.5): a temporary buff, Fullness, and
    /// banked nutrients that power up later training.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Food", fileName = "Food")]
    public class FoodItemDefinition : GameDefinition
    {
        [Serializable]
        public struct Buff
        {
            public StatId stat;
            [Tooltip("0 = no buff.")] public float amount;
            [Min(0f)] public float durationHours;
        }

        /// <summary>What a meal does for a working crew member (GDD §8), as opposed to the raised creature.</summary>
        [Serializable]
        public struct CrewEffect
        {
            [Tooltip("Stamina restored when a crew member eats it.")] public float stamina;
            [Tooltip("Stress taken off.")] public float stressRelief;
            [Min(1f), Tooltip("Work-speed multiplier while it lasts. 1 = no boost.")] public float speedBoost;
            [Min(0f)] public float boostHours;
        }

        [SerializeField, Min(0f)] float fullness = 25f;
        [SerializeField] List<NutrientAmount> nutrients = new();
        [SerializeField] Buff buff;
        [SerializeField, Tooltip("Immediate stat changes, e.g. a treat raising Loyalty.")]
        List<StatChange> statChanges = new();
        [SerializeField, Min(0f)] float timeCostHours = 0.25f;

        [SerializeField, Tooltip("What it does for a crew member who eats it from the tray.")]
        CrewEffect crewEffect;

        [SerializeField, Range(0, 3), Tooltip("What a forager must be skilled at to bring it back: 1 common, 2 good, 3 fine. 0 = never foraged.")]
        int gatherTier;

        public CrewEffect ForCrew => crewEffect;
        public int GatherTier { get => gatherTier; internal set => gatherTier = value; }
        public float Fullness => fullness;
        public IReadOnlyList<NutrientAmount> Nutrients => nutrients;
        public Buff TemporaryBuff => buff;
        public bool HasBuff => buff.amount != 0f && buff.durationHours > 0f;
        public IReadOnlyList<StatChange> StatChanges => statChanges;
        public float TimeCostHours => timeCostHours;

        internal void Init(float fullness, IEnumerable<NutrientAmount> nutrients, Buff buff, IEnumerable<StatChange> statChanges, float timeCostHours)
        {
            this.fullness = fullness;
            this.nutrients = new List<NutrientAmount>(nutrients);
            this.buff = buff;
            this.statChanges = new List<StatChange>(statChanges);
            this.timeCostHours = timeCostHours;
        }
    }
}
