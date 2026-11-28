using CreatureGame.Base;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.World
{
    /// <summary>When something can be found out in the world (GDD §7).</summary>
    public enum TimeOfDayAvailability
    {
        Always,
        DayOnly,
        NightOnly,
    }

    /// <summary>Something harvestable out in a zone: deadwood, an outcrop, a night-blooming plant.</summary>
    [CreateAssetMenu(menuName = "Creature Game/Resource Node", fileName = "Node")]
    public class ResourceNodeDefinition : GameDefinition
    {
        [SerializeField] Sprite sprite;
        [SerializeField] Color color = Color.white;
        [SerializeField] TimeOfDayAvailability availability = TimeOfDayAvailability.Always;
        [SerializeField] ItemAmount[] yields = new ItemAmount[0];
        [SerializeField, Min(0f)] float harvestHours = 0.5f;

        public Sprite Sprite => sprite;
        public Color Color => color;
        public TimeOfDayAvailability Availability => availability;
        public ItemAmount[] Yields => yields;
        public float HarvestHours => harvestHours;

        public bool IsAvailable(bool night) => availability switch
        {
            TimeOfDayAvailability.DayOnly => !night,
            TimeOfDayAvailability.NightOnly => night,
            _ => true,
        };

        internal void Init(TimeOfDayAvailability availability, ItemAmount[] yields, float harvestHours)
        {
            this.availability = availability;
            this.yields = yields;
            this.harvestHours = harvestHours;
        }
    }
}
