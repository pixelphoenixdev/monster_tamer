using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>The creature pottering around the base: wanders while awake, curls up on its bed asleep.</summary>
    public class BaseCreatureAvatar : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] Transform bed;
        [SerializeField, Tooltip("Shown before the egg hatches.")] Sprite eggSprite;
        [SerializeField] Color eggColor = new(0.95f, 0.93f, 0.85f);
        [SerializeField, Tooltip("Half size of the wander area, centred on the origin.")]
        Vector2 wanderHalfExtents = new(6f, 3.5f);
        [SerializeField, Min(0f)] float moveSpeed = 1.5f;
        [SerializeField, Min(0f)] float maxPause = 3f;

        Vector2 target;
        bool pausing;
        float moveAgainAt;

        void Awake() => target = transform.position;

        void Update()
        {
            var session = GameSession.Instance;
            bool asleep = session != null && session.Creature.IsAsleep;
            ShowForm(session);

            // An egg just sits in the nest.
            if (session != null && session.Creature.Stage == LifeStage.Egg)
            {
                transform.position = Vector2.MoveTowards(transform.position, bed.position, moveSpeed * Time.deltaTime);
                return;
            }

            if (asleep)
            {
                target = bed.position;
                pausing = false;
            }
            else if (ReachedTarget())
            {
                // Linger a moment at each spot before wandering on.
                if (!pausing)
                {
                    pausing = true;
                    moveAgainAt = Time.time + Random.Range(0.5f, maxPause);
                }
                else if (Time.time >= moveAgainAt)
                {
                    pausing = false;
                    target = new Vector2(Random.Range(-wanderHalfExtents.x, wanderHalfExtents.x), Random.Range(-wanderHalfExtents.y, wanderHalfExtents.y));
                }
            }

            transform.position = Vector2.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
        }

        /// <summary>Each form looks different, so an evolution is visible at a glance.</summary>
        void ShowForm(GameSession session)
        {
            if (session != null)
                CreatureLook.Apply(body, session.Creature, eggSprite, eggColor);
        }

        bool ReachedTarget() => Vector2.Distance(transform.position, target) < 0.05f;

        void OnGUI()
        {
            var session = GameSession.Instance;
            var camera = Camera.main;
            if (session == null || camera == null || !session.Creature.IsAsleep)
                return;

            Vector3 screen = camera.WorldToScreenPoint(transform.position + new Vector3(0.4f, 0.7f));
            GUI.Label(new Rect(screen.x, Screen.height - screen.y - 12f, 60f, 24f), "Zzz");
        }
    }
}
