using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// The raised creature, trotting along behind the trainer out in the world. It looks as it
    /// does at home (form, size, asleep or injured), and an egg stays at home, so none is shown.
    /// </summary>
    public class CompanionFollower : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] Sprite eggSprite;
        [SerializeField, Min(0f), Tooltip("How close behind the trainer it keeps.")]
        float followDistance = 1.1f;
        [SerializeField, Min(0f)] float moveSpeed = 5f;

        public float FollowDistance => followDistance;

        void Update()
        {
            var session = GameSession.Instance;
            var trainer = PlayerCharacter.Current;
            if (session == null)
                return;

            var creature = session.Creature;
            bool here = creature.Stage != LifeStage.Egg && creature.IsAlive;
            body.enabled = here;
            if (!here)
                return;
            CreatureLook.Apply(body, creature, eggSprite, Color.white);

            if (trainer == null)
                return;
            Vector2 at = transform.position;
            Vector2 to = trainer.Position;
            float distance = Vector2.Distance(at, to);
            if (distance > followDistance)
            {
                var goal = to + (at - to).normalized * followDistance;
                at = Vector2.MoveTowards(at, goal, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(at.x, at.y, transform.position.z);
            }
        }

        /// <summary>Puts it right beside the trainer, e.g. on arriving somewhere.</summary>
        public void SnapTo(Vector2 trainerPosition) =>
            transform.position = new Vector3(trainerPosition.x - followDistance * 0.7f, trainerPosition.y - 0.3f, transform.position.z);

        void OnGUI()
        {
            var session = GameSession.Instance;
            var camera = Camera.main;
            if (session == null || camera == null || !body.enabled || !session.Creature.IsAsleep)
                return;
            Vector3 screen = camera.WorldToScreenPoint(transform.position + new Vector3(0.4f, 0.7f));
            GUI.Label(new Rect(screen.x, Screen.height - screen.y - 12f, 60f, 24f), "Zzz");
        }
    }
}
