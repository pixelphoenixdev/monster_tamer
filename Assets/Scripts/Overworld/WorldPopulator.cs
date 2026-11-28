using System.Collections.Generic;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Scatters a map's chests, enemies, beds and field nodes (trees, boulders, scrap, bushes) for the day (the what and the where are both
    /// random), and decides when that happens: once a new day has begun, but never while the
    /// trainer is standing on the map, so nothing changes under their feet.
    /// </summary>
    public static class WorldPopulator
    {
        /// <summary>Keeps things this far in from the edges, clear of the exits the trainer arrives by.</summary>
        public const float EdgeMargin = 2f;
        /// <summary>How far apart things try to be placed.</summary>
        public const float Spacing = 1.5f;
        /// <summary>How far enemies try to keep from where the trainer walks in, so nothing pounces on arrival.</summary>
        public const float EnemyClearance = 4.5f;

        /// <summary>
        /// Regenerates the map if it's due: never generated, or generated on an earlier day with
        /// the trainer elsewhere. Returns true if it did.
        /// </summary>
        public static bool Refresh(WorldMapDefinition map, MapState state, int day, System.Random rng, bool trainerOnThisMap)
        {
            bool never = state.generatedDay == 0;
            if (state.generatedDay == day || (!never && trainerOnThisMap))
                return false;

            Generate(map, state, day, rng);
            return true;
        }

        public static void Generate(WorldMapDefinition map, MapState state, int day, System.Random rng)
        {
            state.generatedDay = day;
            state.chests.Clear();
            state.enemies.Clear();
            state.beds.Clear();
            var taken = new List<Vector2>();

            int chests = Between(rng, map.ChestCount);
            for (int i = 0; i < chests && map.ChestLootTable.Count > 0; i++)
            {
                var chest = new ChestState { id = $"{map.Id}-d{day}-chest{i}", Position = FreeSpot(map, rng, taken) };
                int things = Mathf.Max(1, Between(rng, map.LootPerChest));
                for (int n = 0; n < things; n++)
                {
                    int pick = PickIndex(map.ChestLootTable, loot => loot.weight, rng);
                    if (pick < 0)
                        break;
                    var loot = map.ChestLootTable[pick];
                    if (loot.goods == null)
                        continue;
                    chest.loot.Add(new LootEntry { goodsId = loot.goods.Id, amount = Between(rng, Mathf.Max(1, loot.min), Mathf.Max(1, loot.max)) });
                }
                state.chests.Add(chest);
            }

            var arrivals = new List<Vector2>();
            foreach (MapEdge edge in System.Enum.GetValues(typeof(MapEdge)))
                arrivals.Add(ExitZone.OnEdge(edge, map.HalfExtents).arrival);

            int enemies = Between(rng, map.EnemyCount);
            for (int i = 0; i < enemies && map.Enemies.Count > 0; i++)
            {
                int pick = PickIndex(map.Enemies, spawn => spawn.species != null ? spawn.weight : 0f, rng);
                if (pick < 0)
                    break;
                var spawn = map.Enemies[pick];
                state.enemies.Add(new EnemyState
                {
                    id = $"{map.Id}-d{day}-enemy{i}",
                    Position = FreeSpot(map, rng, taken, arrivals, EnemyClearance),
                    speciesId = spawn.species.Id,
                    spawnIndex = pick,
                    strength = (spawn.strength <= 0f ? 1f : spawn.strength) * map.EnemyStrength,
                });
            }

            if (rng.NextDouble() < map.BedChance)
                state.beds.Add(new BedSpot { Position = FreeSpot(map, rng, taken) });

            // Trees, boulders, scrap piles and berry bushes, for a creature with the skill to use them.
            state.nodes.Clear();
            foreach (FieldNodeKind kind in System.Enum.GetValues(typeof(FieldNodeKind)))
            {
                int count = Between(rng, map.CountOf(kind));
                for (int i = 0; i < count; i++)
                    state.nodes.Add(new FieldNodeState
                    {
                        id = $"{map.Id}-d{day}-{kind}{i}",
                        kind = kind,
                        Position = FreeSpot(map, rng, taken),
                    });
            }
        }

        /// <summary>
        /// A random spot inside the map's margins, trying to keep clear of what's already placed
        /// (and, optionally, a wider berth around some points).
        /// </summary>
        static Vector2 FreeSpot(WorldMapDefinition map, System.Random rng, List<Vector2> taken, List<Vector2> avoid = null, float avoidRadius = 0f)
        {
            var half = map.HalfExtents;
            float mx = Mathf.Max(0f, half.x - EdgeMargin), my = Mathf.Max(0f, half.y - EdgeMargin);
            Vector2 spot = default;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                spot = new Vector2(Range(rng, -mx, mx), Range(rng, -my, my));
                bool spaced = taken.TrueForAll(other => Vector2.Distance(other, spot) >= Spacing);
                bool clear = avoid == null || avoid.TrueForAll(point => Vector2.Distance(point, spot) >= avoidRadius);
                if (spaced && clear)
                    break;
            }
            taken.Add(spot);
            return spot;
        }

        static int PickIndex<T>(IReadOnlyList<T> table, System.Func<T, float> weight, System.Random rng)
        {
            float total = 0f;
            foreach (var entry in table)
                total += Mathf.Max(0f, weight(entry));
            if (total <= 0f)
                return -1;

            float threshold = (float)rng.NextDouble() * total;
            for (int i = 0; i < table.Count; i++)
            {
                threshold -= Mathf.Max(0f, weight(table[i]));
                if (threshold < 0f)
                    return i;
            }
            return table.Count - 1;
        }

        static int Between(System.Random rng, Vector2Int range) => Between(rng, range.x, range.y);
        static int Between(System.Random rng, int min, int max) => max <= min ? min : rng.Next(min, max + 1);
        static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
