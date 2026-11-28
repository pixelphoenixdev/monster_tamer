using System;
using System.Collections.Generic;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// The home base (GDD §8): the stockpile, the farm, the buildings and the crew of captured
    /// creatures working them. Everything the crew does happens on the daily tick, so a day away
    /// on an expedition is a day of work done at home.
    /// </summary>
    public class HomeBase : IDisposable
    {
        readonly GameClock clock;
        readonly BaseRules rules;
        readonly ContentRegistry content;
        readonly List<FarmPlot> plots = new();
        readonly List<BaseCreature> crew = new();
        readonly List<BuildingDefinition> built = new();

        public HomeBase(GameClock clock, BaseRules rules, ContentRegistry content)
        {
            this.clock = clock;
            this.rules = rules;
            this.content = content;
            for (int i = 0; i < rules.startingPlots; i++)
                plots.Add(new FarmPlot());
            Coins = rules.startingCoins;

            clock.DayStarted += OnDayStarted;
            clock.Advanced += AdvanceTime;
        }

        public void Dispose()
        {
            clock.DayStarted -= OnDayStarted;
            clock.Advanced -= AdvanceTime;
        }

        /// <summary>
        /// Runs the base forward. Long jumps (a night's sleep, a day away) are walked in short
        /// steps so the crew's watering and the crops' growth interleave the way they would if
        /// the player had watched the hours go by.
        /// </summary>
        public void AdvanceTime(float hours)
        {
            if (hours <= 0f)
                return;

            const float StepHours = 1f;
            float start = clock.TotalHours - hours;
            float done = 0f;

            while (done < hours)
            {
                float step = Mathf.Min(StepHours, hours - done);
                done += step;
                AdvanceWork(step, start + done);
                AdvanceFarm(step);
            }
        }

        /// <summary>What the base did overnight, for the log.</summary>
        public event Action<string> Notice;

        /// <summary>Raised each time a crew member finishes a shift and hands something over.</summary>
        public event Action<BaseCreature> Delivered;

        readonly Dictionary<string, int> sinceReport = new();

        public Inventory Stock { get; } = new();

        /// <summary>The crew's feeding tray. They eat from here and nowhere else.</summary>
        public Inventory Tray { get; } = new();
        public IReadOnlyList<FarmPlot> Plots => plots;
        public IReadOnlyList<BaseCreature> Crew => crew;
        public IReadOnlyList<BuildingDefinition> Buildings => built;

        /// <summary>What the crew did last night, so the player can see their work paid off.</summary>
        public string LastDayReport { get; private set; } = "The crew works overnight. Come back in the morning.";

        /// <summary>Planted plots that are drying out, i.e. work worth doing.</summary>
        public int PlotsNeedingWater
        {
            get
            {
                int thirsty = 0;
                foreach (var plot in plots)
                    if (plot.WantsWater(rules.soakedWater))
                        thirsty++;
                return thirsty;
            }
        }

        /// <summary>True when the tray has something in it for the crew.</summary>
        public bool HasFoodForCrew => MealsInTray > 0;

        public int WorkerSlots
        {
            get
            {
                int slots = rules.startingWorkerSlots;
                foreach (var building in built)
                    slots += building.WorkerSlots;
                return slots;
            }
        }

        public int AssignedWorkers
        {
            get
            {
                int assigned = 0;
                foreach (var creature in crew)
                    if (creature.Job != null)
                        assigned++;
                return assigned;
            }
        }

        // --- Farming -----------------------------------------------------------------------

        public bool TryPlant(int plotIndex, CropDefinition crop, out string message)
        {
            message = null;
            if (plotIndex < 0 || plotIndex >= plots.Count)
                message = "No such plot.";
            else if (!plots[plotIndex].IsEmpty)
                message = "That plot is already growing something.";
            else if (!Stock.TryConsume(crop.Seed))
                message = $"No {crop.Seed.DisplayName} left.";

            if (message != null)
                return false;

            plots[plotIndex].Plant(crop);
            clock.AdvanceHours(rules.plantHours);
            message = $"Planted {crop.DisplayName}.";
            return true;
        }

        public bool TryWater(int plotIndex, out string message)
        {
            message = null;
            if (plotIndex < 0 || plotIndex >= plots.Count || !plots[plotIndex].WantsWater(rules.soakedWater))
            {
                message = "Nothing there needs watering.";
                return false;
            }

            plots[plotIndex].AddWater(rules.waterPerWatering);
            clock.AdvanceHours(rules.waterHours);
            message = $"Watered the plot ({rules.waterHours * 60f:0} minutes). Assign a waterer and you won't have to.";
            return true;
        }

        public bool TryHarvest(int plotIndex, out string message)
        {
            message = null;
            if (plotIndex < 0 || plotIndex >= plots.Count || !plots[plotIndex].IsReady)
            {
                message = "Nothing ready there.";
                return false;
            }

            var crop = plots[plotIndex].Harvest();
            Stock.Add(crop.Harvest, crop.HarvestAmount);
            message = $"Harvested {crop.HarvestAmount} x {crop.Harvest.DisplayName}";

            // Seed saved from the crop, so farming sustains itself without an outside supply.
            if (crop.SeedsReturned > 0 && crop.Seed != null)
            {
                Stock.Add(crop.Seed, crop.SeedsReturned);
                message += $" and saved {crop.SeedsReturned} x {crop.Seed.DisplayName}";
            }

            clock.AdvanceHours(rules.harvestHours);
            message += ".";
            return true;
        }

        /// <summary>
        /// The trainer scrounging around the base: a slow trickle of food and seeds that keeps a
        /// run from dead-ending when the stores empty.
        /// </summary>
        public bool TryForage(out string message)
        {
            var found = new List<string>();

            if (rules.forageFoods.Length > 0)
            {
                var food = rules.forageFoods[UnityEngine.Random.Range(0, rules.forageFoods.Length)];
                Stock.Add(food, 1);
                found.Add(food.DisplayName);
            }

            if (rules.forageItems.Length > 0 && UnityEngine.Random.value < rules.forageItemChance)
            {
                var item = rules.forageItems[UnityEngine.Random.Range(0, rules.forageItems.Length)];
                Stock.Add(item, 1);
                found.Add(item.DisplayName);
            }

            clock.AdvanceHours(rules.forageHours);
            message = found.Count > 0
                ? $"Foraged around the base and found {string.Join(" and ", found)}."
                : "Foraged around the base and found nothing worth keeping.";
            return found.Count > 0;
        }

        // --- Building & crew ---------------------------------------------------------------

        /// <summary>Base upgrades built so far. Each makes training and crew work a little more efficient.</summary>
        public int Upgrades { get; private set; }

        /// <summary>Multiplier on training gains and crew work speed from base upgrades.</summary>
        public float UpgradeMultiplier => 1f + rules.upgradeEfficiencyBonus * Upgrades;

        /// <summary>One upgrade is unlocked for every trainer level gained past the first.</summary>
        public int UpgradesAvailable(int playerLevel) => Mathf.Max(0, playerLevel - 1 - Upgrades);

        public bool TryBuildUpgrade(int playerLevel, out string message)
        {
            if (UpgradesAvailable(playerLevel) <= 0)
            {
                message = "No base upgrade unlocked. Gain a trainer level to unlock the next.";
                return false;
            }
            if (!Stock.TryPay(rules.upgradeCost))
            {
                message = "Not enough materials for a base upgrade.";
                return false;
            }

            Upgrades++;
            clock.AdvanceHours(rules.upgradeHours);
            message = $"Upgraded the base to level {Upgrades + 1}: training and crew work are {UpgradeMultiplier - 1f:P0} more efficient, and there's room for more plots and huts.";
            return true;
        }

        /// <summary>The base's level: 1 before any upgrade.</summary>
        public int BaseLevel => Upgrades + 1;

        // --- Training station --------------------------------------------------------------

        /// <summary>Training station upgrades built so far. Each makes training a little more effective.</summary>
        public int TrainingStationUpgrades { get; private set; }

        public int TrainingStationLevel => TrainingStationUpgrades + 1;

        /// <summary>Multiplier on training gains from the training station.</summary>
        public float TrainingStationMultiplier => 1f + rules.trainingStationBonus * TrainingStationUpgrades;

        /// <summary>One station upgrade per base level, so a level 1 base allows one and a level 2 base two.</summary>
        public bool TrainingStationAtCap => TrainingStationUpgrades >= BaseLevel;

        /// <summary>
        /// What the next station upgrade costs. Each step has its own list in the rules; past the
        /// last one, its amounts grow by that much again per extra step.
        /// </summary>
        public ItemAmount[] TrainingStationUpgradeCost()
        {
            var steps = rules.trainingStationCosts;
            if (steps == null || steps.Length == 0)
                return new ItemAmount[0];
            if (TrainingStationUpgrades < steps.Length)
                return steps[TrainingStationUpgrades].cost ?? new ItemAmount[0];

            var last = steps[steps.Length - 1].cost ?? new ItemAmount[0];
            int factor = TrainingStationUpgrades - steps.Length + 2; // twice the last step, then three times...
            var scaled = new ItemAmount[last.Length];
            for (int i = 0; i < last.Length; i++)
                scaled[i] = new ItemAmount { item = last[i].item, amount = last[i].amount * factor };
            return scaled;
        }

        public bool TryUpgradeTrainingStation(out string message)
        {
            if (TrainingStationAtCap)
            {
                message = $"The training station is as good as a level {BaseLevel} base allows. Upgrade the base first.";
                return false;
            }
            var cost = TrainingStationUpgradeCost();
            if (!Stock.TryPay(cost))
            {
                message = $"Not enough materials for the training station. It needs {DescribeCost(cost)}.";
                return false;
            }

            TrainingStationUpgrades++;
            clock.AdvanceHours(rules.trainingStationUpgradeHours);
            message = $"Upgraded the training station to level {TrainingStationLevel}: training is {TrainingStationMultiplier - 1f:P0} more effective.";
            return true;
        }

        /// <summary>A cost in plain terms with what's in stock, e.g. "6 Wood (have 2), 4 Stone (have 9)".</summary>
        public string DescribeCost(IReadOnlyList<ItemAmount> cost)
        {
            var parts = new List<string>();
            foreach (var entry in cost)
                if (entry.item != null)
                    parts.Add($"{entry.amount} {entry.item.DisplayName} (have {Stock.Count(entry.item)})");
            return parts.Count > 0 ? string.Join(", ", parts) : "nothing";
        }

        public int CountBuilt(BuildingDefinition building)
        {
            int count = 0;
            foreach (var existing in built)
                if (existing == building)
                    count++;
            return count;
        }

        /// <summary>How many of this building the base has room for right now.</summary>
        public int MaxBuilds(BuildingDefinition building) => building.RepeatsWithUpgrades ? 1 + Upgrades : 1;

        public bool TryBuild(BuildingDefinition building, out string message)
        {
            if (CountBuilt(building) >= MaxBuilds(building))
            {
                message = building.RepeatsWithUpgrades
                    ? $"No room for another {building.DisplayName}. Upgrade the base first."
                    : $"{building.DisplayName} is already built.";
                return false;
            }
            if (!Stock.TryPay(building.Cost))
            {
                message = $"Not enough materials for {building.DisplayName}.";
                return false;
            }

            built.Add(building);
            for (int i = 0; i < building.FarmPlots; i++)
                plots.Add(new FarmPlot());
            clock.AdvanceHours(rules.buildHours);
            message = $"Built {building.DisplayName}.";
            return true;
        }

        public BaseCreature AddCaptured(CreatureSpeciesDefinition species, string name)
        {
            var captured = new BaseCreature(name, species, rules.startingTaming);
            crew.Add(captured);
            return captured;
        }

        // --- Companion -------------------------------------------------------------------

        /// <summary>
        /// The crew member out in the world with the trainer, if any. Its work skills (with the
        /// raised creature's) decide what the trainer can gather out there. It doesn't work at
        /// the base while it's away.
        /// </summary>
        public BaseCreature Companion { get; private set; }

        /// <summary>Takes a crew member along as the companion (null leaves the current one at home).</summary>
        public bool TrySetCompanion(BaseCreature creature, out string message)
        {
            if (creature == null)
            {
                message = Companion != null ? $"{Companion.Name} stays at the base." : "No companion.";
                Companion = null;
                return true;
            }
            if (!crew.Contains(creature))
            {
                message = "That creature isn't in the crew.";
                return false;
            }

            string left = creature.Job != null ? $" It left its {creature.Job.DisplayName} job." : "";
            creature.Job = null;
            creature.Idle = false;
            Companion = creature;
            message = $"{creature.Name} comes along as your companion.{left}";
            return true;
        }

        internal void RestoreCompanion(BaseCreature creature) => Companion = creature != null && crew.Contains(creature) ? creature : null;

        public bool TryAssign(BaseCreature creature, JobDefinition job, out string message)
        {
            message = null;
            if (job != null && creature == Companion)
            {
                message = $"{creature.Name} is out with you as your companion. Leave it at the base first.";
                return false;
            }
            if (job != null && creature.Job == null && AssignedWorkers >= WorkerSlots)
            {
                message = "No room for another worker. Build more housing.";
                return false;
            }
            if (job != null && creature.SuitabilityFor(job) <= 0)
            {
                message = $"{creature.Name} has no aptitude for {job.DisplayName}.";
                return false;
            }

            creature.Job = job;
            message = job != null ? $"{creature.Name} now works {job.DisplayName}." : $"{creature.Name} is off duty.";
            if (job != null && job.Kind == WorkKind.Gardening)
                Garden(); // gets straight to work on anything already waiting
            return true;
        }

        // --- The daily tick ----------------------------------------------------------------

        void OnDayStarted(int day)
        {
            int fed = 0, hungry = 0;
            foreach (var creature in crew)
            {
                creature.RestForTheNight(); // a night's sleep puts stamina and stress right

                var meal = TakeMealFromTray();
                if (meal != null)
                {
                    fed++;
                    creature.DaysUnfed = 0;
                    creature.Taming += rules.tamingPerFedDay;
                    ApplyMeal(creature, meal);
                }
                else
                {
                    hungry++;
                    creature.DaysUnfed++;
                    creature.Taming -= rules.tamingLostWhenUnfed;
                }
            }

            AutoWater();
            ReportDay(fed, hungry);
            sinceReport.Clear();
        }

        /// <summary>
        /// The ground drying out and the crops creeping along, day and night alike. A gardener
        /// brings in anything that ripened and resows the empty plots straight after.
        /// </summary>
        public void AdvanceFarm(float hours)
        {
            if (hours <= 0f)
                return;

            foreach (var plot in plots)
                plot.PassTime(hours, rules);
            Garden();
        }

        public void AdvanceWork(float hours) => AdvanceWork(hours, clock.TotalHours);

        /// <summary>
        /// The crew working through the day, an hour at a time. Each of them fills up a shift at
        /// a rate set by its aptitude and how settled it is, and hands over the job's output when
        /// the shift completes, so the player can watch the work happen. Gardening isn't paced
        /// by shifts; see <see cref="Garden"/>.
        /// </summary>

        /// <param name="endTotalHours">When this span of hours ends, so the working window can be clipped.</param>
        public void AdvanceWork(float hours, float endTotalHours)
        {
            if (hours <= 0f)
                return;

            // The crew keep daylight hours: a span that runs into the night only counts its day part.
            hours = WorkingHoursIn(endTotalHours - hours, endTotalHours);
            if (hours <= 0f)
            {
                foreach (var resting in crew)
                    resting.Idle = false;
                return;
            }

            foreach (var creature in crew)
            {
                // A food boost only lasts so long.
                if (creature.SpeedBoost > 1f && clock.TotalHours >= creature.BoostEndsAtHour)
                    creature.SpeedBoost = 1f;

                if (creature.Job == null)
                {
                    creature.ShiftProgress = 0f;
                    creature.Idle = false;
                    continue;
                }

                // Gardeners tend the plots the moment there's something to do (see Garden), so
                // they neither fill a shift nor tire from one.
                if (creature.Job.Kind == WorkKind.Gardening)
                {
                    creature.ShiftProgress = 0f;
                    creature.Idle = !AnythingGrowing && !HasGardeningWork;
                    continue;
                }

                // Worn out or wound up: it stops until it has pulled itself together.
                if (creature.OnBreak)
                {
                    creature.Stamina += rules.staminaPerBreakHour * hours;
                    creature.Stress -= rules.stressReliefPerBreakHour * hours;
                    if (creature.Stamina >= rules.backToWorkStamina && creature.Stress <= rules.backToWorkStress)
                        creature.OnBreak = false;
                    continue;
                }

                // Hungry creatures still work, just badly: never a dead stop.
                float output = creature.OutputFor(creature.Job) * creature.SpeedBoost * rules.workSpeedMultiplier
                    * RankWorkMultiplier(creature) * UpgradeMultiplier;
                if (creature.DaysUnfed > 0)
                    output *= rules.unfedWorkMultiplier;

                creature.Idle = !HasWorkFor(creature.Job);
                if (creature.Idle || output <= 0f)
                    continue;

                float endurance = RankEndurance(creature);
                creature.Stamina -= rules.staminaPerWorkHour * hours / endurance;
                creature.Stress += rules.stressPerWorkHour * hours / endurance;
                if (creature.NeedsBreak)
                {
                    creature.OnBreak = true;

                    // It stops for a bite if there's anything in the tray, which is where a
                    // stamina meal or a calming treat earns its keep.
                    var snack = TakeMealFromTray();
                    if (snack != null)
                    {
                        ApplyMeal(creature, snack);
                        Notice?.Invoke($"{creature.Name} stopped for a breather and ate {snack.DisplayName}.");
                    }
                    else
                    {
                        Notice?.Invoke($"{creature.Name} is worn out and has stopped for a breather.");
                    }
                }

                creature.ShiftProgress += output * hours / creature.Job.HoursPerShift;
                while (creature.ShiftProgress >= 1f)
                {
                    creature.ShiftProgress -= 1f;
                    if (!FinishShift(creature))
                        break;
                }
            }
        }

        /// <summary>Hands over one shift's work. False when there turned out to be nothing to do.</summary>
        bool FinishShift(BaseCreature creature)
        {
            var job = creature.Job;
            var delivered = new List<string>();

            switch (job.Kind)
            {
                case WorkKind.Watering:
                    // One plot a shift, always the driest, so the work goes where it's needed most.
                    if (WaterPlots(1) == 0)
                    {
                        creature.Idle = true;
                        return false;
                    }
                    delivered.Add("1 plot watered");
                    creature.RecordContribution("plots watered", 1);
                    Tally(sinceReport, "watered plots", 1);
                    break;

                case WorkKind.Scavenging:
                case WorkKind.Foraging:
                case WorkKind.Lumbering:
                case WorkKind.Mining:
                    // Anything of its kind can turn up; the better it is at the job, the more and the finer.
                    var found = Gathering.Roll(GatherPool(job), creature.SuitabilityFor(job), GatherRandom);
                    if (found.Count == 0)
                        return false;
                    foreach (var (goods, amount) in found)
                    {
                        Stock.Add(goods, amount);
                        delivered.Add($"{amount} x {goods.DisplayName}");
                        creature.RecordContribution(goods.DisplayName, amount);
                        Tally(sinceReport, goods.DisplayName, amount);
                    }
                    break;
            }

            creature.LastDelivery = string.Join(", ", delivered);
            Delivered?.Invoke(creature);
            return true;
        }

        /// <summary>Where gatherers' luck comes from. Tests seed it.</summary>
        internal System.Random GatherRandom { get; set; } = new();

        /// <summary>
        /// What a worker at this job could bring back, each with its gather tier: the job's own
        /// product for a lumberjack or miner, otherwise as <see cref="GatherPool(WorkKind)"/>.
        /// </summary>
        public List<(GameDefinition goods, int tier)> GatherPool(JobDefinition job)
        {
            if ((job.Kind == WorkKind.Lumbering || job.Kind == WorkKind.Mining))
                return job.Product != null
                    ? new List<(GameDefinition, int)> { (job.Product, 1) }
                    : new List<(GameDefinition, int)>();
            return GatherPool(job.Kind);
        }

        /// <summary>
        /// What a gatherer could bring back, each with its gather tier: every food for a forager;
        /// for a scavenger, every item that can be gathered plus anything that turns up in the
        /// world's chests. Things of tier 0 are never gathered, unless chests hold them.
        /// </summary>
        public List<(GameDefinition goods, int tier)> GatherPool(WorkKind kind)
        {
            var pool = new List<(GameDefinition, int)>();
            if (content == null)
                return pool;
            if (kind == WorkKind.Foraging)
                foreach (var food in content.Foods)
                {
                    if (food != null)
                        pool.Add((food, food.GatherTier));
                }
            else if (kind == WorkKind.Scavenging)
            {
                foreach (var item in content.Items)
                {
                    if (item != null)
                        pool.Add((item, item.GatherTier));
                }

                // The same sort of finds as a chest: anything a map's chests can hold, at its own
                // gather tier but never out of reach (a chest-only find counts as common).
                foreach (var map in content.Maps)
                {
                    if (map == null)
                        continue;
                    foreach (var loot in map.ChestLootTable)
                    {
                        if (loot.goods == null)
                            continue;
                        int tier = Mathf.Max(1, GatherTierOf(loot.goods));
                        int index = pool.FindIndex(entry => entry.Item1 == loot.goods);
                        if (index >= 0)
                            pool[index] = (loot.goods, Mathf.Max(1, pool[index].Item2));
                        else
                            pool.Add((loot.goods, tier));
                    }
                }
            }
            return pool;
        }

        static int GatherTierOf(GameDefinition goods) => goods switch
        {
            ItemDefinition item => item.GatherTier,
            FoodItemDefinition food => food.GatherTier,
            _ => 0,
        };

        bool HasWorkFor(JobDefinition job) => job.Kind switch
        {
            WorkKind.Watering => PlotsNeedingWater > 0,
            WorkKind.Gardening => HasGardeningWork,
            _ => true,
        };

        // --- Gardening ---------------------------------------------------------------------

        /// <summary>A crop ready to bring in, or an empty plot with a chosen seed that's in stock.</summary>
        public bool HasGardeningWork
        {
            get
            {
                foreach (var plot in plots)
                    if (plot.IsReady || CanAutoPlant(plot))
                        return true;
                return false;
            }
        }

        /// <summary>Any plot with a crop in it, ripe or not.</summary>
        public bool AnythingGrowing
        {
            get
            {
                foreach (var plot in plots)
                    if (!plot.IsEmpty)
                        return true;
                return false;
            }
        }

        bool CanAutoPlant(FarmPlot plot) =>
            plot.IsEmpty && plot.AutoCrop != null && plot.AutoCrop.Seed != null && Stock.Has(plot.AutoCrop.Seed);

        /// <summary>Crops a gardener of this aptitude (1-3) brings in from one harvest: the more skilled, the more.</summary>
        public static int GardenerYield(CropDefinition crop, int gardeningRank, BaseRules rules) =>
            Mathf.Max(1, Mathf.FloorToInt(crop.HarvestAmount * ByRank(rules.gardeningYieldMultiplier, gardeningRank, 1f) + 0.5f));

        /// <summary>Chance (0-1) a gardener of this aptitude saves the crop's seeds when it harvests.</summary>
        public static float GardenerSeedChance(int gardeningRank, BaseRules rules) =>
            Mathf.Clamp01(ByRank(rules.gardeningSeedChance, gardeningRank, 0f));

        static float ByRank(float[] table, int rank, float fallback)
        {
            if (table == null || table.Length == 0 || rank <= 0)
                return fallback;
            return table[Mathf.Min(rank, table.Length) - 1];
        }

        /// <summary>Choose the seed a gardener sows in this plot whenever it's empty. Null for none.</summary>
        public void SetAutoCrop(int plotIndex, CropDefinition crop)
        {
            if (plotIndex < 0 || plotIndex >= plots.Count)
                return;

            plots[plotIndex].AutoCrop = crop;
            Garden(); // a gardener on hand sows it straight away
        }

        /// <summary>The most skilled creature assigned to gardening, or null if nobody is.</summary>
        public BaseCreature BestGardener
        {
            get
            {
                BaseCreature best = null;
                foreach (var creature in crew)
                    if (creature.Job != null && creature.Job.Kind == WorkKind.Gardening
                        && (best == null || creature.SuitabilityFor(creature.Job) > best.SuitabilityFor(best.Job)))
                        best = creature;
                return best;
            }
        }

        /// <summary>
        /// Garden work isn't paced by shifts: while anyone is assigned to gardening, every ready
        /// crop is brought in and every empty plot with a chosen seed in stock is sown, the moment
        /// it can be. Level decides how much a harvest yields and the odds of getting seed back;
        /// that seed roll is the only chance involved. Returns how many plots it tended.
        /// </summary>
        public int Garden()
        {
            var gardener = BestGardener;
            if (gardener == null)
                return 0;

            int rank = gardener.SuitabilityFor(gardener.Job);
            var done = new List<string>();

            foreach (var plot in plots)
            {
                if (plot.IsReady)
                    done.Add(HarvestForGardener(plot, gardener, rank));

                // Straight back into the ground, if there's seed for it.
                if (CanAutoPlant(plot))
                {
                    Stock.TryConsume(plot.AutoCrop.Seed);
                    plot.Plant(plot.AutoCrop);
                    gardener.RecordContribution("plots planted", 1);
                    Tally(sinceReport, "planted plots", 1);
                    done.Add($"planted {plot.AutoCrop.DisplayName}");
                }
            }

            if (done.Count > 0)
            {
                gardener.LastDelivery = string.Join(", ", done);
                Delivered?.Invoke(gardener);
            }
            return done.Count;
        }

        string HarvestForGardener(FarmPlot plot, BaseCreature gardener, int rank)
        {
            var crop = plot.Harvest();
            int amount = GardenerYield(crop, rank, rules);
            Stock.Add(crop.Harvest, amount);
            gardener.RecordContribution(crop.Harvest.DisplayName, amount);
            Tally(sinceReport, crop.Harvest.DisplayName, amount);
            string result = $"harvested {amount} x {crop.Harvest.DisplayName}";

            if (crop.Seed != null && crop.SeedsReturned > 0 && UnityEngine.Random.value < GardenerSeedChance(rank, rules))
            {
                Stock.Add(crop.Seed, crop.SeedsReturned);
                Tally(sinceReport, crop.Seed.DisplayName, crop.SeedsReturned);
                result += $" (+{crop.SeedsReturned} {crop.Seed.DisplayName})";
            }
            return result;
        }

        /// <summary>True while the crew are on shift rather than asleep.</summary>
        public bool IsWorkTime => clock.Hour >= rules.workStartHour && clock.Hour < rules.workEndHour;

        /// <summary>
        /// How many of the hours between two points on the clock fall inside the working day.
        /// Both are <see cref="GameClock.TotalHours"/>, so this handles spans crossing midnight.
        /// </summary>
        public float WorkingHoursIn(float fromTotalHours, float toTotalHours)
        {
            float worked = 0f;
            float dayLength = rules.workEndHour - rules.workStartHour;
            if (dayLength <= 0f)
                return 0f;

            // Walk day by day, clipping each working window against the span.
            float firstDay = Mathf.Floor(fromTotalHours / GameClock.HoursPerDay);
            float lastDay = Mathf.Floor(toTotalHours / GameClock.HoursPerDay);
            for (float day = firstDay; day <= lastDay; day++)
            {
                float windowStart = day * GameClock.HoursPerDay + rules.workStartHour;
                float windowEnd = windowStart + dayLength;
                worked += Mathf.Max(0f, Mathf.Min(toTotalHours, windowEnd) - Mathf.Max(fromTotalHours, windowStart));
            }
            return worked;
        }

        // --- Rank and essence --------------------------------------------------------------

        readonly List<EssenceStack> essences = new();

        /// <summary>Essence left by released crew, waiting to be fed to the rest.</summary>
        public IReadOnlyList<EssenceStack> Essences => essences;

        /// <summary>How much faster a creature works for its rank.</summary>
        public float RankWorkMultiplier(BaseCreature creature) => 1f + rules.workBonusPerRank * (creature.Rank - 1);

        /// <summary>How much slower a creature tires and frets for its rank.</summary>
        public float RankEndurance(BaseCreature creature) => 1f + rules.enduranceBonusPerRank * (creature.Rank - 1);

        /// <summary>Rank points needed to go from this rank to the next.</summary>
        public float RankPointsToNext(int rank) => rules.rankPointsBase * rank;

        public bool IsMaxRank(BaseCreature creature) => creature.Rank >= rules.maxRank;

        /// <summary>
        /// Rank points one essence would give this creature: more for a higher tier, x1.3 of the
        /// same element, and x2 from the very same kind. The two bonuses stack.
        /// </summary>
        public float EssencePointsFor(BaseCreature creature, EssenceStack essence)
        {
            float points = rules.essencePointsPerTier * essence.Tier;
            var element = creature.Species != null ? creature.Species.Affinity : null;
            if (element != null && essence.Element == element)
                points *= rules.sameElementMultiplier;
            if (creature.Species != null && essence.Species == creature.Species)
                points *= rules.sameSpeciesMultiplier;
            return points;
        }

        /// <summary>Lets a crew member go. It leaves essence behind, as strong as its rank.</summary>
        public bool TryRelease(BaseCreature creature, out string message)
        {
            if (creature == null || !crew.Remove(creature))
            {
                message = "That creature isn't in the crew.";
                return false;
            }

            if (Companion == creature)
                Companion = null;
            AddEssence(creature.Species, creature.Rank, rules.essencePerRelease);
            message = $"Released {creature.Name}. It left {rules.essencePerRelease} x tier {creature.Rank} essence behind.";
            return true;
        }

        /// <summary>Feeds one essence to a crew member, filling its rank bar and ranking it up when full.</summary>
        public bool TryFeedEssence(BaseCreature creature, EssenceStack essence, out string message)
        {
            if (creature == null || !crew.Contains(creature))
                message = "That creature isn't in the crew.";
            else if (essence == null || essence.Count <= 0 || !essences.Contains(essence))
                message = "No essence like that left.";
            else if (IsMaxRank(creature))
                message = $"{creature.Name} is already at the top rank.";
            else
                message = null;

            if (message != null)
                return false;

            float points = EssencePointsFor(creature, essence);
            essence.Count--;
            if (essence.Count <= 0)
                essences.Remove(essence);

            creature.RankPoints += points;
            int before = creature.Rank;
            while (!IsMaxRank(creature) && creature.RankPoints >= RankPointsToNext(creature.Rank))
            {
                creature.RankPoints -= RankPointsToNext(creature.Rank);
                creature.Rank++;
            }
            if (IsMaxRank(creature))
                creature.RankPoints = 0f;

            message = creature.Rank > before
                ? $"{creature.Name} absorbed the essence (+{points:0}) and rose to rank {creature.Rank}! It works faster now."
                : $"{creature.Name} absorbed the essence (+{points:0} rank).";
            return true;
        }

        void AddEssence(CreatureSpeciesDefinition species, int tier, int count)
        {
            if (count <= 0)
                return;

            foreach (var stack in essences)
            {
                if (stack.Matches(species, tier))
                {
                    stack.Count += count;
                    return;
                }
            }
            essences.Add(new EssenceStack(species, tier, count));
        }

        // --- Shop --------------------------------------------------------------------------

        /// <summary>Coins, earned by selling to the shop.</summary>
        public int Coins { get; private set; }

        /// <summary>Empties the purse, as when the trainer is beaten out in the world. Returns what was lost.</summary>
        public int LoseAllCoins()
        {
            int lost = Coins;
            Coins = 0;
            return lost;
        }

        public IReadOnlyList<ShopEntry> ShopEntries => rules.shop;

        /// <summary>What the shop pays for one of these.</summary>
        public int SellPrice(ShopEntry entry) => Mathf.Max(1, Mathf.RoundToInt(entry.price * rules.sellPriceFraction));

        public bool TryBuy(ShopEntry entry, int amount, out string message)
        {
            if (entry.goods == null || !entry.forSale || amount <= 0)
            {
                message = "The shop doesn't sell that.";
                return false;
            }

            int cost = entry.price * amount;
            if (Coins < cost)
            {
                message = $"Not enough coins for {amount} x {entry.goods.DisplayName} ({cost} needed, {Coins} held).";
                return false;
            }

            Coins -= cost;
            Stock.Add(entry.goods, amount);
            message = $"Bought {amount} x {entry.goods.DisplayName} for {cost} coins.";
            return true;
        }

        public bool TrySell(ShopEntry entry, int amount, out string message)
        {
            if (entry.goods == null || amount <= 0)
            {
                message = "The shop won't take that.";
                return false;
            }
            if (!Stock.TryConsume(entry.goods, amount))
            {
                message = $"You don't have {amount} x {entry.goods.DisplayName} in the stores.";
                return false;
            }

            int earned = SellPrice(entry) * amount;
            Coins += earned;
            message = $"Sold {amount} x {entry.goods.DisplayName} for {earned} coins.";
            return true;
        }

        // --- Crafting ----------------------------------------------------------------------

        public bool TryCraft(CraftingRecipeDefinition recipe, out string message)
        {
            if (!Stock.TryPay(recipe.Cost))
            {
                message = $"Not enough materials for {recipe.Result.item.DisplayName}.";
                return false;
            }

            Stock.Add(recipe.Result.item, recipe.Result.amount);
            clock.AdvanceHours(recipe.Hours);
            message = $"Made {recipe.Result.amount} x {recipe.Result.item.DisplayName}.";
            return true;
        }

        /// <summary>Spends one ball of this kind. False when there are none left.</summary>
        public bool TryUseCaptureBall(CaptureBallDefinition ball) => ball != null && Stock.TryConsume(ball);

        public int CaptureBallCount(CaptureBallDefinition ball) => ball != null ? Stock.Count(ball) : 0;

        /// <summary>Balls in the stores, counting every kind.</summary>
        public int CaptureBalls
        {
            get
            {
                int total = 0;
                foreach (var ball in rules.captureBalls)
                    total += CaptureBallCount(ball);
                return total;
            }
        }

        int AutoWater()
        {
            int watered = 0;
            foreach (var building in built)
                watered += WaterPlots(building.PlotsWateredDaily);
            return watered;
        }

        /// <summary>Waters the driest plots first, so nothing is left to wither while another is topped up.</summary>
        int WaterPlots(int count)
        {
            int watered = 0;
            for (int i = 0; i < count; i++)
            {
                FarmPlot driest = null;
                foreach (var plot in plots)
                    if (plot.WantsWater(rules.soakedWater) && (driest == null || plot.Water < driest.Water))
                        driest = plot;

                if (driest == null)
                    break;

                driest.AddWater(rules.waterPerWatering);
                watered++;
            }
            return watered;
        }

        /// <summary>Total meals in the stores, whatever kind.</summary>
        public int MealsInStore => CountMeals(Stock);

        /// <summary>Meals sitting in the crew's tray.</summary>
        public int MealsInTray => CountMeals(Tray);

        int CountMeals(Inventory inventory)
        {
            int meals = 0;
            foreach (var food in content.Foods)
                meals += inventory.Count(food);
            return meals;
        }

        /// <summary>Moves a meal from the stores into the crew's tray.</summary>
        public bool TryFillTray(Care.FoodItemDefinition food, out string message)
        {
            if (!Stock.TryConsume(food))
            {
                message = $"No {food.DisplayName} in the stores.";
                return false;
            }

            Tray.Add(food, 1);
            message = $"Put {food.DisplayName} in the crew's tray.";
            return true;
        }

        /// <summary>Takes everything back out of the tray, e.g. to feed the raised creature instead.</summary>
        public int EmptyTray()
        {
            int taken = 0;
            foreach (var food in content.Foods)
            {
                int count = Tray.Count(food);
                if (count <= 0)
                    continue;

                Tray.Add(food, -count);
                Stock.Add(food, count);
                taken += count;
            }
            return taken;
        }

        /// <summary>
        /// Feeds one crew member from the tray only. The stores are the raised creature's, so an
        /// empty tray means a hungry crew, never a starved creature.
        /// </summary>
        Care.FoodItemDefinition TakeMealFromTray()
        {
            foreach (var food in content.Foods)
                if (Tray.TryConsume(food))
                    return food;
            return null;
        }

        /// <summary>Different meals do different things for a worker (GDD §5.5, applied to the crew).</summary>
        void ApplyMeal(BaseCreature creature, Care.FoodItemDefinition food)
        {
            var effect = food.ForCrew;
            creature.Stamina += effect.stamina;
            creature.Stress -= effect.stressRelief;

            if (effect.speedBoost > 1f && effect.boostHours > 0f)
            {
                creature.SpeedBoost = effect.speedBoost;
                creature.BoostEndsAtHour = clock.TotalHours + effect.boostHours;
            }
        }

        static void Tally(Dictionary<string, int> tally, string name, int amount)
        {
            if (amount <= 0)
                return;
            tally.TryGetValue(name, out int existing);
            tally[name] = existing + amount;
        }

        void ReportDay(int fed, int hungry)
        {
            if (crew.Count == 0)
            {
                LastDayReport = "No crew yet. Catch a wild creature to put one to work.";
                return;
            }

            var parts = new List<string>();
            foreach (var entry in sinceReport)
                parts.Add(entry.Key switch
                {
                    "watered plots" => $"watered {entry.Value} plot(s)",
                    "planted plots" => $"planted {entry.Value} plot(s)",
                    _ => $"{entry.Value} x {entry.Key}",
                });

            string work = parts.Count > 0 ? string.Join(", ", parts) : "nothing";
            string hunger = hungry > 0 ? $" {hungry} went hungry, and worked badly for it." : "";

            // Say why nothing happened, rather than leaving the player guessing.
            string why = "";
            if (parts.Count == 0)
            {
                if (AssignedWorkers == 0)
                    why = " Nobody is assigned to a job.";
                else if (PlotsNeedingWater == 0 && AnyoneWorking(WorkKind.Watering))
                    why = " There was nothing planted to water.";
                else if (!AnythingGrowing && !HasGardeningWork && AnyoneWorking(WorkKind.Gardening))
                    why = " The gardener had nothing to do: pick a seed for each plot, and keep those seeds in stock.";
            }

            LastDayReport = $"Yesterday: the crew ({fed} fed) got through {work}.{hunger}{why}";
            Notice?.Invoke(LastDayReport);
        }

        bool AnyoneWorking(WorkKind kind)
        {
            foreach (var creature in crew)
                if (creature.Job != null && creature.Job.Kind == kind)
                    return true;
            return false;
        }

        // --- Save support ------------------------------------------------------------------

        internal void ClearForLoad()
        {
            Stock.Clear();
            Tray.Clear();
            crew.Clear();
            Companion = null;
            built.Clear();
            plots.Clear();
            essences.Clear();
            Coins = rules.startingCoins;
            Upgrades = 0;
            TrainingStationUpgrades = 0;
        }

        internal void RestoreUpgrades(int upgrades) => Upgrades = Mathf.Max(0, upgrades);

        internal void RestoreTrainingStation(int upgrades) => TrainingStationUpgrades = Mathf.Max(0, upgrades);

        /// <summary>A negative count means the save predates coins, so the starting purse stands.</summary>
        internal void RestoreCoins(int coins)
        {
            if (coins >= 0)
                Coins = coins;
        }

        internal void RestoreEssence(CreatureSpeciesDefinition species, int tier, int count) => AddEssence(species, tier, count);

        internal void RestorePlot(CropDefinition crop, float water, float growth, CropDefinition autoCrop = null)
        {
            var plot = new FarmPlot();
            plot.Restore(crop, water, growth, autoCrop);
            plots.Add(plot);
        }

        internal void RestoreCrew(BaseCreature creature) => crew.Add(creature);

        internal void RestoreBuilding(BuildingDefinition building)
        {
            if (building != null)
                built.Add(building);
        }
    }
}
