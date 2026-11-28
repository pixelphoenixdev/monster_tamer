using CreatureGame.Battle;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.World
{
    /// <summary>
    /// The expedition's own readout: where you are, how deep, what time it is, and how long the
    /// walk home would be. Debug quality, like the rest of the prototype UI.
    /// </summary>
    public class ExpeditionHud : MonoBehaviour
    {
        [SerializeField] ExpeditionController expedition;
        [SerializeField] BattleCommander commander;

        const float ReferenceHeight = 720f;

        void OnGUI()
        {
            var session = GameSession.Instance;
            if (session == null || session.Clock == null || expedition.Zone == null)
                return;

            float scale = Screen.height / ReferenceHeight;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(width - 330, 10, 320, 190), GUI.skin.box);
            var clock = session.Clock;
            int hour = Mathf.FloorToInt(clock.Hour);
            int minute = Mathf.FloorToInt((clock.Hour - hour) * 60f);

            GUILayout.Label($"<b>{expedition.Zone.DisplayName}</b> — depth {expedition.Depth}", Rich);
            GUILayout.Label($"Day {clock.Day}  {hour:00}:{minute:00}  ({(expedition.IsNight ? "<color=#9fb4ff>night</color>" : "day")})", Rich);
            GUILayout.Label($"Walk home: {expedition.HoursHome:0.#}h   Creature age {session.Creature.AgeDays}d, {session.Creature.Stage}");

            int standing = 0;
            foreach (var node in expedition.Nodes)
                if (!node.Harvested)
                    standing++;
            GUILayout.Label($"Finds in sight: {standing}");

            GUILayout.Space(4);
            GUILayout.Label("<size=11>[G] push deeper   [H] gather what's near   [I] items (capture, potion, rock)   [Esc] head home</size>", Rich);
            if (!string.IsNullOrEmpty(expedition.Notice))
                GUILayout.Label($"<color=#ffd84d>{expedition.Notice}</color>", Rich);

            GUILayout.EndArea();
            GUI.matrix = Matrix4x4.identity;
        }

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
    }
}
