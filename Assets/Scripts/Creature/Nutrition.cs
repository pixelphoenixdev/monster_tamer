using System;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>
    /// Nutrients banked from food (GDD §5.5). Each trainable combat stat draws on one:
    /// Attack → Protein, MaxHP/Stamina → Carbs, Defense → Fat, Speed → Fiber.
    /// </summary>
    public enum Nutrient
    {
        None,
        Protein,
        Carbs,
        Fat,
        Fiber,
    }

    [Serializable]
    public struct NutrientAmount
    {
        public Nutrient nutrient;
        [Min(0f)] public float amount;
    }

    /// <summary>A flat change to one stat, used by food, care actions and drills.</summary>
    [Serializable]
    public struct StatChange
    {
        public StatId stat;
        public float amount;
    }
}
