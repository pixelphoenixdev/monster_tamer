using System;
using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.World;
using UnityEngine;

namespace CreatureGame.Overworld
{
    public enum MapEdge { North, East, South, West }

    /// <summary>A way off a map, along one of its edges, leading to another map or home.</summary>
    [Serializable]
    public struct MapExit
    {
        public MapEdge edge;
        [Tooltip("Where it leads. Empty means home to the base.")]
        public WorldMapDefinition target;
        [Tooltip("Which edge of the target map you arrive on. Ignored for the base.")]
        public MapEdge arriveAt;
    }

    /// <summary>Something a chest can hold: an item or a food, in a random amount.</summary>
    [Serializable]
    public struct ChestLoot
    {
        [Tooltip("An item or a food.")]
        public GameDefinition goods;
        [Min(1)] public int min;
        [Min(1)] public int max;
        [Min(0f), Tooltip("Relative chance against the other entries.")]
        public float weight;
    }

    /// <summary>
    /// One map of the overworld: its size and look, where its exits lead, and what can turn up
    /// on it each day (roaming enemies, treasure chests, the odd bed). The World scene draws
    /// whichever map the trainer is on from one of these.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/World Map", fileName = "Map")]
    public class WorldMapDefinition : GameDefinition
    {
        [SerializeField, TextArea] string description;

        [Header("Layout")]
        [SerializeField, Tooltip("Half size of the walkable area, centred on the origin.")]
        Vector2 halfExtents = new(12f, 7f);
        [SerializeField] Color groundColor = new(0.36f, 0.52f, 0.3f);
        [SerializeField] List<MapExit> exits = new();

        [Header("Roaming enemies")]
        [SerializeField] List<WildSpawn> enemies = new();
        [SerializeField, Tooltip("How many roam the map each day (inclusive).")]
        Vector2Int enemyCount = new(2, 4);
        [SerializeField, Min(0.1f), Tooltip("Multiplier on every enemy's strength here.")]
        float enemyStrength = 1f;

        [Header("Treasure chests")]
        [SerializeField] List<ChestLoot> chestLoot = new();
        [SerializeField, Tooltip("How many chests turn up each day (inclusive).")]
        Vector2Int chestCount = new(1, 3);
        [SerializeField, Tooltip("How many things each chest holds (inclusive).")]
        Vector2Int lootPerChest = new(1, 2);

        [Header("Beds")]
        [SerializeField, Range(0f, 1f), Tooltip("Chance each day that a bed turns up somewhere on the map.")]
        float bedChance = 0.35f;

        [Header("Gathering (needs a creature with the work skill)")]
        [SerializeField, Tooltip("Trees each day (inclusive). Chopped with Lumbering for wood.")]
        Vector2Int treeCount = new(2, 4);
        [SerializeField, Tooltip("Boulders each day (inclusive). Broken with Mining for stone.")]
        Vector2Int boulderCount = new(1, 3);
        [SerializeField, Tooltip("Scrap piles each day (inclusive). Picked through with Scavenging: more and better than a chest, from this map's chest loot.")]
        Vector2Int scrapPileCount = new(0, 2);
        [SerializeField, Tooltip("Berry bushes each day (inclusive). Picked with Foraging for berries.")]
        Vector2Int berryBushCount = new(1, 3);

        public string Description => description;
        public Vector2 HalfExtents => halfExtents;
        public Rect Bounds => new(-halfExtents, halfExtents * 2f);
        public Color GroundColor => groundColor;
        public IReadOnlyList<MapExit> Exits => exits;
        public IReadOnlyList<WildSpawn> Enemies => enemies;
        public Vector2Int EnemyCount => enemyCount;
        public float EnemyStrength => enemyStrength;
        public IReadOnlyList<ChestLoot> ChestLootTable => chestLoot;
        public Vector2Int ChestCount => chestCount;
        public Vector2Int LootPerChest => lootPerChest;
        public float BedChance => bedChance;

        /// <summary>How many of this kind of field node turn up each day (inclusive).</summary>
        public Vector2Int CountOf(FieldNodeKind kind) => kind switch
        {
            FieldNodeKind.Tree => treeCount,
            FieldNodeKind.Boulder => boulderCount,
            FieldNodeKind.ScrapPile => scrapPileCount,
            _ => berryBushCount,
        };

        internal void SetNodeCounts(Vector2Int trees, Vector2Int boulders, Vector2Int scrapPiles, Vector2Int berryBushes)
        {
            treeCount = trees;
            boulderCount = boulders;
            scrapPileCount = scrapPiles;
            berryBushCount = berryBushes;
        }

        /// <summary>The exit along an edge, if the map has one there.</summary>
        public bool TryGetExit(MapEdge edge, out MapExit exit)
        {
            foreach (var candidate in exits)
                if (candidate.edge == edge)
                {
                    exit = candidate;
                    return true;
                }
            exit = default;
            return false;
        }

        internal void Init(Vector2 halfExtents, List<MapExit> exits, List<WildSpawn> enemies, Vector2Int enemyCount,
            List<ChestLoot> chestLoot, Vector2Int chestCount, Vector2Int lootPerChest, float bedChance)
        {
            this.halfExtents = halfExtents;
            this.exits = exits;
            this.enemies = enemies;
            this.enemyCount = enemyCount;
            this.chestLoot = chestLoot;
            this.chestCount = chestCount;
            this.lootPerChest = lootPerChest;
            this.bedChance = bedChance;
        }
    }
}
