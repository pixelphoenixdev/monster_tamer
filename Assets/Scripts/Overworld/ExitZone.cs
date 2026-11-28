using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A gap at the edge of an area: walk into it and you travel to the map (or home) beyond.
    /// Checked against the trainer's position rather than with physics. It also marks where a
    /// trainer arriving through it stands.
    /// </summary>
    public class ExitZone : MonoBehaviour
    {
        [SerializeField, Tooltip("Where it leads. Empty means home to the base.")]
        WorldMapDefinition target;
        [SerializeField, Tooltip("Which edge of the target map you arrive on.")]
        MapEdge arriveAt = MapEdge.West;
        [SerializeField, Tooltip("The area that sends you through, in world space.")]
        Rect area = new(7.2f, -1.5f, 0.8f, 3f);
        [SerializeField, Tooltip("Where someone coming in through here stands, in world space.")]
        Vector2 arrivalPoint = new(6f, 0f);
        [SerializeField, Tooltip("The base's gate: a trainer coming home from the world walks in here.")]
        bool homeGate;

        bool used;

        void Start()
        {
            var session = Core.GameSession.Instance;
            if (!homeGate || session == null || !session.Travel.ArrivingHome)
                return;
            session.Travel.ArrivingHome = false;
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.PlaceAt(arrivalPoint);
        }

        public WorldMapDefinition Target => target;
        public MapEdge ArriveAt => arriveAt;
        public Rect Area => area;
        public Vector2 ArrivalPoint => arrivalPoint;

        public void Setup(WorldMapDefinition target, MapEdge arriveAt, Rect area, Vector2 arrivalPoint, bool homeGate = false)
        {
            this.target = target;
            this.arriveAt = arriveAt;
            this.area = area;
            this.arrivalPoint = arrivalPoint;
            this.homeGate = homeGate;
        }

        void Update()
        {
            var trainer = PlayerCharacter.Current;
            if (used || trainer == null || !trainer.InputEnabled)
                return;
            if (area.Contains(trainer.Position))
                Use();
        }

        public void Use()
        {
            if (used)
                return;
            used = true;
            WorldTravel.GoTo(target, arriveAt);
        }

        /// <summary>A gap in the middle of an edge of a centred area, and the spot just inside it.</summary>
        public static (Rect area, Vector2 arrival) OnEdge(MapEdge edge, Vector2 halfExtents, float gapLength = 3f, float depth = 0.8f, float inset = 1.8f)
        {
            float hx = halfExtents.x, hy = halfExtents.y, half = gapLength / 2f;
            return edge switch
            {
                MapEdge.West => (new Rect(-hx, -half, depth, gapLength), new Vector2(-hx + inset, 0f)),
                MapEdge.East => (new Rect(hx - depth, -half, depth, gapLength), new Vector2(hx - inset, 0f)),
                MapEdge.North => (new Rect(-half, hy - depth, gapLength, depth), new Vector2(0f, hy - inset)),
                _ => (new Rect(-half, -hy, gapLength, depth), new Vector2(0f, -hy + inset)),
            };
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            Gizmos.DrawCube(area.center, area.size);
            Gizmos.DrawWireSphere(arrivalPoint, 0.3f);
        }
    }
}
