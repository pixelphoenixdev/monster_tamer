using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// One farm plot (GDD §8). Each plot holds water that drains away over time, and a crop only
    /// grows as fast as the ground is damp: fully when it's well watered, slower as it dries, and
    /// not at all once it's bone dry. Keeping it watered is the job creature labour takes over.
    /// </summary>
    public class FarmPlot
    {
        public const float MaxWater = 100f;

        public CropDefinition Crop { get; private set; }

        /// <summary>What a gardener plants here whenever it's empty. Null leaves it to the player.</summary>
        public CropDefinition AutoCrop { get; set; }

        /// <summary>0-100, draining over time.</summary>
        public float Water { get; private set; }

        /// <summary>0-1 towards harvest.</summary>
        public float Growth { get; private set; }

        public bool IsEmpty => Crop == null;
        public bool IsReady => Crop != null && Growth >= 1f;

        public void Plant(CropDefinition crop)
        {
            Crop = crop;
            Growth = 0f;
        }

        public void AddWater(float amount) => Water = Mathf.Clamp(Water + amount, 0f, MaxWater);

        /// <summary>Worth watering: growing, and not already soaked.</summary>
        public bool WantsWater(float soakedAt) => Crop != null && !IsReady && Water < soakedAt;

        /// <summary>
        /// How fast the crop grows at this much water (GDD §8): full pace on damp ground,
        /// halved as it dries out, a crawl when nearly dry, and nothing at all when empty.
        /// </summary>
        public static float GrowthSpeed(float water, BaseRules rules)
        {
            if (water > rules.dampWater) return 1f;
            if (water > rules.dryingWater) return rules.dryingGrowthSpeed;
            if (water > rules.parchedWater) return rules.parchedGrowthSpeed;
            return 0f;
        }

        public float CurrentGrowthSpeed(BaseRules rules) => GrowthSpeed(Water, rules);

        /// <summary>Time passing: the ground dries out and whatever is planted creeps along.</summary>
        public void PassTime(float hours, BaseRules rules)
        {
            Water = Mathf.Max(0f, Water - rules.waterDrainPerHour * hours);

            if (Crop == null || IsReady)
                return;

            Growth = Mathf.Clamp01(Growth + hours / Crop.HoursToGrow * GrowthSpeed(Water, rules));
        }

        public CropDefinition Harvest()
        {
            var harvested = IsReady ? Crop : null;
            if (harvested != null)
                Clear();
            return harvested;
        }

        public void Clear()
        {
            Crop = null;
            Growth = 0f;
        }

        internal void Restore(CropDefinition crop, float water, float growth, CropDefinition autoCrop = null)
        {
            Crop = crop;
            AutoCrop = autoCrop;
            Water = Mathf.Clamp(water, 0f, MaxWater);
            Growth = Mathf.Clamp01(growth);
        }
    }
}
