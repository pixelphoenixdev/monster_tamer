using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Short-lived battle effects: cast glows, strike slashes, hit sparks. Everything is built in
    /// code from procedural sprites, so nothing needs a prefab or a scene reference.
    /// </summary>
    public static class BattleFx
    {
        public const int SortingOrder = 20;

        static Sprite dot;
        static Sprite glow;
        static Sprite ring;

        /// <summary>A hard-edged filled circle, 1 world unit across.</summary>
        public static Sprite Dot => dot != null ? dot : dot = MakeCircle(64, edge: 0.08f, hollow: 0f);
        /// <summary>A soft circle that fades out from the centre, 1 world unit across.</summary>
        public static Sprite Glow => glow != null ? glow : glow = MakeCircle(64, edge: 1f, hollow: 0f);
        /// <summary>A thin ring, 1 world unit across.</summary>
        public static Sprite Ring => ring != null ? ring : ring = MakeCircle(64, edge: 0.1f, hollow: 0.78f);

        static Sprite square;
        static Sprite triangle;

        /// <summary>A plain white square, 1 world unit across.</summary>
        public static Sprite Square => square != null ? square : square = MakeSprite(4, (x, y) => 1f);
        /// <summary>A triangle pointing up (+Y), 1 world unit across, with its pivot at the base.</summary>
        public static Sprite Triangle => triangle != null ? triangle : triangle = MakeSprite(64,
            (x, y) => Mathf.Clamp01((0.5f * (1f - y) - Mathf.Abs(x - 0.5f)) * 64f), new Vector2(0.5f, 0f));

        /// <summary>Green motes rising off a creature that's been healed.</summary>
        public static void Heal(Vector2 at)
        {
            var green = new Color(0.45f, 1f, 0.55f);
            FxSprite.Spawn(Ring, at, green, 0.4f, 1.4f, 0.5f, 0f, 0.9f);
            for (int i = 0; i < 7; i++)
            {
                var mote = FxSprite.Spawn(Glow, at + Random.insideUnitCircle * 0.5f, green, Random.Range(0.5f, 0.8f), 0.3f, 0.1f, 1f, 0f);
                mote.Velocity = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(2.5f, 4f));
            }
        }

        /// <summary>White for Neutral, otherwise the element's colour.</summary>
        public static Color ColorOf(SkillDefinition skill) =>
            skill != null && skill.Element != null ? skill.Element.Color : new Color(1f, 0.95f, 0.85f);

        /// <summary>A ring that closes in on the caster over the wind-up, so casts read from afar.</summary>
        public static void CastCharge(Transform caster, Color color, float seconds)
        {
            if (seconds <= 0.05f)
                return;
            FxSprite.Spawn(Ring, caster.position, color, seconds, 1.8f, 0.7f, 0.3f, 0.9f, follow: caster);
        }

        /// <summary>A quick slash across the target, angled along the attack.</summary>
        public static void Strike(Vector2 from, Vector2 to, Color color)
        {
            Vector2 direction = (to - from).normalized;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
            var slash = FxSprite.Spawn(Dot, to - direction * 0.15f, color, 0.15f, 0.9f, 1.2f, 0.95f, 0f);
            slash.transform.rotation = Quaternion.Euler(0f, 0f, angle + Random.Range(-25f, 25f));
            slash.Stretch = new Vector2(0.18f, 1f);
        }

        /// <summary>Burst of sparks and a ring where a hit lands. Bigger for effective hits.</summary>
        public static void Hit(Vector2 at, Vector2 direction, Color color, float effectiveness, bool guarded)
        {
            if (guarded)
                color = Color.Lerp(color, new Color(0.6f, 0.85f, 1f), 0.7f);
            float size = effectiveness > 1f ? 1.4f : effectiveness < 1f ? 0.7f : 1f;

            FxSprite.Spawn(Glow, at, color, 0.18f, 0.5f * size, 1.3f * size, 0.9f, 0f);
            FxSprite.Spawn(Ring, at, color, 0.3f, 0.3f * size, 1.4f * size, 1f, 0f);

            int sparks = effectiveness > 1f ? 9 : 6;
            for (int i = 0; i < sparks; i++)
            {
                // Mostly spray onward, the way the hit was travelling.
                Vector2 spray = direction + Random.insideUnitCircle * 1.3f;
                var spark = FxSprite.Spawn(Dot, at, color, Random.Range(0.2f, 0.35f), 0.14f * size, 0.04f, 1f, 0f);
                spark.Velocity = spray.normalized * Random.Range(2.5f, 5f) * size;
            }
        }

        /// <summary>A soft puff, for a projectile that loses its target.</summary>
        public static void Fizzle(Vector2 at, Color color) =>
            FxSprite.Spawn(Glow, at, color, 0.25f, 0.3f, 0.7f, 0.6f, 0f);

        static Sprite MakeCircle(int size, float edge, float hollow) => MakeSprite(size, (x, y) =>
        {
            float r = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
            float outer = Mathf.Clamp01((1f - r) / edge);
            float inner = hollow > 0f ? Mathf.Clamp01((r - hollow) / (edge * 0.5f)) : 1f;
            return outer * inner;
        });

        /// <summary>A white sprite whose alpha comes from <paramref name="alpha"/>(u, v), both 0-1.</summary>
        static Sprite MakeSprite(int size, System.Func<float, float, float> alpha, Vector2? pivot = null)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha((x + 0.5f) / size, (y + 0.5f) / size))));
            texture.SetPixels32(pixels);
            texture.Apply();

            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), pivot ?? new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }

    /// <summary>One effect sprite that scales and fades over its life, then removes itself.</summary>
    public class FxSprite : MonoBehaviour
    {
        SpriteRenderer spriteRenderer;
        Color color;
        float bornAt;
        float seconds;
        float startScale;
        float endScale;
        float startAlpha;
        float endAlpha;
        Transform follow;

        public Vector2 Velocity { get; set; }
        /// <summary>Per-axis multiplier on the scale, for streaks and slashes.</summary>
        public Vector2 Stretch
        {
            get => stretch;
            set
            {
                stretch = value;
                Apply(Mathf.Clamp01((Time.time - bornAt) / seconds));
            }
        }

        Vector2 stretch = Vector2.one;

        public static FxSprite Spawn(Sprite sprite, Vector2 at, Color color, float seconds,
            float startScale, float endScale, float startAlpha, float endAlpha, Transform follow = null)
        {
            var go = new GameObject("Fx");
            go.transform.position = at;
            var fx = go.AddComponent<FxSprite>();
            fx.spriteRenderer = go.AddComponent<SpriteRenderer>();
            fx.spriteRenderer.sprite = sprite;
            fx.spriteRenderer.sortingOrder = BattleFx.SortingOrder;
            fx.color = color;
            fx.bornAt = Time.time;
            fx.seconds = Mathf.Max(0.01f, seconds);
            fx.startScale = startScale;
            fx.endScale = endScale;
            fx.startAlpha = startAlpha;
            fx.endAlpha = endAlpha;
            fx.follow = follow;
            fx.Apply(0f);
            return fx;
        }

        void Update()
        {
            float age = (Time.time - bornAt) / seconds;
            if (age >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            if (follow != null)
                transform.position = follow.position;
            else
            {
                transform.position += (Vector3)(Velocity * Time.deltaTime);
                Velocity *= 1f - Mathf.Clamp01(6f * Time.deltaTime);
            }
            Apply(age);
        }

        void Apply(float age)
        {
            float eased = 1f - (1f - age) * (1f - age);
            float scale = Mathf.Lerp(startScale, endScale, eased);
            transform.localScale = new Vector3(scale * Stretch.x, scale * Stretch.y, 1f);
            spriteRenderer.color = new Color(color.r, color.g, color.b, color.a * Mathf.Lerp(startAlpha, endAlpha, age));
        }
    }
}
