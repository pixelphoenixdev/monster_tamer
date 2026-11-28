using System.Collections.Generic;
using CreatureGame.Battle;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.World
{
    /// <summary>
    /// Runs an expedition (GDD §7). The zone is a live arena: wild creatures roam it, finds are
    /// scattered about, and the clock keeps running, so every minute out here is a minute off the
    /// creature's life. Pushing deeper costs hours and raises the stakes; walking home costs more
    /// the further in you went.
    /// </summary>
    public class ExpeditionController : MonoBehaviour
    {
        [SerializeField] BattleSessionLink link;
        [SerializeField] BattleCommander commander;
        [SerializeField] CaptureController capture;
        [SerializeField] BattleDebugOverlay overlay;
        [SerializeField] Combatant wildCreaturePrefab;

        [Header("Zone")]
        [SerializeField, Tooltip("Used when the scene is played directly, with no zone chosen at the base.")]
        ExpeditionZoneDefinition fallbackZone;
        [SerializeField] Vector2 zoneHalfExtents = new(7f, 4f);
        [SerializeField, Min(0f)] float respawnDelay = 3f;
        [SerializeField, Min(0.5f)] float harvestRange = 1.5f;

        [Header("Keys")]
        [SerializeField] Key deeperKey = Key.G;
        [SerializeField] Key harvestKey = Key.H;

        readonly List<ResourceNode> nodes = new();
        GameSession session;
        Combatant wild;
        WildSpawn currentSpawn;
        float respawnAt;

        public ExpeditionZoneDefinition Zone { get; private set; }
        public int Depth { get; private set; }
        public bool IsNight => session != null && session.Care.IsNight;
        public Combatant Wild => wild;
        public IReadOnlyList<ResourceNode> Nodes => nodes;
        /// <summary>The latest thing worth telling the player, for the HUD.</summary>
        public string Notice { get; private set; }

        public float HoursHome => Zone != null ? ExpeditionRules.HoursHome(Zone, Depth) : 0f;

        void Start()
        {
            session = GameSession.Instance;
            Zone = session != null && session.PendingZone != null ? session.PendingZone : fallbackZone;

            if (session != null && Zone != null)
            {
                session.Clock.AdvanceHours(Zone.HoursToArrive);
                Notice = $"Reached {Zone.DisplayName} after {Zone.HoursToArrive:0.#}h.";
                link.ExtraHoursOnLeave = () => HoursHome; // the walk back, however deep we got
            }

            ScatterNodes();
            SpawnWild();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || Zone == null)
                return;

            if (keyboard[deeperKey].wasPressedThisFrame)
                PushDeeper();
            if (keyboard[harvestKey].wasPressedThisFrame)
                HarvestNearest();

            if (wild == null || wild.IsDead)
            {
                if (respawnAt > 0f && Time.time >= respawnAt)
                    SpawnWild();
            }
        }

        /// <summary>One step further in: costs hours, and everything out here gets tougher.</summary>
        public void PushDeeper()
        {
            Depth++;
            session.Clock.AdvanceHours(Zone.HoursPerStepDeeper);
            ScatterNodes();
            SpawnWild();
            Notice = $"Pushed deeper: depth {Depth}. {HoursHome:0.#}h from home now.";
        }

        public void HarvestNearest()
        {
            Vector2 at = commander.Creature.Position;
            ResourceNode nearest = null;
            float best = harvestRange;
            foreach (var node in nodes)
            {
                if (node.Harvested)
                    continue;
                float distance = node.DistanceTo(at);
                if (distance <= best)
                {
                    best = distance;
                    nearest = node;
                }
            }

            if (nearest == null)
            {
                Notice = "Nothing within reach to gather.";
                return;
            }

            var report = new List<string>();
            ExpeditionRules.GrantLoot(session.Base.Stock, nearest.Definition.Yields, Zone, Depth, report);
            session.Clock.AdvanceHours(nearest.Definition.HarvestHours);
            nearest.MarkHarvested();
            Notice = $"Gathered {string.Join(", ", report)}.";
        }

        void ScatterNodes()
        {
            foreach (var node in nodes)
                Destroy(node.gameObject);
            nodes.Clear();

            var available = Zone.NodesFor(IsNight);
            if (available.Count == 0)
                return;

            for (int i = 0; i < Zone.NodesPerStep; i++)
            {
                var definition = available[Random.Range(0, available.Count)];
                var node = new GameObject("Node").AddComponent<ResourceNode>();
                node.transform.SetParent(transform);
                node.Setup(definition, RandomPoint());
                nodes.Add(node);
            }
        }

        void SpawnWild()
        {
            respawnAt = 0f;
            var table = Zone.EncountersFor(IsNight);
            var picked = ExpeditionRules.PickEncounter(table, Random.value);
            if (picked == null)
                return;

            currentSpawn = picked.Value;
            if (wild == null)
            {
                wild = Instantiate(wildCreaturePrefab, RandomPoint(), Quaternion.identity);
                wild.Died += OnWildDown;
            }

            Dress(wild, currentSpawn);
            wild.Revive(RandomPoint());
            capture.SetTarget(wild);
            overlay.SetEnemy(wild);
        }

        /// <summary>Makes the spawned creature into this species, at the strength this depth deserves.</summary>
        void Dress(Combatant creature, WildSpawn spawn) =>
            WildCreature.Dress(creature, spawn.species,
                ExpeditionRules.Strength(spawn, Zone, Depth, IsNight) * WildCreature.AgeScale(session));

        void OnWildDown(Combatant down)
        {
            var report = new List<string>();
            ExpeditionRules.GrantLoot(session.Base.Stock, currentSpawn.loot, Zone, Depth, report);
            ExpeditionRules.GrantFood(session.Base.Stock, currentSpawn.food, Zone, Depth, () => Random.value, report);

            // Sometimes it leaves something rarer behind, like a capture crystal.
            if (Zone.RareDrops.Length > 0 && Random.value < Zone.RareDropChance)
            {
                var drop = Zone.RareDrops[Random.Range(0, Zone.RareDrops.Length)];
                session.Base.Stock.Add(drop.item, drop.amount);
                report.Add($"{drop.amount} x {drop.item.DisplayName}");
            }
            Notice = report.Count > 0
                ? $"{down.name} went down. Took {string.Join(", ", report)}."
                : $"{down.name} went down.";
            respawnAt = Time.time + respawnDelay;
        }

        Vector2 RandomPoint() => new(
            Random.Range(-zoneHalfExtents.x, zoneHalfExtents.x),
            Random.Range(-zoneHalfExtents.y, zoneHalfExtents.y));

        void OnDestroy()
        {
            if (wild != null)
                wild.Died -= OnWildDown;
        }
    }
}
