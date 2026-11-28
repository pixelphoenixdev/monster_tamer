using CreatureGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Where the trainer is headed between scene loads: which map, arriving on which edge, or
    /// back to a spot they left (after a battle), or home. Lives on the session only for the
    /// hop between scenes; a restart always begins at the base.
    /// </summary>
    public class TravelPlan
    {
        /// <summary>The map the World scene should draw.</summary>
        public string MapId;
        public MapEdge ArriveAt = MapEdge.West;
        /// <summary>Set when coming back to a map mid-visit (after a battle): stand here instead of at an edge.</summary>
        public Vector2? ReturnPosition;
        /// <summary>Set when heading to the base from the world, so the trainer walks in at the gate.</summary>
        public bool ArrivingHome;
        /// <summary>Extra seconds the enemies leave the trainer alone on arrival, e.g. after running from a fight.</summary>
        public float GraceSeconds;
    }

    /// <summary>Moves the trainer between the base and the world's maps.</summary>
    public static class WorldTravel
    {
        /// <summary>Called with the scene name just before any travel loads it. The transition screen listens.</summary>
        public static event System.Action<string> Departing;

        static TravelPlan Plan => GameSession.Instance != null ? GameSession.Instance.Travel : null;

        /// <summary>Walks onto a map, arriving on one of its edges. A null map means home.</summary>
        public static void GoTo(WorldMapDefinition map, MapEdge arriveAt)
        {
            if (map == null)
            {
                GoHome();
                return;
            }

            var plan = Plan;
            if (plan != null)
            {
                plan.MapId = map.Id;
                plan.ArriveAt = arriveAt;
                plan.ReturnPosition = null;
                plan.ArrivingHome = false;
            }
            Load(SceneNames.World, map.DisplayName);
        }

        /// <summary>Back to a map mid-visit, standing where the trainer left it (after a battle).</summary>
        public static void ReturnTo(string mapId, Vector2 position)
        {
            var plan = Plan;
            if (plan != null)
            {
                plan.MapId = mapId;
                plan.ReturnPosition = position;
                plan.ArrivingHome = false;
            }
            Load(SceneNames.World, null);
        }

        /// <summary>Off to the arena to fight an enemy that caught the trainer.</summary>
        public static void StartBattle(Encounter encounter, string enemyName)
        {
            if (GameSession.Instance != null)
                GameSession.Instance.PendingEncounter = encounter;
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = false;
            Departing?.Invoke(null);
            TravelScreen.ShowMessage($"A wild {enemyName} attacks!");
            SceneManager.LoadSceneAsync(SceneNames.BattleArena);
        }

        public static void GoHome()
        {
            var plan = Plan;
            if (plan != null)
            {
                plan.ArrivingHome = true;
                plan.ReturnPosition = null;
            }
            Load(SceneNames.Base, "home");
        }

        static void Load(string scene, string destination)
        {
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = false;
            Departing?.Invoke(destination);
            if (destination != null)
                TravelScreen.Show(destination);
            // LoadSceneAsync: a plain LoadScene can silently not happen when triggered from some contexts.
            SceneManager.LoadSceneAsync(scene);
        }
    }
}
