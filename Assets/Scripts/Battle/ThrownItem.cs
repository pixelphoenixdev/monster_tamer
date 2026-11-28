using System;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// An item thrown into the battle by hand. Flies straight in the aimed direction and reports
    /// the first creature it touches, whichever side it's on. Created in code so it needs no prefab.
    /// </summary>
    public class ThrownItem : MonoBehaviour
    {
        public const float DefaultSpeed = 11f;
        const float HitRadius = 0.55f;
        const float MaxSeconds = 2.5f;
        const float SpinPerSecond = 540f;

        Vector2 velocity;
        Color color;
        float bornAt;
        Action<Combatant> hit;
        Action missed;

        /// <param name="onHit">Called with the creature it struck.</param>
        /// <param name="onMiss">Called if it flies off without touching anything.</param>
        public static ThrownItem Launch(Vector2 from, Vector2 direction, Color color, Action<Combatant> onHit, Action onMiss,
            float speed = DefaultSpeed)
        {
            var go = new GameObject("ThrownItem");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.4f;

            var body = go.AddComponent<SpriteRenderer>();
            body.sprite = BattleFx.Dot;
            body.color = color;
            body.sortingOrder = BattleFx.SortingOrder + 1;

            // A white rim so it reads against the floor whatever its colour.
            var rim = new GameObject("Rim").AddComponent<SpriteRenderer>();
            rim.transform.SetParent(go.transform, false);
            rim.transform.localScale = Vector3.one * 1.15f;
            rim.sprite = BattleFx.Ring;
            rim.sortingOrder = BattleFx.SortingOrder + 1;

            var item = go.AddComponent<ThrownItem>();
            item.velocity = direction.normalized * speed;
            item.color = color;
            item.bornAt = Time.time;
            item.hit = onHit;
            item.missed = onMiss;
            return item;
        }

        void Update()
        {
            Vector2 from = transform.position;
            Vector2 to = from + velocity * Time.deltaTime;

            var target = FirstAlongPath(from, to);
            if (target != null)
            {
                transform.position = to;
                Destroy(gameObject);
                hit?.Invoke(target);
                return;
            }

            transform.position = to;
            transform.Rotate(0f, 0f, SpinPerSecond * Time.deltaTime);

            if (Time.time - bornAt > MaxSeconds || OffScreen(to))
            {
                BattleFx.Fizzle(to, color);
                Destroy(gameObject);
                missed?.Invoke();
            }
        }

        /// <summary>The live creature nearest the start of this frame's path that the path passes through.</summary>
        static Combatant FirstAlongPath(Vector2 from, Vector2 to)
        {
            Combatant first = null;
            float best = float.MaxValue;
            Vector2 segment = to - from;
            float lengthSq = Mathf.Max(segment.sqrMagnitude, 1e-6f);

            foreach (var combatant in Combatant.Active)
            {
                if (combatant == null || combatant.IsDead)
                    continue;

                float along = Mathf.Clamp01(Vector2.Dot(combatant.Position - from, segment) / lengthSq);
                Vector2 closest = from + segment * along;
                if ((combatant.Position - closest).sqrMagnitude <= HitRadius * HitRadius && along < best)
                {
                    best = along;
                    first = combatant;
                }
            }
            return first;
        }

        static bool OffScreen(Vector2 position)
        {
            var camera = Camera.main;
            if (camera == null)
                return false;
            Vector3 viewport = camera.WorldToViewportPoint(position);
            return viewport.x < -0.1f || viewport.x > 1.1f || viewport.y < -0.1f || viewport.y > 1.1f;
        }
    }
}
