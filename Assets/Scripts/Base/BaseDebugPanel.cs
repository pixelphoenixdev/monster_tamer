using System.Collections.Generic;
using System.Linq;
using CreatureGame.Battle;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Base
{
    /// <summary>
    /// Debug-quality care screen for the base: the creature's status on the left, care actions
    /// on the right, and a log of what happened. It shows raw numbers for tuning; the real UI
    /// comes in Phase 6.
    /// </summary>
    public class BaseDebugPanel : MonoBehaviour
    {
        [SerializeField] Key toggleKey = Key.F1;
        [SerializeField, Min(1)] int logLength = 12;

        // The world is reached on foot now (the trainer walks out of the yard), so there's no World tab.
        // Feeding, care, commands and skills live in the pause menu's Care and Teach pages, and
        // training at the training station in the yard, the plots at the farm and crafting at the
        // workbench. Sleeping is at the bed, saving in the pause menu.
        enum Tab { Crew, Shop, Build }

        static readonly string[] Tabs = { "Crew", "Shop", "Build" };

        const float ReferenceHeight = 720f;

        readonly List<(string text, bool ok)> log = new();
        GameSession session;
        Tab tab;
        bool visible = true;
        Vector2 actionScroll;

        void Start()
        {
            session = GameSession.Instance;
            if (session == null)
                return;

            session.Care.Notice += OnNotice;
            session.Lifecycle.Notice += OnNotice;
            session.Base.Notice += OnNotice;
            session.Player.LeveledUp += OnLeveledUp;
        }

        void OnDestroy()
        {
            if (session == null)
                return;

            session.Care.Notice -= OnNotice;
            session.Lifecycle.Notice -= OnNotice;
            session.Base.Notice -= OnNotice;
            session.Player.LeveledUp -= OnLeveledUp;
        }

        void OnLeveledUp(int level) => Log($"You reached trainer level {level}. More of the Evolution Chart is legible, and a base upgrade is unlocked in Build.", true);

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
                visible = !visible;
        }

        void OnNotice(string message) => Log(message, true);

        void Log(string text, bool ok)
        {
            log.Insert(0, (text, ok));
            if (log.Count > logLength)
                log.RemoveAt(log.Count - 1);
        }


        void OnGUI()
        {
            // Clock is null only if scripts recompiled mid-play, which wipes the session's state.
            if (session == null || session.Clock == null || !visible)
                return;

            float scale = Screen.height / ReferenceHeight;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(10, 10, 330, ReferenceHeight - 20), GUI.skin.box);
            DrawStatus();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(width - 400, 10, 390, ReferenceHeight - 20), GUI.skin.box);
            DrawActions();
            GUILayout.EndArea();

            GUI.matrix = Matrix4x4.identity;
        }

        // --- Status ------------------------------------------------------------------------

        void DrawStatus()
        {
            var clock = session.Clock;
            var creature = session.Creature;

            int hour = Mathf.FloorToInt(clock.Hour);
            int minute = Mathf.FloorToInt((clock.Hour - hour) * 60f);
            string speed = session.IsFastForwarding ? "  <color=#9fb4ff>» fast-forwarding</color>" : "";
            GUILayout.Label($"<b>Day {clock.Day}  {hour:00}:{minute:00}</b>  ({PartOfDay(clock.Hour)}){speed}   {toggleKey} hides", Rich);
            // The trainer and the creature have their own pages in the pause menu now.
            GUILayout.Label("<size=10>Esc → Character / Creature for levels, coins, stats and skills; Care to feed; Teach for commands.</size>", Rich);
            if (creature.FeedbackPending)
                GUILayout.Label("<color=#ffd84d>Just back from battle: Praise or Correct? (Esc → Care)</color>", Rich);

            GUILayout.Space(4);
            GUILayout.Label($"<b>Stores</b> ({session.Base.Crew.Count} crew, {session.Base.Plots.Count} plots)", Rich);
            var stock = new List<string>();
            foreach (var entry in session.Base.Stock.Counts)
            {
                var definition = session.Content.Get<GameDefinition>(entry.Key);
                stock.Add($"{(definition != null ? definition.DisplayName : entry.Key)} {entry.Value}");
            }
            GUILayout.Label(stock.Count > 0 ? string.Join(", ", stock) : "Empty. Forage, farm or put the crew to work.");
        }

        static void Meter(string label, float fraction, Color color) => Menus.StatusPages.Meter(label, fraction, color);

        static string PartOfDay(float hour) => hour switch
        {
            < 5f => "night",
            < 8f => "dawn",
            < 12f => "morning",
            < 17f => "afternoon",
            < 20f => "evening",
            _ => "night",
        };

        // --- Actions -----------------------------------------------------------------------

        void DrawActions()
        {
            tab = (Tab)GUILayout.Toolbar((int)tab, Tabs);

            GUILayout.Space(4);

            actionScroll = GUILayout.BeginScrollView(actionScroll, GUILayout.Height(390));
            switch (tab)
            {
                case Tab.Crew: DrawCrew(); break;
                case Tab.Shop: DrawShop(); break;
                case Tab.Build: DrawBuild(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4);
            GUILayout.Label("Log:");
            foreach (var (text, ok) in log)
                GUILayout.Label(ok ? text : $"<color=#ff9d7d>{text}</color>", Rich);
        }

        void DrawShop()
        {
            var home = session.Base;
            GUILayout.Label($"<b>Shop</b>  —  <color=#ffd84d>{home.Coins} coins</color>", Rich);
            GUILayout.Label($"<size=11>The shop pays {session.BaseRules.sellPriceFraction:P0} of its price for anything it deals in.</size>", Rich);

            if (home.ShopEntries.Count == 0)
            {
                GUILayout.Label("<color=#888888>Nothing on the price list. Fill in the shop in BaseRules.</color>", Rich);
                return;
            }

            GUILayout.Space(4);
            GUILayout.Label("<b>Buy</b>", Rich);
            foreach (var entry in home.ShopEntries)
            {
                if (entry.goods == null || !entry.forSale)
                    continue;

                GUILayout.BeginHorizontal();
                GUILayout.Label($"{entry.goods.DisplayName} <size=10>({home.Stock.Count(entry.goods)} held)</size>", Rich, GUILayout.Width(190));
                foreach (int amount in new[] { 1, 5 })
                {
                    GUI.enabled = home.Coins >= entry.price * amount;
                    if (GUILayout.Button($"x{amount}  {entry.price * amount}c"))
                        Report(home.TryBuy(entry, amount, out string message), message);
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>Sell</b>", Rich);
            bool any = false;
            foreach (var entry in home.ShopEntries)
            {
                int held = entry.goods != null ? home.Stock.Count(entry.goods) : 0;
                if (held <= 0)
                    continue;

                any = true;
                int each = home.SellPrice(entry);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{entry.goods.DisplayName} x{held}", GUILayout.Width(190));
                if (GUILayout.Button($"Sell 1  +{each}c"))
                    Report(home.TrySell(entry, 1, out string message), message);
                if (GUILayout.Button($"All  +{each * held}c"))
                    Report(home.TrySell(entry, held, out string message), message);
                GUILayout.EndHorizontal();
            }
            if (!any)
                GUILayout.Label("  <color=#888888>Nothing in the stores the shop wants.</color>", Rich);
        }

        void DrawCrew()
        {
            var home = session.Base;
            GUILayout.Label($"Workers {home.AssignedWorkers}/{home.WorkerSlots}. Caught creatures work better the longer they're kept well.");
            GUILayout.Label($"<size=11>Crews work overnight, not on the spot. {home.LastDayReport}</size>", Rich);

            var rules = session.BaseRules;
            GUILayout.Label($"<size=11>They work {rules.workStartHour:00}:00–{rules.workEndHour:00}:00 and rest at night. " +
                            $"Right now: {(home.IsWorkTime ? "on shift" : "<color=#9fb4ff>resting</color>")}.</size>", Rich);

            GUILayout.Space(4);
            GUILayout.Label($"<b>Feeding tray</b> — {home.MealsInTray} meal(s). They eat from here and nowhere else.", Rich);
            GUILayout.BeginHorizontal();
            foreach (var food in session.Content.Foods)
            {
                int inStore = home.Stock.Count(food);
                GUI.enabled = inStore > 0;
                if (GUILayout.Button($"+ {food.DisplayName} ({inStore})", RichButton))
                    Report(home.TryFillTray(food, out string message), message);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();

            GUI.enabled = home.MealsInTray > 0;
            if (GUILayout.Button("Take the tray back to the stores"))
            {
                int taken = home.EmptyTray();
                Log($"Took {taken} meal(s) back out of the tray.", true);
            }
            GUI.enabled = true;

            if (!home.HasFoodForCrew && home.Crew.Count > 0)
                GUILayout.Label("<color=#ff9d7d>The tray is empty: the crew will go hungry and work badly.</color>", Rich);
            GUILayout.Space(4);
            if (home.PlotsNeedingWater == 0 && home.Crew.Count > 0)
                GUILayout.Label("<color=#ffb35c>Nothing planted needs watering, so waterers have nothing to do.</color>", Rich);

            if (home.Crew.Count == 0)
                GUILayout.Label("Nobody here yet. Weaken a wild creature out in a zone and throw a ball from the battle Items menu [I] to catch it.");

            GUILayout.Space(4);
            var pouch = home.Essences.Select(e => $"{e.Count} x {e.DisplayName}").ToList();
            GUILayout.Label($"<b>Essence</b>: {(pouch.Count > 0 ? string.Join(", ", pouch) : "none. Release a crew member to get some.")}", Rich);

            BaseCreature toRelease = null;
            foreach (var worker in home.Crew.ToList())
            {
                GUILayout.Space(3);
                string job = worker.Job != null ? worker.Job.DisplayName : "off duty";
                string hunger = worker.DaysUnfed > 0 ? $"  <color=#ff9d7d>unfed {worker.DaysUnfed}d</color>" : "";
                string element = worker.Species != null && worker.Species.Affinity != null ? worker.Species.Affinity.DisplayName : "Neutral";
                GUILayout.Label($"<b>{worker.Name}</b> ({element}) — rank {worker.Rank}, taming {worker.Taming:0}, {job}{hunger}", Rich);

                if (home.IsMaxRank(worker))
                    GUILayout.Label("  <color=#7dff7d>top rank</color>", Rich);
                else
                    Meter("  rank", worker.RankPoints / home.RankPointsToNext(worker.Rank), new Color(0.75f, 0.55f, 1f));
                if (worker.Rank > 1)
                    GUILayout.Label($"  <size=11>rank bonus: works x{home.RankWorkMultiplier(worker):0.00} faster, tires x{home.RankEndurance(worker):0.00} slower</size>", Rich);

                Meter("  stamina", worker.Stamina / BaseCreature.MaxTaming, new Color(0.95f, 0.8f, 0.3f));
                Meter("  calm", 1f - worker.Stress / BaseCreature.MaxTaming, new Color(0.4f, 0.8f, 0.8f));
                if (worker.SpeedBoost > 1f)
                    GUILayout.Label($"  <color=#7dff7d>working {worker.SpeedBoost:0.0}x faster after its meal</color>", Rich);

                if (worker.Job != null && worker.Job.Kind == WorkKind.Gardening)
                {
                    // Not paced by shifts: it tends the plots the moment there's work.
                    string state = worker.Idle ? "<color=#ffb35c>nothing planted, and no seed chosen or in stock</color>" : "tending the plots";
                    GUILayout.Label($"  {state}", Rich);
                    GUILayout.Label($"  <size=11>{DescribeShift(worker)}</size>", Rich);
                    if (!string.IsNullOrEmpty(worker.LastDelivery))
                        GUILayout.Label($"  <size=11>last: {worker.LastDelivery}</size>", Rich);
                }
                else if (worker.Job != null)
                {
                    if (worker.OnBreak)
                    {
                        GUILayout.Label("  <color=#ffb35c>taking a breather — worn out</color>", Rich);
                    }
                    else if (!home.IsWorkTime)
                    {
                        GUILayout.Label("  <color=#9fb4ff>resting for the night</color>", Rich);
                    }
                    else if (worker.Idle)
                    {
                        GUILayout.Label("  <color=#ffb35c>nothing to do right now</color>", Rich);
                    }
                    else
                    {
                        Meter("  shift", worker.ShiftProgress, new Color(0.5f, 0.85f, 0.5f));
                        GUILayout.Label($"  <size=11>each shift: {DescribeShift(worker)} — about {HoursPerShift(worker):0.#}h</size>", Rich);
                    }
                }

                if (!string.IsNullOrEmpty(worker.LastDelivery))
                    GUILayout.Label($"  <size=11>last handed over: {worker.LastDelivery}</size>", Rich);

                if (worker.Contribution.Count > 0)
                {
                    var totals = worker.Contribution.Select(entry => $"{entry.Value} {entry.Key}");
                    GUILayout.Label($"  <size=11><color=#9fd6ff>all told: {string.Join(", ", totals)}</color></size>", Rich);
                }

                GUILayout.BeginHorizontal();
                foreach (var jobOption in session.Content.Jobs)
                {
                    int rank = worker.SuitabilityFor(jobOption);
                    GUI.enabled = rank > 0 && worker.Job != jobOption;
                    if (GUILayout.Button($"{jobOption.DisplayName} {new string('★', rank)}"))
                        Report(home.TryAssign(worker, jobOption, out string message), message);
                    GUI.enabled = true;
                }
                GUI.enabled = worker.Job != null;
                if (GUILayout.Button("Rest"))
                    Report(home.TryAssign(worker, null, out string message), message);
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                bool feeding = feedingWorker == worker;
                GUI.enabled = home.Essences.Count > 0 && !home.IsMaxRank(worker);
                if (GUILayout.Button(feeding ? "Close essence" : "Feed essence"))
                    feedingWorker = feeding ? null : worker;
                GUI.enabled = true;

                if (confirmRelease == worker)
                {
                    if (GUILayout.Button("<color=#ff9d7d>Confirm release</color>", RichButton))
                        toRelease = worker;
                    if (GUILayout.Button("Keep"))
                        confirmRelease = null;
                }
                else if (GUILayout.Button($"Release (tier {worker.Rank} essence)"))
                {
                    confirmRelease = worker;
                }
                GUILayout.EndHorizontal();

                if (feedingWorker == worker)
                    DrawEssenceChoices(worker);
            }

            // Released after the loop so the roster isn't changed while it's being drawn.
            if (toRelease != null)
            {
                Report(home.TryRelease(toRelease, out string message), message);
                confirmRelease = null;
                if (feedingWorker == toRelease)
                    feedingWorker = null;
            }
        }

        BaseCreature feedingWorker;
        BaseCreature confirmRelease;

        /// <summary>Every essence on hand, with how far it would fill this worker's rank bar.</summary>
        void DrawEssenceChoices(BaseCreature worker)
        {
            var home = session.Base;
            var rules = session.BaseRules;
            foreach (var essence in home.Essences.ToList())
            {
                var bonuses = new List<string>();
                var element = worker.Species != null ? worker.Species.Affinity : null;
                if (element != null && essence.Element == element)
                    bonuses.Add($"x{rules.sameElementMultiplier:0.0#} same element");
                if (worker.Species != null && essence.Species == worker.Species)
                    bonuses.Add($"x{rules.sameSpeciesMultiplier:0.0#} same kind");
                string extra = bonuses.Count > 0 ? $"  <color=#7dff7d>{string.Join(", ", bonuses)}</color>" : "";

                float points = home.EssencePointsFor(worker, essence);
                float fill = points / home.RankPointsToNext(worker.Rank);
                if (GUILayout.Button($"  {essence.DisplayName} x{essence.Count}\n<size=10>+{points:0} rank points ({fill:P0} of this rank){extra}</size>", RichButton))
                {
                    Report(home.TryFeedEssence(worker, essence, out string message), message);
                    if (home.Essences.Count == 0 || home.IsMaxRank(worker))
                        feedingWorker = null;
                }
            }
        }

        /// <summary>What one completed shift hands over.</summary>
        string DescribeShift(Base.BaseCreature worker)
        {
            switch (worker.Job.Kind)
            {
                case WorkKind.Watering:
                    return "waters the driest plot";

                case WorkKind.Gardening:
                    int rank = worker.SuitabilityFor(worker.Job);
                    var rules = session.BaseRules;
                    return $"brings in every crop the moment it's ready (x{rules.gardeningYieldMultiplier[Mathf.Clamp(rank, 1, rules.gardeningYieldMultiplier.Length) - 1]:0.#} crops, " +
                           $"{HomeBase.GardenerSeedChance(rank, rules):P0} to save seeds) and sows every empty plot with its chosen seed while there's seed in stock";

                case WorkKind.Scavenging:
                case WorkKind.Foraging:
                case WorkKind.Lumbering:
                case WorkKind.Mining:
                {
                    int skill = worker.SuitabilityFor(worker.Job);
                    string what = worker.Job.Kind switch
                    {
                        WorkKind.Foraging => "food",
                        WorkKind.Scavenging => "chest-like finds",
                        _ => "",
                    };
                    var reachable = session.Base.GatherPool(worker.Job)
                        .Where(entry => entry.tier >= 1 && entry.tier <= skill)
                        .Select(entry => entry.goods.DisplayName);
                    return $"skill {skill}: {skill} find(s) of {skill}-{skill + 1} {what}, from: {string.Join(", ", reachable)}";
                }

                default:
                    return "works";
            }
        }

        /// <summary>Game hours this worker needs to finish a shift, at its current pace.</summary>
        float HoursPerShift(Base.BaseCreature worker)
        {
            float output = worker.OutputFor(worker.Job) * session.BaseRules.workSpeedMultiplier
                * session.Base.RankWorkMultiplier(worker) * session.Base.UpgradeMultiplier;
            if (worker.DaysUnfed > 0)
                output *= session.BaseRules.unfedWorkMultiplier;
            return output > 0f ? worker.Job.HoursPerShift / output : float.PositiveInfinity;
        }

        void DrawBuild()
        {
            var home = session.Base;
            var rules = session.BaseRules;
            int level = session.Player.Level;

            // The base upgrade: one unlocked per trainer level gained.
            int available = home.UpgradesAvailable(level);
            GUILayout.Label($"<b>Base level {home.Upgrades + 1}</b>  —  training and crew work +{home.UpgradeMultiplier - 1f:P0}", Rich);
            var upgradeCost = rules.upgradeCost.Where(e => e.item != null).Select(e => $"{e.amount} {e.item.DisplayName} ({home.Stock.Count(e.item)})");
            GUI.enabled = available > 0 && home.Stock.CanAfford(rules.upgradeCost);
            string unlock = available > 0 ? $"{available} unlocked" : $"next unlocks at trainer level {home.Upgrades + 2}";
            if (GUILayout.Button($"Base upgrade ({unlock})\n<size=10>+{rules.upgradeEfficiencyBonus:P0} training and crew work, room for another hut and more plots  |  {string.Join(", ", upgradeCost)}  |  {rules.upgradeHours:0.#}h</size>", RichButton))
                Report(home.TryBuildUpgrade(level, out string message), message);
            GUI.enabled = true;
            GUILayout.Label($"<size=11>Training station level {home.TrainingStationLevel} ({home.TrainingStationUpgrades}/{home.BaseLevel} upgrades this base level allows). Upgrade it at the training post in the yard.</size>", Rich);

            GUILayout.Space(6);
            foreach (var building in session.Content.Buildings)
            {
                int count = home.CountBuilt(building);
                int max = home.MaxBuilds(building);
                var cost = new List<string>();
                foreach (var entry in building.Cost)
                    cost.Add($"{entry.amount} {entry.item.DisplayName} ({home.Stock.Count(entry.item)})");

                bool full = count >= max;
                string tally = building.RepeatsWithUpgrades ? $" ({count}/{max})" : "";
                GUI.enabled = !full && home.Stock.CanAfford(building.Cost);
                string label = full && !building.RepeatsWithUpgrades
                    ? $"{building.DisplayName} — built"
                    : full
                        ? $"{building.DisplayName}{tally} — upgrade the base to build more"
                        : $"{building.DisplayName}{tally}\n<size=10>{building.Description}  |  {string.Join(", ", cost)}</size>";
                if (GUILayout.Button(label, RichButton))
                    Report(home.TryBuild(building, out string message), message);
                GUI.enabled = true;
            }
        }

        void Report(bool success, string message) => Log(message, success);

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true };

        static GUIStyle richButton;
        static GUIStyle RichButton => richButton ??= new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft };
    }
}
