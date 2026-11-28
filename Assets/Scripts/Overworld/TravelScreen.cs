using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// The short "Travelling to …" screen shown when the trainer walks off an edge. It covers the
    /// scene change, holds briefly once the new place has loaded, then fades out. Created on first
    /// use and kept across scene loads.
    /// </summary>
    public class TravelScreen : MonoBehaviour
    {
        const float HoldSeconds = 0.35f;
        const float FadeSeconds = 0.35f;

        static TravelScreen instance;

        string label;
        float alpha;
        float fadeFrom = -1f;

        /// <summary>What the screen says right now, or null when it isn't showing. Handy for tests.</summary>
        public static string Showing => instance != null && instance.alpha > 0f ? instance.label : null;

        public static void Show(string destination) =>
            ShowMessage(string.IsNullOrEmpty(destination) ? "" : $"Travelling to {destination}…");

        /// <summary>Covers the next scene change with any message, e.g. an enemy attacking.</summary>
        public static void ShowMessage(string message)
        {
            if (instance == null)
            {
                instance = new GameObject(nameof(TravelScreen)).AddComponent<TravelScreen>();
                DontDestroyOnLoad(instance.gameObject);
            }
            instance.label = message;
            instance.alpha = 1f;
            instance.fadeFrom = -1f;
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (alpha > 0f)
                fadeFrom = Time.unscaledTime + HoldSeconds;
        }

        void Update()
        {
            if (fadeFrom < 0f || Time.unscaledTime < fadeFrom)
                return;
            alpha = Mathf.Clamp01(1f - (Time.unscaledTime - fadeFrom) / FadeSeconds);
            if (alpha <= 0f)
                fadeFrom = -1f;
        }

        void OnGUI()
        {
            if (alpha <= 0f)
                return;

            GUI.depth = -1000; // over everything else
            var previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), label, style);
            GUI.color = previous;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
