using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// The companion crew member (Esc → Companion) trotting along out in the world, a little
    /// further back than the raised creature. Shows whoever is the companion right now, and
    /// nothing when there's none. Built in code, so no scene needs one set up.
    /// </summary>
    public class CrewCompanionFollower : MonoBehaviour
    {
        const float FollowDistance = 1.9f;
        const float MoveSpeed = 4.6f;
        const float Size = 0.45f;

        SpriteRenderer body;
        Sprite fallback;

        public static CrewCompanionFollower Create(Transform parent, Sprite fallbackSprite)
        {
            var go = new GameObject("Crew companion");
            go.transform.SetParent(parent, false);
            var follower = go.AddComponent<CrewCompanionFollower>();
            follower.fallback = fallbackSprite;
            follower.body = go.AddComponent<SpriteRenderer>();
            follower.body.sortingOrder = 11;
            go.transform.localScale = Vector3.one * Size;
            return follower;
        }

        /// <summary>Puts it beside the trainer, e.g. on arriving on a map.</summary>
        public void SnapTo(Vector2 trainerPosition) =>
            transform.position = new Vector3(trainerPosition.x + FollowDistance * 0.7f, trainerPosition.y - 0.3f, 0f);

        void Update()
        {
            var session = GameSession.Instance;
            var companion = session != null ? session.Base.Companion : null;
            body.enabled = companion != null;
            if (companion == null)
                return;

            var species = companion.Species;
            body.sprite = species != null && species.Sprite != null ? species.Sprite : fallback;
            body.color = species != null ? species.Color : Color.white;

            var trainer = PlayerCharacter.Current;
            if (trainer == null)
                return;
            Vector2 at = transform.position;
            Vector2 to = trainer.Position;
            if (Vector2.Distance(at, to) > FollowDistance)
            {
                var goal = to + (at - to).normalized * FollowDistance;
                at = Vector2.MoveTowards(at, goal, MoveSpeed * Time.deltaTime);
                transform.position = new Vector3(at.x, at.y, 0f);
            }
        }
    }
}
