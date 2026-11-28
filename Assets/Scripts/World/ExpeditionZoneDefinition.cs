using System;
using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.World
{
    /// <summary>One kind of wild creature a zone can throw at you, and what it leaves behind.</summary>
    [Serializable]
    public struct WildSpawn
    {
        public CreatureSpeciesDefinition species;
        [Min(0f), Tooltip("Relative chance against the other entries in the same table.")]
        public float weight;
        [Min(0.1f), Tooltip("Multiplier on the species' stats, before depth is applied.")]
        public float strength;
        [Tooltip("Dropped when it goes down.")]
        public ItemAmount[] loot;
        [Tooltip("Food it may drop when it goes down, each rolled on its own.")]
        public FoodDrop[] food;
    }

    /// <summary>A chance of some food off a beaten wild creature.</summary>
    [Serializable]
    public struct FoodDrop
    {
        public Care.FoodItemDefinition food;
        [Min(1)] public int amount;
        [Range(0f, 1f)] public float chance;
    }

    /// <summary>
    /// A place to explore (GDD §7). Zones are gated by trainer level, cost time to push through,
    /// and change with the clock: night brings different, harder creatures and different finds.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Expedition Zone", fileName = "Zone")]
    public class ExpeditionZoneDefinition : GameDefinition
    {
        [SerializeField, TextArea] string description;
        [SerializeField, Min(1), Tooltip("Trainer level needed before this zone opens up.")]
        int requiredPlayerLevel = 1;

        [Header("Wild creatures")]
        [SerializeField] List<WildSpawn> dayEncounters = new();
        [SerializeField, Tooltip("Left empty, the day table is used at night too.")]
        List<WildSpawn> nightEncounters = new();
        [SerializeField, Min(0f), Tooltip("Extra strength per step deeper into the zone.")]
        float strengthPerDepth = 0.25f;
        [SerializeField, Min(0f), Tooltip("Extra loot per step deeper, as a fraction.")]
        float lootPerDepth = 0.5f;
        [SerializeField, Min(1f), Tooltip("How much harder everything is at night.")]
        float nightStrength = 1.25f;

        [Header("Finds")]
        [SerializeField] List<ResourceNodeDefinition> nodes = new();
        [SerializeField, Min(1)] int nodesPerStep = 3;

        [SerializeField, Tooltip("Occasionally left behind by a beaten creature, on top of its usual loot.")]
        ItemAmount[] rareDrops = new ItemAmount[0];
        [SerializeField, Range(0f, 1f)] float rareDropChance = 0.35f;

        [Header("Travel (GDD §7: time is the real cost)")]
        [SerializeField, Min(0f)] float hoursToArrive = 2f;
        [SerializeField, Min(0f)] float hoursPerStepDeeper = 2f;
        [SerializeField, Min(0f), Tooltip("Hours to walk home, per step deep.")]
        float hoursHomePerStep = 1f;

        public string Description => description;
        public int RequiredPlayerLevel => requiredPlayerLevel;
        public IReadOnlyList<WildSpawn> DayEncounters => dayEncounters;
        public IReadOnlyList<WildSpawn> NightEncounters => nightEncounters.Count > 0 ? nightEncounters : dayEncounters;
        public IReadOnlyList<ResourceNodeDefinition> Nodes => nodes;
        public int NodesPerStep => nodesPerStep;
        public ItemAmount[] RareDrops => rareDrops;
        public float RareDropChance => rareDropChance;
        public float HoursToArrive => hoursToArrive;
        public float HoursPerStepDeeper => hoursPerStepDeeper;
        public float HoursHomePerStep => hoursHomePerStep;
        public float StrengthPerDepth => strengthPerDepth;
        public float LootPerDepth => lootPerDepth;
        public float NightStrength => nightStrength;

        public bool IsOpenTo(PlayerProgress player) => player.Level >= requiredPlayerLevel;

        /// <summary>Encounters available at this time of day.</summary>
        public IReadOnlyList<WildSpawn> EncountersFor(bool night) => night ? NightEncounters : DayEncounters;

        /// <summary>Nodes that can be found at this time of day.</summary>
        public List<ResourceNodeDefinition> NodesFor(bool night)
        {
            var available = new List<ResourceNodeDefinition>();
            foreach (var node in nodes)
                if (node != null && node.IsAvailable(night))
                    available.Add(node);
            return available;
        }

        internal void Init(int requiredPlayerLevel, List<WildSpawn> day, List<WildSpawn> night, List<ResourceNodeDefinition> nodes)
        {
            this.requiredPlayerLevel = requiredPlayerLevel;
            dayEncounters = day;
            nightEncounters = night;
            this.nodes = nodes;
        }
    }
}
