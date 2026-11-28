using System;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>What a job actually does when a creature works it.</summary>
    public enum WorkKind
    {
        /// <summary>Waters planted plots so they grow.</summary>
        Watering,
        /// <summary>
        /// Picks through odds and ends and turns up the sort of things found in chests out in the
        /// world, more and finer the more skilled it is. (Was Hauling.)
        /// </summary>
        Scavenging,
        /// <summary>Brings back any food, more and finer the more skilled it is.</summary>
        Foraging,
        /// <summary>Harvests ready plots and replants empty ones with each plot's chosen seed.</summary>
        Gardening,
        /// <summary>Fells trees: each shift brings back the job's product (wood).</summary>
        Lumbering,
        /// <summary>Breaks rock: each shift brings back the job's product (stone).</summary>
        Mining,
    }

    /// <summary>A base job creatures can be assigned to (GDD §8, Palworld-style work suitability).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Job", fileName = "Job")]
    public class JobDefinition : GameDefinition
    {
        [SerializeField] WorkKind kind = WorkKind.Scavenging;
        [SerializeField, TextArea] string description;
        [SerializeField, Tooltip("Lumbering and Mining: what each shift brings back (Wood, Stone). More the more skilled the worker.")]
        ItemDefinition product;
        [SerializeField, Tooltip("No longer used: scavengers now bring back chest-like finds by skill (see Gathering).")]
        ItemAmount[] dailyMaterials = new ItemAmount[0];
        [SerializeField, Tooltip("No longer used: foragers now bring back any food by skill (see Gathering and each food's gather tier).")]
        Care.FoodItemDefinition dailyFood;
        [SerializeField, Min(0)] int dailyFoodAmount = 1;
        [SerializeField, Min(1f), Tooltip("Hours of work in one shift, for a creature of suitability 1 working at full effort.")]
        float hoursPerShift = 24f;

        public WorkKind Kind => kind;
        public string Description => description;
        public ItemAmount[] DailyMaterials => dailyMaterials;
        public Care.FoodItemDefinition DailyFood => dailyFood;
        public int DailyFoodAmount => dailyFoodAmount;
        public float HoursPerShift => hoursPerShift;
        public ItemDefinition Product => product;

        internal void SetProduct(ItemDefinition item) => product = item;

        internal void Init(WorkKind kind, string description, ItemAmount[] dailyMaterials, Care.FoodItemDefinition dailyFood,
            int dailyFoodAmount, float hoursPerShift = 24f)
        {
            this.kind = kind;
            this.description = description;
            this.dailyMaterials = dailyMaterials;
            this.dailyFood = dailyFood;
            this.dailyFoodAmount = dailyFoodAmount;
            this.hoursPerShift = hoursPerShift;
        }
    }

    /// <summary>How good a species is at one job: 0 means it can't, 3 means it excels.</summary>
    [Serializable]
    public struct JobSuitability
    {
        public JobDefinition job;
        [Range(0, 3)] public int rank;
    }
}
