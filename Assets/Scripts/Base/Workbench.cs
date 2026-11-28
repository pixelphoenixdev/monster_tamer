using System.Linq;
using CreatureGame.Core;
using CreatureGame.Overworld;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// The workbench in the yard. Using it opens the crafting recipes: each turns materials from
    /// the stores into something useful (capture balls and the like), and takes a little time.
    /// </summary>
    public class Workbench : StationWindow
    {
        string lastMessage;
        bool lastOk;

        /// <summary>True while the workbench window is up.</summary>
        public static bool IsMenuOpen => Open is Workbench;

        public override string Prompt => "Workbench";

        protected override string WindowTitle => "Workbench";
        protected override int WindowId => 0x7A1D;

        public override void Interact(PlayerCharacter trainer) => OpenWorkbench();

        /// <summary>Opens the crafting window. Public so tests can skip walking up to it.</summary>
        public void OpenWorkbench() => OpenWindow();

        public void CloseWorkbench() => CloseWindow();

        protected override void OnWindowOpened() => lastMessage = null;

        protected override void DrawContents(GameSession session)
        {
            var home = session.Base;

            if (!string.IsNullOrEmpty(lastMessage))
            {
                GUILayout.Label(lastOk ? lastMessage : $"<color=#ff9d7d>{lastMessage}</color>", Rich);
                GUILayout.Space(4);
            }

            GUILayout.Label("<size=11>Turn materials from the stores into kit. The numbers in brackets are what you have.</size>", Rich);
            if (session.Content.Recipes.Count == 0)
                GUILayout.Label("Nothing to make yet.");

            foreach (var recipe in session.Content.Recipes)
            {
                if (recipe == null || recipe.Result.item == null)
                    continue;

                var cost = recipe.Cost.Where(entry => entry.item != null)
                    .Select(entry => $"{entry.amount} {entry.item.DisplayName} ({home.Stock.Count(entry.item)})");
                GUI.enabled = home.Stock.CanAfford(recipe.Cost);
                if (GUILayout.Button($"Make {recipe.Result.amount} x {recipe.Result.item.DisplayName}  <size=10>(have {home.Stock.Count(recipe.Result.item)})</size>\n" +
                                     $"<size=10>{string.Join(", ", cost)}  |  {recipe.Hours:0.#}h</size>", RichButton))
                {
                    lastOk = home.TryCraft(recipe, out string message);
                    lastMessage = message;
                    Toast.Show(message);
                }
                GUI.enabled = true;
            }
        }

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

        static GUIStyle richButton;
        static GUIStyle RichButton => richButton ??= new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft };
    }
}
