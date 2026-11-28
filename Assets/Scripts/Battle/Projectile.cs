using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// A ranged skill in flight. Homes in on its target and lands the hit on arrival, so damage
    /// arrives a beat after the cast instead of instantly. Created in code so it needs no prefab.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        const float HitRadius = 0.35f;
        const float MaxSeconds = 3f;
        const float TrailEvery = 0.025f;

        Combatant target;
        HitInfo hit;
        Color color;
        float speed;
        float bornAt;
        float nextTrailAt;

        public static Projectile Launch(Vector2 from, Combatant target, HitInfo hit, Color color, float speed)
        {
            var go = new GameObject($"Projectile ({(hit.Skill != null ? hit.Skill.DisplayName : "?")})");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.35f;

            var body = go.AddComponent<SpriteRenderer>();
            body.sprite = BattleFx.Glow;
            body.color = Color.Lerp(color, Color.white, 0.35f);
            body.sortingOrder = BattleFx.SortingOrder + 1;

            var projectile = go.AddComponent<Projectile>();
            projectile.target = target;
            projectile.hit = hit;
            projectile.color = color;
            projectile.speed = Mathf.Max(0.5f, speed);
            projectile.bornAt = Time.time;
            return projectile;
        }

        void Update()
        {
            if (target == null || target.IsDead || Time.time - bornAt > MaxSeconds)
            {
                BattleFx.Fizzle(transform.position, color);
                Destroy(gameObject);
                return;
            }

            Vector2 position = transform.position;
            Vector2 toTarget = target.Position - position;
            float step = speed * Time.deltaTime;

            if (toTarget.magnitude <= HitRadius + step)
            {
                target.TakeHit(hit);
                Destroy(gameObject);
                return;
            }

            transform.position = position + toTarget.normalized * step;

            // A fading trail of glows behind it.
            if (Time.time >= nextTrailAt)
            {
                nextTrailAt = Time.time + TrailEvery;
                FxSprite.Spawn(BattleFx.Glow, position, color, 0.2f, 0.3f, 0.08f, 0.6f, 0f);
            }
        }
    }
}
