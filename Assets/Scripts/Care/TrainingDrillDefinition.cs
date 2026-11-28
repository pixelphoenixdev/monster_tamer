using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Care
{
    /// <summary>
    /// A training drill that raises one stat (GDD §5.4). Drills tied to a nutrient burn banked
    /// reserves of it: the more is banked, the bigger the gain (GDD §5.5).
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Training Drill", fileName = "Drill")]
    public class TrainingDrillDefinition : GameDefinition
    {
        [SerializeField] StatId stat = StatId.Attack;
        [SerializeField, Tooltip("None = the drill always gets its full gain.")]
        Nutrient nutrient = Nutrient.Protein;

        [SerializeField, Min(0f), Tooltip("Gain with no nutrient banked.")]
        float baseGain = 1f;
        [SerializeField, Min(0f), Tooltip("Extra gain when a full serving of the nutrient is burned.")]
        float reserveBonusGain = 3f;
        [SerializeField, Min(0f), Tooltip("Nutrient burned per session for the full bonus.")]
        float nutrientUse = 30f;

        [SerializeField, Min(0f)] float timeCostHours = 2f;
        [SerializeField] float fatigueChange = 12f;
        [SerializeField] float fullnessChange = -8f;
        [SerializeField] List<StatChange> sideEffects = new();

        public StatId Stat => stat;
        public Nutrient Nutrient => nutrient;
        public float BaseGain => baseGain;
        public float ReserveBonusGain => reserveBonusGain;
        public float NutrientUse => nutrientUse;
        public float TimeCostHours => timeCostHours;
        public float FatigueChange => fatigueChange;
        public float FullnessChange => fullnessChange;
        public IReadOnlyList<StatChange> SideEffects => sideEffects;

        internal void Init(StatId stat, Nutrient nutrient, float baseGain, float reserveBonusGain, float nutrientUse,
            float timeCostHours, float fatigueChange, float fullnessChange)
        {
            this.stat = stat;
            this.nutrient = nutrient;
            this.baseGain = baseGain;
            this.reserveBonusGain = reserveBonusGain;
            this.nutrientUse = nutrientUse;
            this.timeCostHours = timeCostHours;
            this.fatigueChange = fatigueChange;
            this.fullnessChange = fullnessChange;
        }
    }
}
