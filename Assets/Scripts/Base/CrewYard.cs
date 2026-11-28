using System.Collections.Generic;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// Puts the crew on screen: each captured creature stands at the station for its job, with a
    /// bar showing how far through its shift it is, so the player can watch the work happen
    /// instead of reading about it in the morning.
    /// </summary>
    public class CrewYard : MonoBehaviour
    {
        [SerializeField] Sprite fallbackSprite;
        [SerializeField, Tooltip("Where waterers and gardeners stand.")] Transform farmStation;
        [SerializeField, Tooltip("Where scavengers, lumberjacks and miners stand.")] Transform haulStation;
        [SerializeField, Tooltip("Where foragers stand.")] Transform forageStation;
        [SerializeField, Tooltip("Where off-duty creatures idle.")] Transform restStation;
        [SerializeField, Min(0f)] float moveSpeed = 1.2f;
        [SerializeField, Min(0f), Tooltip("How far apart creatures stand at the same station.")]
        float spacing = 0.8f;
        [SerializeField, Min(0f)] float deliveryFlashSeconds = 1.5f;

        class Marker
        {
            public BaseCreature Creature;
            public GameObject Body;
            public SpriteRenderer Renderer;
            public float FlashUntil;
            public string FlashText;
        }

        readonly List<Marker> markers = new();
        HomeBase home;

        void Start()
        {
            var session = GameSession.Instance;
            if (session == null)
                return;

            home = session.Base;
            home.Delivered += OnDelivered;
        }

        void OnDestroy()
        {
            if (home != null)
                home.Delivered -= OnDelivered;
        }

        void OnDelivered(BaseCreature creature)
        {
            var marker = markers.Find(m => m.Creature == creature);
            if (marker == null)
                return;

            marker.FlashUntil = Time.time + deliveryFlashSeconds;
            marker.FlashText = creature.LastDelivery;
        }

        void Update()
        {
            if (home == null)
                return;

            SyncMarkers();
            foreach (var marker in markers)
            {
                var target = StationFor(marker.Creature);
                int index = markers.IndexOf(marker);
                Vector3 spot = target.position + Vector3.right * ((index % 3) - 1) * spacing;
                marker.Body.transform.position = Vector3.MoveTowards(marker.Body.transform.position, spot, moveSpeed * Time.deltaTime);

                // Hungry creatures look washed out; idle ones dim.
                var color = marker.Creature.Species != null ? marker.Creature.Species.Color : Color.white;
                if (marker.Creature.DaysUnfed > 0)
                    color = Color.Lerp(color, new Color(0.6f, 0.55f, 0.5f), 0.6f);
                else if (marker.Creature.Idle || marker.Creature.Job == null)
                    color *= 0.75f;
                marker.Renderer.color = color;
            }
        }

        void SyncMarkers()
        {
            // Add markers for new arrivals.
            foreach (var creature in home.Crew)
            {
                if (markers.Exists(m => m.Creature == creature))
                    continue;

                var body = new GameObject($"Crew: {creature.Name}");
                body.transform.SetParent(transform);
                body.transform.position = restStation.position;
                var renderer = body.AddComponent<SpriteRenderer>();
                renderer.sprite = creature.Species != null && creature.Species.Sprite != null ? creature.Species.Sprite : fallbackSprite;
                renderer.sortingOrder = 8;
                body.transform.localScale = Vector3.one * 0.4f;
                markers.Add(new Marker { Creature = creature, Body = body, Renderer = renderer });
            }

            // Drop markers for anyone no longer on the roster.
            for (int i = markers.Count - 1; i >= 0; i--)
            {
                bool stillHere = false;
                foreach (var creature in home.Crew)
                    stillHere |= creature == markers[i].Creature;
                if (stillHere)
                    continue;

                Destroy(markers[i].Body);
                markers.RemoveAt(i);
            }
        }

        Transform StationFor(BaseCreature creature)
        {
            if (creature.Job == null || creature.Idle || !home.IsWorkTime)
                return restStation;

            return creature.Job.Kind switch
            {
                WorkKind.Watering or WorkKind.Gardening => farmStation,
                WorkKind.Scavenging or WorkKind.Lumbering or WorkKind.Mining => haulStation,
                WorkKind.Foraging => forageStation,
                _ => restStation,
            };
        }

        void OnGUI()
        {
            var camera = Camera.main;
            if (home == null || camera == null)
                return;

            foreach (var marker in markers)
            {
                Vector3 screen = camera.WorldToScreenPoint(marker.Body.transform.position + Vector3.up * 0.55f);
                if (screen.z < 0f)
                    continue;

                float x = screen.x - 45f;
                float y = Screen.height - screen.y;

                var creature = marker.Creature;
                string label = creature == home.Companion ? $"{creature.Name}: your companion"
                    : creature.Job == null ? $"{creature.Name}: resting"
                    : creature.OnBreak ? $"{creature.Name}: on a breather"
                    : !home.IsWorkTime ? $"{creature.Name}: asleep"
                    : creature.Idle ? $"{creature.Name}: nothing to do"
                    : $"{creature.Name}: {creature.Job.DisplayName}";
                GUI.Label(new Rect(x, y - 16f, 140f, 18f), label, Caption);

                bool working = creature.Job != null && !creature.Idle && !creature.OnBreak && home.IsWorkTime;
                if (working)
                    DrawBar(new Rect(x + 15f, y, 60f, 5f), creature.ShiftProgress, new Color(0.5f, 0.85f, 0.5f));

                // Stamina and calm (stress turned round), both full = good, so a flagging worker's bars run low.
                DrawBar(new Rect(x + 15f, y + 6f, 60f, 4f), creature.Stamina / BaseCreature.MaxTaming, new Color(0.95f, 0.8f, 0.3f));
                DrawBar(new Rect(x + 15f, y + 11f, 60f, 4f), 1f - creature.Stress / BaseCreature.MaxTaming, new Color(0.4f, 0.8f, 0.8f));

                // A moment of "look what I brought" after each shift.
                if (Time.time < marker.FlashUntil)
                    GUI.Label(new Rect(x, y + 17f, 160f, 18f), $"+ {marker.FlashText}", Delivery);
            }
        }

        static void DrawBar(Rect rect, float fraction, Color color)
        {
            var previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(fraction), rect.height - 2), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        static GUIStyle caption;
        static GUIStyle Caption => caption ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
        };

        static GUIStyle delivery;
        static GUIStyle Delivery => delivery ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.55f, 1f, 0.55f) },
        };
    }
}
