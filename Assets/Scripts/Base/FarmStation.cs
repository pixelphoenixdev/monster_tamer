using CreatureGame.Core;
using CreatureGame.Overworld;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// The farm patch in the yard. Using it opens the plots: sow, water and harvest by hand, and
    /// pick what a gardener in the crew sows in each plot.
    /// </summary>
    public class FarmStation : StationWindow
    {
        string lastMessage;
        bool lastOk;
        int autoCropPickerPlot = -1;

        /// <summary>True while the farm window is up.</summary>
        public static bool IsMenuOpen => Open is FarmStation;

        public override string Prompt => "Farm";

        protected override string WindowTitle => "Farm";
        protected override int WindowId => 0x7A1C;

        public override void Interact(PlayerCharacter trainer) => OpenFarm();

        /// <summary>Opens the farm window.</summary>
        public void OpenFarm() => OpenWindow();

        public void CloseFarm() => CloseWindow();

        protected override void OnWindowOpened()
        {
            lastMessage = null;
            autoCropPickerPlot = -1;
        }

        void Report(bool ok, string message)
        {
            lastOk = ok;
            lastMessage = message;
            Toast.Show(message);
        }

        protected override void DrawContents(GameSession session)
        {
            var home = session.Base;
            var rules = session.BaseRules;

            if (!string.IsNullOrEmpty(lastMessage))
            {
                GUILayout.Label(lastOk ? lastMessage : $"<color=#ff9d7d>{lastMessage}</color>", Rich);
                GUILayout.Space(4);
            }

            GUILayout.Label($"{home.Plots.Count} plot(s). More can be built in the Build tab.", Rich);
            GUILayout.Label($"<size=11>Crops grow at full speed above {rules.dampWater:0}% water, half above {rules.dryingWater:0}%, a crawl above {rules.parchedWater:0}%, and not at all when dry. " +
                            $"Watering yourself costs {rules.waterHours * 60f:0} minutes a plot — a waterer in the crew does it for free. " +
                            "A gardener brings in ready crops and sows each empty plot with the seed picked for it below.</size>", Rich);

            for (int i = 0; i < home.Plots.Count; i++)
            {
                var plot = home.Plots[i];
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                string state = plot.IsEmpty ? "empty"
                    : plot.IsReady ? $"<color=#7dff7d>{plot.Crop.DisplayName}, ready</color>"
                    : $"{plot.Crop.DisplayName} {plot.Growth:P0} grown ({plot.CurrentGrowthSpeed(rules):P0} pace)";
                GUILayout.Label($"#{i + 1} {state}", Rich, GUILayout.Width(200));

                if (plot.IsReady)
                {
                    if (GUILayout.Button("Harvest"))
                        Report(home.TryHarvest(i, out string message), message);
                }
                else if (plot.IsEmpty)
                {
                    GUILayout.BeginVertical();
                    foreach (var crop in session.Content.Crops)
                    {
                        GUI.enabled = home.Stock.Has(crop.Seed);
                        if (GUILayout.Button($"Sow {crop.DisplayName} ({home.Stock.Count(crop.Seed)})"))
                            Report(home.TryPlant(i, crop, out string message), message);
                        GUI.enabled = true;
                    }
                    GUILayout.EndVertical();
                }
                else
                {
                    GUI.enabled = plot.WantsWater(rules.soakedWater);
                    if (GUILayout.Button($"Water ({rules.waterHours * 60f:0} min)"))
                        Report(home.TryWater(i, out string message), message);
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();

                // The water gauge, coloured by how well the crop is doing on it.
                if (!plot.IsEmpty)
                {
                    float speed = plot.CurrentGrowthSpeed(rules);
                    var color = speed >= 1f ? new Color(0.4f, 0.7f, 1f)
                        : speed > 0f ? new Color(0.85f, 0.75f, 0.35f)
                        : new Color(0.8f, 0.4f, 0.35f);
                    Menus.StatusPages.Meter("   water", plot.Water / FarmPlot.MaxWater, color);
                }

                DrawAutoCropPicker(session, i, plot);
            }
        }

        /// <summary>
        /// A dropdown of seeds for one plot: whatever's chosen is what a gardener sows there each
        /// time the plot is empty.
        /// </summary>
        void DrawAutoCropPicker(GameSession session, int plotIndex, FarmPlot plot)
        {
            var home = session.Base;
            string chosen = plot.AutoCrop != null
                ? $"{plot.AutoCrop.Seed.DisplayName} ({home.Stock.Count(plot.AutoCrop.Seed)} in stock)"
                : "none";
            bool pickerOpen = autoCropPickerPlot == plotIndex;

            GUILayout.BeginHorizontal();
            GUILayout.Label("   gardener plants:", GUILayout.Width(120));
            if (GUILayout.Button($"{chosen}   {(pickerOpen ? "▲" : "▼")}", LeftButton))
                autoCropPickerPlot = pickerOpen ? -1 : plotIndex;
            GUILayout.EndHorizontal();

            if (!pickerOpen)
                return;

            if (GUILayout.Button($"      {(plot.AutoCrop == null ? "●" : "○")} none (leave it empty)", LeftButton))
            {
                home.SetAutoCrop(plotIndex, null);
                autoCropPickerPlot = -1;
            }

            foreach (var crop in session.Content.Crops)
            {
                if (crop == null || crop.Seed == null)
                    continue;

                if (GUILayout.Button($"      {(plot.AutoCrop == crop ? "●" : "○")} {crop.Seed.DisplayName}  x{home.Stock.Count(crop.Seed)}  → {crop.DisplayName}", LeftButton))
                {
                    home.SetAutoCrop(plotIndex, crop);
                    autoCropPickerPlot = -1;
                }
            }
        }

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

        static GUIStyle leftButton;
        static GUIStyle LeftButton => leftButton ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
    }
}
