using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Care
{
    /// <summary>
    /// A simple care activity (bathe, play, nurse, praise, correct...) described entirely by its
    /// effects (GDD §5.4). Feeding, training and sleep have their own rules in <see cref="CareSystem"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Care Action", fileName = "CareAction")]
    public class CareActionDefinition : GameDefinition
    {
        [SerializeField, TextArea] string description;
        [SerializeField, Min(0f)] float timeCostHours = 1f;
        [SerializeField, Tooltip("Stat changes, including Stress.")] List<StatChange> statChanges = new();
        [SerializeField] float fatigueChange;
        [SerializeField] float fullnessChange;
        [SerializeField, Range(0f, 1f), Tooltip("HP fraction restored.")] float hpRestore;
        [SerializeField, Tooltip("Resets the overtraining count, like sleep does.")] bool countsAsRest;
        [SerializeField, Tooltip("Only available right after a battle, and uses up that chance (Praise / Correct).")]
        bool requiresBattleFeedback;

        public string Description => description;
        public float TimeCostHours => timeCostHours;
        public IReadOnlyList<StatChange> StatChanges => statChanges;
        public float FatigueChange => fatigueChange;
        public float FullnessChange => fullnessChange;
        public float HpRestore => hpRestore;
        public bool CountsAsRest => countsAsRest;
        public bool RequiresBattleFeedback => requiresBattleFeedback;

        internal void Init(float timeCostHours, IEnumerable<StatChange> statChanges, float fatigueChange, float fullnessChange,
            float hpRestore, bool countsAsRest, bool requiresBattleFeedback)
        {
            this.timeCostHours = timeCostHours;
            this.statChanges = new List<StatChange>(statChanges);
            this.fatigueChange = fatigueChange;
            this.fullnessChange = fullnessChange;
            this.hpRestore = hpRestore;
            this.countsAsRest = countsAsRest;
            this.requiresBattleFeedback = requiresBattleFeedback;
        }
    }
}
