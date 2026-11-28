using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Menus;
using CreatureGame.Overworld;

namespace CreatureGame.Base
{
    /// <summary>
    /// The training post in the yard. Using it asks Train, Upgrade or Leave: Train opens the
    /// drills, Upgrade spends materials to make training more effective (once per base level, see
    /// <see cref="HomeBase.TryUpgradeTrainingStation"/>).
    /// </summary>
    public class TrainingStation : StationWindow
    {
        public const string TrainOption = "Train";
        public const string LeaveOption = "Leave";

        /// <summary>True while the training window is up.</summary>
        public static bool IsMenuOpen => Open is TrainingStation;

        public override string Prompt => "Training station";

        protected override string WindowTitle => "Train";
        protected override int WindowId => 0x7A1B;

        public override void Interact(PlayerCharacter trainer) => ShowMenu();

        void ShowMenu()
        {
            var home = GameSession.Instance.Base;
            ChoicePrompt.Show($"Training station — level {home.TrainingStationLevel}", new[] { TrainOption, UpgradeLabel(home) }, OnChosen, LeaveOption);
        }

        /// <summary>The Upgrade choice: what the next level costs, or why there isn't one yet.</summary>
        public static string UpgradeLabel(HomeBase home)
        {
            if (home.TrainingStationAtCap)
                return $"Upgrade (needs base level {home.BaseLevel + 1})";
            var parts = new List<string>();
            foreach (var entry in home.TrainingStationUpgradeCost())
                if (entry.item != null)
                    parts.Add($"{entry.amount} {entry.item.DisplayName}");
            return $"Upgrade to lv {home.TrainingStationLevel + 1}: {(parts.Count > 0 ? string.Join(", ", parts) : "free")}";
        }

        void OnChosen(int choice)
        {
            var session = GameSession.Instance;
            if (session == null)
                return;

            switch (choice)
            {
                case 0:
                    OpenTraining();
                    break;
                case 1:
                    session.Base.TryUpgradeTrainingStation(out string message);
                    Toast.Show(message);
                    ShowMenu(); // back to the station's menu, showing the new level or what's missing
                    break;
            }
        }

        /// <summary>Opens the drills window. Public so tests can skip the menu.</summary>
        public void OpenTraining() => OpenWindow();

        public void CloseTraining() => CloseWindow();

        protected override void OnWindowOpened() => StatusPages.ClearResult();

        protected override void DrawContents(GameSession session) => StatusPages.DrawTrain(session);
    }
}
