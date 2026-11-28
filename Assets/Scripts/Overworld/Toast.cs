using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>A line of text shown briefly at the bottom of the screen: what just happened. Created on first use.</summary>
    public class Toast : MonoBehaviour
    {
        static Toast instance;

        [SerializeField, Min(0.5f)] float seconds = 3.5f;

        string text;
        float hideAt;

        /// <summary>The message most recently shown, even after it has faded. Handy for tests.</summary>
        public static string Last { get; private set; }

        public static void Show(string message)
        {
            Last = message;
            if (instance == null)
            {
                // Kept across scene loads: a fight's result is shown back on the map.
                instance = new GameObject(nameof(Toast)).AddComponent<Toast>();
                DontDestroyOnLoad(instance.gameObject);
            }
            instance.text = message;
            instance.hideAt = Time.unscaledTime + instance.seconds;
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(text) || Time.unscaledTime > hideAt)
                return;

            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = true, fontSize = 14 };
            float width = Mathf.Min(560f, Screen.width - 40f);
            GUI.Box(new Rect((Screen.width - width) / 2f, Screen.height - 70f, width, 44f), text, style);
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
