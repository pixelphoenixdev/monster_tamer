using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Overworld;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureGame.Menus
{
    /// <summary>
    /// The title screen: pick up the latest game, or choose a save slot to continue, start over
    /// in, or clear. Starting or continuing hands the choice to the next session
    /// (<see cref="SessionStart"/>) and loads the base.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField, Tooltip("Used to name each slot's creature form.")]
        ContentRegistry content;
        [SerializeField] string title = "Creature";

        List<SlotSummary> slots = new();
        GUIStyle titleStyle, rich;
        bool leaving;

        public IReadOnlyList<SlotSummary> Slots => slots;

        void Start()
        {
            // A session left over from play ends here: the menu starts the next one.
            if (GameSession.Instance != null)
                Destroy(GameSession.Instance.gameObject);
            Refresh();
        }

        public void Refresh() => slots = SaveSlots.List(content);

        public void StartNew(int slot)
        {
            SessionStart.NewGame(slot);
            Go();
        }

        public void Continue(int slot)
        {
            SessionStart.Continue(slot);
            Go();
        }

        public void Delete(int slot)
        {
            SaveSlots.Delete(slot);
            Refresh();
        }

        void Go()
        {
            leaving = true;
            SceneManager.LoadSceneAsync(SceneNames.Base);
        }

        void Confirm(string question, string yes, System.Action action) =>
            ChoicePrompt.Show(question, new[] { yes }, choice =>
            {
                if (choice == 0)
                    action();
            });

        void OnGUI()
        {
            if (leaving)
                return;
            titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

            const float width = 460f;
            var area = new Rect((Screen.width - width) / 2f, 30f, width, Screen.height - 60f);
            GUILayout.BeginArea(area);
            GUILayout.Label(title, titleStyle, GUILayout.Height(60f));

            bool menuOpen = ChoicePrompt.IsOpen;
            GUI.enabled = !menuOpen;

            var latest = SaveSlots.MostRecent(slots);
            if (latest != null && GUILayout.Button($"Continue latest — slot {latest.slot}: {latest.creatureName}, day {latest.day}", GUILayout.Height(40f)))
                Continue(latest.slot);
            GUILayout.Space(10f);

            foreach (var slot in slots)
                DrawSlot(slot);

            GUILayout.Space(10f);
            if (GUILayout.Button("Quit", GUILayout.Height(30f)))
                Application.Quit();
            GUI.enabled = true;
            GUILayout.EndArea();
        }

        void DrawSlot(SlotSummary slot)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"<b>Slot {slot.slot}</b>   {Describe(slot)}", rich);
            GUILayout.BeginHorizontal();
            if (!slot.used)
            {
                if (GUILayout.Button("New game"))
                    StartNew(slot.slot);
            }
            else
            {
                GUI.enabled = GUI.enabled && !slot.unreadable;
                if (GUILayout.Button("Continue"))
                    Continue(slot.slot);
                GUI.enabled = !ChoicePrompt.IsOpen;
                if (GUILayout.Button("New game"))
                    Confirm($"Start over in slot {slot.slot}? The game saved there will be lost.", "Yes, start a new game", () => StartNew(slot.slot));
                if (GUILayout.Button("Delete"))
                    Confirm($"Delete the game in slot {slot.slot}? This can't be undone.", "Yes, delete it", () => Delete(slot.slot));
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        public static string Describe(SlotSummary slot)
        {
            if (!slot.used)
                return "<i>Empty</i>";
            if (slot.unreadable)
                return "<color=#ff7d7d>This save can't be read.</color>";

            int hour = Mathf.FloorToInt(slot.hour);
            string saved = slot.savedAtUtc.HasValue ? $"\nSaved {slot.savedAtUtc.Value.ToLocalTime():g}" : "";
            return $"{slot.creatureName} ({slot.form}), generation {slot.generation}\nDay {slot.day}, {hour:00}:00  ·  trainer level {slot.trainerLevel}{saved}";
        }
    }
}
