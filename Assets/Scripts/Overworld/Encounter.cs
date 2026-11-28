using System;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A fight picked up out in the world: which roaming enemy, from which map, and where the
    /// trainer was standing, so they can be put back there afterwards. Carried on the session
    /// across the trip to the arena and back.
    /// </summary>
    [Serializable]
    public class Encounter
    {
        public string mapId;
        public string enemyId;
        public string speciesId;
        /// <summary>The entry in the map's enemy table, for its loot.</summary>
        public int spawnIndex = -1;
        public float strength = 1f;
        public Vector2 returnPosition;

        public static Encounter From(string mapId, EnemyState enemy, Vector2 trainerPosition) => new()
        {
            mapId = mapId,
            enemyId = enemy.id,
            speciesId = enemy.speciesId,
            spawnIndex = enemy.spawnIndex,
            strength = enemy.strength,
            returnPosition = trainerPosition,
        };
    }
}
