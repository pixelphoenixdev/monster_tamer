using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// What's out in the world today, map by map: where the chests, enemies and beds are, and
    /// which chests are opened and which enemies beaten. Plain data, saved as it is, so a reload
    /// (or a battle and back) finds the world exactly as it was left. Positions are kept as
    /// separate floats because Unity's vectors don't round-trip through the JSON serializer.
    /// </summary>
    [Serializable]
    public class WorldState
    {
        public List<MapState> maps = new();

        /// <summary>The state of a map, created empty (never generated) the first time it's asked for.</summary>
        public MapState For(string mapId)
        {
            foreach (var map in maps)
                if (map.mapId == mapId)
                    return map;

            var created = new MapState { mapId = mapId };
            maps.Add(created);
            return created;
        }
    }

    [Serializable]
    public class MapState
    {
        public string mapId;
        /// <summary>The day the chests and enemies were placed. 0 means never.</summary>
        public int generatedDay;
        public List<ChestState> chests = new();
        public List<EnemyState> enemies = new();
        public List<BedSpot> beds = new();
        /// <summary>Trees, boulders, scrap piles and berry bushes. Empty in older saves until the map's next day.</summary>
        public List<FieldNodeState> nodes = new();

        public EnemyState Enemy(string id) => enemies.Find(e => e.id == id);
        public ChestState Chest(string id) => chests.Find(c => c.id == id);
        public FieldNodeState Node(string id) => nodes.Find(n => n.id == id);
    }

    /// <summary>Things out in the world that only a creature with the right work skill can gather from.</summary>
    public enum FieldNodeKind
    {
        /// <summary>Chopped with Lumbering, for wood.</summary>
        Tree,
        /// <summary>Broken with Mining, for stone.</summary>
        Boulder,
        /// <summary>Picked through with Scavenging: more and better than a common chest.</summary>
        ScrapPile,
        /// <summary>Picked with Foraging, for berries.</summary>
        BerryBush,
    }

    [Serializable]
    public class FieldNodeState
    {
        public string id;
        public FieldNodeKind kind;
        public float x, y;
        /// <summary>Gathered today; it's back with the map's next day.</summary>
        public bool used;

        [JsonIgnore] public Vector2 Position { get => new(x, y); set { x = value.x; y = value.y; } }
    }

    [Serializable]
    public class ChestState
    {
        public string id;
        public float x, y;
        public List<LootEntry> loot = new();
        public bool opened;

        [JsonIgnore] public Vector2 Position { get => new(x, y); set { x = value.x; y = value.y; } }
    }

    [Serializable]
    public class LootEntry
    {
        public string goodsId;
        public int amount;
    }

    [Serializable]
    public class EnemyState
    {
        public string id;
        public float x, y;
        public string speciesId;
        /// <summary>Which entry of the map's enemy table it came from, for its loot. -1 if unknown.</summary>
        public int spawnIndex = -1;
        public float strength = 1f;
        public bool defeated;

        [JsonIgnore] public Vector2 Position { get => new(x, y); set { x = value.x; y = value.y; } }
    }

    [Serializable]
    public class BedSpot
    {
        public float x, y;

        [JsonIgnore] public Vector2 Position { get => new(x, y); set { x = value.x; y = value.y; } }
    }
}
