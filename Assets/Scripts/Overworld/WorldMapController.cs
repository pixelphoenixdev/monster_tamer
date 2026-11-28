using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Runs the World scene: works out which map the trainer is on, brings its chests, enemies
    /// and beds up to date for the day, draws it all, and puts the trainer where they came in
    /// (or back where they left off, after a battle).
    /// </summary>
    public class WorldMapController : MonoBehaviour
    {
        [SerializeField, Tooltip("Used when the scene is played directly, with no map chosen.")]
        WorldMapDefinition fallbackMap;
        [SerializeField] PlayerCharacter trainer;
        [SerializeField] CompanionFollower companion;
        [SerializeField] CameraFollow cameraFollow;
        [SerializeField] SpriteRenderer ground;

        [SerializeField, Min(0f), Tooltip("Seconds after arriving before enemies will chase.")]
        float arrivalGraceSeconds = 1.5f;

        [Header("Placeholder art")]
        [SerializeField] Sprite square;
        [SerializeField] Sprite circle;

        readonly List<GameObject> chestObjects = new();
        readonly List<GameObject> enemyObjects = new();
        readonly List<GameObject> bedObjects = new();
        readonly List<FieldNode> nodeObjects = new();
        readonly List<ExitZone> exits = new();
        CrewCompanionFollower crewCompanion;
        GameSession session;
        float grace;

        public static WorldMapController Current { get; private set; }

        public WorldMapDefinition Map { get; private set; }
        public MapState State { get; private set; }
        public PlayerCharacter Trainer => trainer;
        public CompanionFollower Companion => companion;
        public IReadOnlyList<GameObject> ChestObjects => chestObjects;
        public IReadOnlyList<GameObject> EnemyObjects => enemyObjects;
        public IReadOnlyList<GameObject> BedObjects => bedObjects;
        public IReadOnlyList<FieldNode> NodeObjects => nodeObjects;
        public CrewCompanionFollower CrewCompanion => crewCompanion;
        public IReadOnlyList<ExitZone> Exits => exits;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        void Start()
        {
            session = GameSession.Instance;
            var plan = session != null ? session.Travel : new TravelPlan();

            Map = Resolve(plan.MapId);
            plan.MapId = Map.Id;
            State = session != null ? session.World.For(Map.Id) : new MapState { mapId = Map.Id };

            // Coming back from a battle, the trainer never really left: today's map stays as it was.
            bool returning = plan.ReturnPosition != null;
            int day = session != null ? session.Clock.Day : 1;
            WorldPopulator.Refresh(Map, State, day, new System.Random(), trainerOnThisMap: returning);

            grace = Mathf.Max(arrivalGraceSeconds, plan.GraceSeconds);
            plan.GraceSeconds = 0f;
            Build();

            trainer.PlaceAt(returning ? plan.ReturnPosition.Value : ExitZone.OnEdge(plan.ArriveAt, Map.HalfExtents).arrival);
            trainer.InputEnabled = true;
            if (companion != null)
                companion.SnapTo(trainer.Position);
            crewCompanion.SnapTo(trainer.Position);
            plan.ReturnPosition = null;
        }

        WorldMapDefinition Resolve(string mapId)
        {
            var content = session != null ? session.Content : null;
            var map = content != null ? content.Get<WorldMapDefinition>(mapId) : null;
            return map != null ? map : fallbackMap;
        }

        void Build()
        {
            var half = Map.HalfExtents;
            ground.transform.localScale = new Vector3(half.x * 2f, half.y * 2f, 1f);
            ground.color = Map.GroundColor;

            trainer.SetBounds(Vector2.zero, half - new Vector2(0.2f, 0.2f));
            if (cameraFollow != null)
            {
                cameraFollow.Target = trainer.transform;
                cameraFollow.Area = Map.Bounds;
            }

            foreach (var exit in Map.Exits)
                SpawnExit(exit);
            foreach (var chest in State.chests)
                chestObjects.Add(SpawnChest(chest));
            foreach (var enemy in State.enemies)
                if (!enemy.defeated)
                    enemyObjects.Add(SpawnEnemy(enemy));
            foreach (var bed in State.beds)
                bedObjects.Add(SpawnBed(bed));
            foreach (var node in State.nodes)
                nodeObjects.Add(SpawnNode(node));

            crewCompanion = CrewCompanionFollower.Create(transform, circle);
        }

        GameObject SpawnNodeBody(FieldNodeState node) => node.kind switch
        {
            FieldNodeKind.Tree => Piece($"Tree {node.id}", node.Position, new Vector2(1.1f, 1.1f), circle, new Color(0.16f, 0.42f, 0.2f), 4),
            FieldNodeKind.Boulder => Piece($"Boulder {node.id}", node.Position, new Vector2(0.85f, 0.7f), circle, new Color(0.55f, 0.55f, 0.58f), 4),
            FieldNodeKind.ScrapPile => Piece($"Scrap pile {node.id}", node.Position, new Vector2(0.9f, 0.5f), square, new Color(0.55f, 0.38f, 0.28f), 4),
            _ => Piece($"Berry bush {node.id}", node.Position, new Vector2(0.7f, 0.6f), circle, new Color(0.5f, 0.22f, 0.45f), 4),
        };

        FieldNode SpawnNode(FieldNodeState node)
        {
            var go = SpawnNodeBody(node);
            var field = go.AddComponent<FieldNode>();
            field.Setup(node, Map, go.GetComponentInChildren<SpriteRenderer>());
            return field;
        }

        void SpawnExit(MapExit exit)
        {
            var (area, arrival) = ExitZone.OnEdge(exit.edge, Map.HalfExtents);
            string where = exit.target != null ? exit.target.DisplayName : "Home";
            var go = Piece($"Exit to {where}", area.center, area.size, square, new Color(0.86f, 0.77f, 0.5f), -5);
            var zone = go.AddComponent<ExitZone>();
            zone.Setup(exit.target, exit.arriveAt, area, arrival);
            exits.Add(zone);
        }

        GameObject SpawnChest(ChestState chest)
        {
            var go = Piece($"Chest {chest.id}", chest.Position, new Vector2(0.7f, 0.5f), square, new Color(0.75f, 0.52f, 0.2f), 5);
            if (session != null)
            {
                var content = session.Content;
                go.AddComponent<Chest>().Setup(chest, session.Base.Stock,
                    id => content != null ? content.Get<GameDefinition>(id) : null, go.GetComponentInChildren<SpriteRenderer>());
            }
            return go;
        }

        GameObject SpawnEnemy(EnemyState enemy)
        {
            var species = session != null && session.Content != null ? session.Content.Get<CreatureSpeciesDefinition>(enemy.speciesId) : null;
            var sprite = species != null && species.Sprite != null ? species.Sprite : circle;
            var color = species != null ? species.Color : new Color(0.8f, 0.3f, 0.3f);
            float size = Mathf.Lerp(0.5f, 0.8f, Mathf.InverseLerp(0.7f, 1.5f, enemy.strength));
            var go = Piece($"Enemy {enemy.id}", enemy.Position, new Vector2(size, size), sprite, color, 10);
            go.name = species != null ? species.DisplayName : go.name;
            var roamer = go.AddComponent<OverworldEnemy>();
            roamer.Setup(enemy, new Rect(-Map.HalfExtents + Vector2.one * 0.5f, (Map.HalfExtents - Vector2.one * 0.5f) * 2f), new System.Random());
            roamer.Touched += OnEnemyTouched;
            roamer.IgnoreTrainerUntil = Time.unscaledTime + grace;
            return go;
        }

        /// <summary>Raised when a roaming enemy reaches the trainer. The battle hand-off listens.</summary>
        public event System.Action<OverworldEnemy> EnemyTouched;

        void OnEnemyTouched(OverworldEnemy enemy)
        {
            EnemyTouched?.Invoke(enemy);
            if (fighting)
                return;
            fighting = true;
            WorldTravel.StartBattle(Encounter.From(Map.Id, enemy.State, trainer.Position), enemy.name);
        }

        bool fighting;

        GameObject SpawnBed(BedSpot spot)
        {
            var go = Piece("Bed", spot.Position, new Vector2(1.4f, 0.9f), square, new Color(0.45f, 0.5f, 0.75f), -4);
            go.AddComponent<Bed>();
            return go;
        }

        GameObject Piece(string name, Vector2 at, Vector2 size, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = body.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return go;
        }
    }
}
