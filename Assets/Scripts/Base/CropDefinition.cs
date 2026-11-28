using CreatureGame.Care;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// A crop grown on a farm plot (GDD §8). Crops are the farm's link to the creature: what
    /// they harvest into is food, and each food carries its own nutrients (GDD §5.5).
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Crop", fileName = "Crop")]
    public class CropDefinition : GameDefinition
    {
        [SerializeField] ItemDefinition seed;
        [SerializeField, Min(1f), Tooltip("Hours of well-watered growth before it can be harvested. Dry ground takes longer.")]
        float hoursToGrow = 48f;
        [SerializeField] FoodItemDefinition harvest;
        [SerializeField, Min(1)] int harvestAmount = 2;
        [SerializeField, Min(0), Tooltip("Seeds saved from the crop, so the farm can keep itself going.")]
        int seedsReturned = 1;

        public ItemDefinition Seed => seed;
        public float HoursToGrow => hoursToGrow;
        public FoodItemDefinition Harvest => harvest;
        public int HarvestAmount => harvestAmount;
        public int SeedsReturned => seedsReturned;

        internal void Init(ItemDefinition seed, float hoursToGrow, FoodItemDefinition harvest, int harvestAmount, int seedsReturned = 1)
        {
            this.seed = seed;
            this.hoursToGrow = hoursToGrow;
            this.harvest = harvest;
            this.harvestAmount = harvestAmount;
            this.seedsReturned = seedsReturned;
        }
    }
}
