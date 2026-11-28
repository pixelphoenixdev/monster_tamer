using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// The little moment when a capture lands: a ring snapping shut around the creature and a
    /// word about it. Created in code so it needs no prefab.
    /// </summary>
    public class CaptureFlash : MonoBehaviour
    {
        const float Seconds = 0.9f;

        SpriteRenderer ring;
        float bornAt;
        string caption;

        public static void Play(Vector3 at, Sprite sprite, Color color, string caption)
        {
            var go = new GameObject("CaptureFlash");
            go.transform.position = at;
            var flash = go.AddComponent<CaptureFlash>();
            flash.ring = go.AddComponent<SpriteRenderer>();
            flash.ring.sprite = sprite;
            flash.ring.color = color;
            flash.ring.sortingOrder = 30;
            flash.bornAt = Time.time;
            flash.caption = caption;
            go.transform.localScale = Vector3.one * 0.2f;
        }

        void Update()
        {
            float age = (Time.time - bornAt) / Seconds;
            if (age >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            // Snap outward quickly, then fade.
            transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.3f, Mathf.Sqrt(age));
            var color = ring.color;
            color.a = 1f - age;
            ring.color = color;
        }

        void OnGUI()
        {
            var camera = Camera.main;
            if (camera == null || string.IsNullOrEmpty(caption))
                return;

            float age = (Time.time - bornAt) / Seconds;
            Vector3 screen = camera.WorldToScreenPoint(transform.position + Vector3.up * (0.8f + age * 0.5f));
            if (screen.z < 0f)
                return;

            var previous = GUI.color;
            GUI.color = new Color(1f, 0.87f, 0.3f, 1f - age);
            GUI.Label(new Rect(screen.x - 80f, Screen.height - screen.y - 12f, 160f, 24f), caption, Style);
            GUI.color = previous;
        }

        static GUIStyle style;
        static GUIStyle Style => style ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 15,
        };
    }
}
