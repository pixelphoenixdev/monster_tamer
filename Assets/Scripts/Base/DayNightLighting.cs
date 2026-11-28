using CreatureGame.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CreatureGame.Base
{
    /// <summary>Tints and dims a global 2D light by the session clock's time of day (GDD §5.6).</summary>
    [RequireComponent(typeof(Light2D))]
    public class DayNightLighting : MonoBehaviour
    {
        [SerializeField, Range(0f, 24f)] float dawnHour = 6f;
        [SerializeField, Range(0f, 24f)] float duskHour = 19f;
        [SerializeField, Min(0.1f), Tooltip("Hours each sunrise and sunset takes.")]
        float transitionHours = 1.5f;

        [SerializeField] Color dayColor = Color.white;
        [SerializeField] Color twilightColor = new(1f, 0.7f, 0.5f);
        [SerializeField] Color nightColor = new(0.35f, 0.4f, 0.75f);
        [SerializeField, Min(0f)] float dayIntensity = 1f;
        [SerializeField, Min(0f)] float nightIntensity = 0.45f;

        Light2D globalLight;

        void Awake() => globalLight = GetComponent<Light2D>();

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null)
                return;

            float daylight = Daylight(session.Clock.Hour);
            float twilight = 1f - Mathf.Abs(2f * daylight - 1f); // peaks halfway through sunrise/sunset

            var color = Color.Lerp(nightColor, dayColor, daylight);
            globalLight.color = Color.Lerp(color, twilightColor, twilight * 0.6f);
            globalLight.intensity = Mathf.Lerp(nightIntensity, dayIntensity, daylight);
        }

        /// <summary>0 at night, 1 in full day, easing across dawn and dusk.</summary>
        public float Daylight(float hour)
        {
            float half = transitionHours / 2f;
            float sunrise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dawnHour - half, dawnHour + half, hour));
            float sunset = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(duskHour - half, duskHour + half, hour));
            return sunrise * (1f - sunset);
        }
    }
}
