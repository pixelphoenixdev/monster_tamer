using System.Collections.Generic;
using System.Linq;
using CreatureGame.Base;
using CreatureGame.Battle;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class HomeBaseTests
    {
        readonly List<Object> created = new();
        BaseRules rules;
        ContentRegistry registry;
        GameClock clock;
        HomeBase home;

        ItemDefinition seed, wood;
        FoodItemDefinition grain, meat;
        CropDefinition grainCrop;
        JobDefinition watering, hauling, foraging;
        CreatureSpeciesDefinition thornling;

        [SetUp]
        public void SetUp()
        {
            seed = Definition<ItemDefinition>("Grain Seed", "grain-seed");
            wood = Definition<ItemDefinition>("Wood", "wood");
            grain = Definition<FoodItemDefinition>("Grain", "grain");
            meat = Definition<FoodItemDefinition>("Meat", "meat");

            grainCrop = Definition<CropDefinition>("Grain", "grain-crop");
            grainCrop.Init(seed, hoursToGrow: 24f, grain, harvestAmount: 3, seedsReturned: 1);

            watering = Definition<JobDefinition>("Watering", "watering");
            watering.Init(WorkKind.Watering, "", new ItemAmount[0], null, 0, hoursPerShift: 24f);
            hauling = Definition<JobDefinition>("Scavenging", "scavenging");
            hauling.Init(WorkKind.Scavenging,"", new[] { new ItemAmount { item = wood, amount = 2 } }, null, 0, hoursPerShift: 24f);
            foraging = Definition<JobDefinition>("Foraging", "foraging");
            foraging.Init(WorkKind.Foraging, "", new ItemAmount[0], meat, 2, hoursPerShift: 24f);

            thornling = Definition<CreatureSpeciesDefinition>("Thornling", "thornling");
            SetSuitability(thornling, (watering, 2), (hauling, 1));

            // What gatherers can find: wood for haulers, and grain (common) or meat (fine) for foragers.
            wood.GatherTier = 1;
            grain.GatherTier = 1;
            meat.GatherTier = 3;

            registry = ScriptableObject.CreateInstance<ContentRegistry>();
            created.Add(registry);
            var so = new UnityEditor.SerializedObject(registry);
            Fill(so.FindProperty("foods"), grain, meat);
            Fill(so.FindProperty("items"), seed, wood);
            so.ApplyModifiedPropertiesWithoutUndo();

            rules = ScriptableObject.CreateInstance<BaseRules>();
            created.Add(rules);
            rules.startingPlots = 2;

            clock = new GameClock(1200f, day: 1, hour: 8f);
            home = new HomeBase(clock, rules, registry);
        }

        [TearDown]
        public void TearDown()
        {
            home.Dispose();
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        // --- Farming -----------------------------------------------------------------------

        [Test]
        public void Planting_NeedsASeed_AndConsumesIt()
        {
            Assert.IsFalse(home.TryPlant(0, grainCrop, out string message));
            StringAssert.Contains("Grain Seed", message);

            home.Stock.Add(seed, 1);
            Assert.IsTrue(home.TryPlant(0, grainCrop, out _));
            Assert.AreEqual(0, home.Stock.Count(seed));
            Assert.AreSame(grainCrop, home.Plots[0].Crop);
        }

        [Test]
        public void ACropGrowsWhileTheGroundIsDamp_ThenHarvests()
        {
            home.Stock.Add(seed, 1);
            home.TryPlant(0, grainCrop, out _);
            home.TryWater(0, out _);              // 60 water, draining 4 an hour

            clock.AdvanceHours(6f);               // damp throughout: full pace
            Assert.AreEqual(6f / grainCrop.HoursToGrow, home.Plots[0].Growth, 0.05f);
            Assert.IsFalse(home.Plots[0].IsReady);

            // Keep it topped up and it finishes; left dry it would crawl.
            for (int i = 0; i < 6 && !home.Plots[0].IsReady; i++)
            {
                home.TryWater(0, out _);
                clock.AdvanceHours(6f);
            }
            Assert.IsTrue(home.Plots[0].IsReady);

            Assert.IsTrue(home.TryHarvest(0, out string message));
            Assert.AreEqual(3, home.Stock.Count(grain));
            Assert.IsTrue(home.Plots[0].IsEmpty);
            StringAssert.Contains("Grain", message);
        }

        [Test]
        public void WateringYourselfCostsTwentyMinutes()
        {
            home.Stock.Add(seed, 1);
            home.TryPlant(0, grainCrop, out _);
            float before = clock.TotalHours;

            home.TryWater(0, out _);

            Assert.AreEqual(20f / 60f, clock.TotalHours - before, 1e-3f);
            // Slightly less than a full can's worth, since it drains during those 20 minutes.
            Assert.AreEqual(rules.waterPerWatering, home.Plots[0].Water, 2f);
        }

        [Test]
        public void DryGroundSlowsGrowthToACrawl_AndThenStopsIt()
        {
            var plot = new FarmPlot();
            plot.Plant(grainCrop);

            plot.AddWater(100f);
            Assert.AreEqual(1f, plot.CurrentGrowthSpeed(rules), "damp: full pace");

            plot.AddWater(-70f);                  // 30 left: on the threshold
            Assert.AreEqual(rules.dryingGrowthSpeed, plot.CurrentGrowthSpeed(rules), "drying out: half pace");

            plot.AddWater(-25f);                  // 5 left
            Assert.AreEqual(rules.parchedGrowthSpeed, plot.CurrentGrowthSpeed(rules), "parched: a crawl");

            plot.AddWater(-5f);                   // bone dry
            Assert.AreEqual(0f, plot.CurrentGrowthSpeed(rules));

            float growth = plot.Growth;
            plot.PassTime(10f, rules);
            Assert.AreEqual(growth, plot.Growth, "nothing grows on dry ground");
        }

        [Test]
        public void AWateringCrewKeepsThePlotsDamp_WithoutThePlayerLiftingAFinger()
        {
            home.Stock.Add(seed, 2);
            home.TryPlant(0, grainCrop, out _);
            home.TryPlant(1, grainCrop, out _);
            // One plot a shift, but three times the pace of a 24-hour shift, as in the game data.
            watering.Init(WorkKind.Watering, "", new ItemAmount[0], null, 0, hoursPerShift: 8f);
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, watering, out _);
            FillTray(3);
            float clockBefore = clock.TotalHours;

            clock.AdvanceHours(24f);

            // A whole day's growth without the player touching a watering can.
            Assert.Greater(home.Plots[0].Growth, 0.25f, "the crew kept it watered");
            Assert.Greater(home.Plots[1].Growth, 0.25f);
            Assert.AreEqual(24f, clock.TotalHours - clockBefore, 0.01f, "and it cost the player no time at all");
        }

        [Test]
        public void Harvesting_SavesSeed_SoTheFarmKeepsItself()
        {
            home.Stock.Add(seed, 1);
            home.TryPlant(0, grainCrop, out _);
            for (int i = 0; i < 8 && !home.Plots[0].IsReady; i++)
            {
                home.TryWater(0, out _);
                clock.AdvanceHours(6f);
            }

            Assert.AreEqual(0, home.Stock.Count(seed), "the seed went into the ground");
            home.TryHarvest(0, out string message);

            Assert.AreEqual(1, home.Stock.Count(seed), "and one comes back out");
            StringAssert.Contains("saved", message);
        }

        // --- Gardening ---------------------------------------------------------------------

        (BaseCreature gardener, JobDefinition job) Gardener(int rank)
        {
            var gardening = Definition<JobDefinition>("Gardening", "gardening");
            gardening.Init(WorkKind.Gardening, "", new ItemAmount[0], null, 0, hoursPerShift: 12f);
            var species = Definition<CreatureSpeciesDefinition>("Sproutle", "sproutle");
            SetSuitability(species, (gardening, rank));

            var worker = home.AddCaptured(species, "Sprout");
            Assert.IsTrue(home.TryAssign(worker, gardening, out _));
            return (worker, gardening);
        }

        /// <summary>Lets a crop ripen in plot 0 without anyone touching it, as the ground stays soaked.</summary>
        void RipenPlot0()
        {
            home.Plots[0].Restore(grainCrop, 100f, 0.99f, home.Plots[0].AutoCrop);
            home.AdvanceFarm(1f);
        }

        [Test]
        public void AGardener_SowsTheChosenSeed_AsSoonAsItsPicked()
        {
            Gardener(rank: 1);
            home.Stock.Add(seed, 1);
            home.AdvanceFarm(1f);
            Assert.IsTrue(home.Plots[0].IsEmpty, "no seed chosen, so it leaves the plot alone");

            home.SetAutoCrop(0, grainCrop);

            Assert.AreSame(grainCrop, home.Plots[0].Crop, "sown on the spot");
            Assert.AreEqual(0, home.Stock.Count(seed), "from the stores");
        }

        [Test]
        public void AGardener_SowsEveryChosenPlot_WhileThereIsSeed()
        {
            Gardener(rank: 1);
            home.Stock.Add(seed, 1);
            home.SetAutoCrop(0, grainCrop);
            home.SetAutoCrop(1, grainCrop);
            Assert.IsTrue(home.Plots[1].IsEmpty, "only one seed to go round");

            home.Stock.Add(seed, 1);
            home.AdvanceFarm(0.1f);

            Assert.AreSame(grainCrop, home.Plots[1].Crop, "sown as soon as seed came in");
        }

        [Test]
        public void AGardener_HarvestsTheMomentACropIsReady_ThenResows()
        {
            Gardener(rank: 1);
            rules.gardeningSeedChance = new[] { 0f, 0f, 0f };
            home.Stock.Add(seed, 1);
            home.SetAutoCrop(0, grainCrop);
            home.Stock.Add(seed, 1); // one spare, for the resow

            RipenPlot0();

            Assert.AreEqual(3, home.Stock.Count(grain), "a level 1 gardener brings in the crop's usual amount");
            Assert.AreSame(grainCrop, home.Plots[0].Crop, "and the plot went straight back in");
            Assert.AreEqual(0f, home.Plots[0].Growth, 1e-3f, "freshly sown");
        }

        [Test]
        public void AGardener_HarvestsEveryReadyPlot_AtOnce()
        {
            Gardener(rank: 1);
            home.Plots[0].Restore(grainCrop, 100f, 1f);
            home.Plots[1].Restore(grainCrop, 100f, 1f);

            home.AdvanceFarm(0.1f);

            Assert.IsTrue(home.Plots[0].IsEmpty);
            Assert.IsTrue(home.Plots[1].IsEmpty);
            Assert.AreEqual(6, home.Stock.Count(grain));
        }

        [Test]
        public void AGardener_NeverLetsACropWait_AtNight_Hungry_OrWornOut()
        {
            var (gardener, _) = Gardener(rank: 1);
            gardener.Stamina = 0f;
            gardener.OnBreak = true;
            gardener.DaysUnfed = 3;
            clock.AdvanceHours(14f); // 22:00, long after the crew knock off
            Assert.IsFalse(home.IsWorkTime);

            home.Plots[0].Restore(grainCrop, 100f, 0.99f);
            clock.AdvanceHours(1f);

            Assert.IsTrue(home.Plots[0].IsEmpty, "brought in anyway");
            Assert.AreEqual(3, home.Stock.Count(grain));
        }

        [Test]
        public void GardenerYield_IsFixedByLevel_OnlyTheSeedIsLeftToChance()
        {
            Assert.AreEqual(3, HomeBase.GardenerYield(grainCrop, 1, rules));
            Assert.AreEqual(5, HomeBase.GardenerYield(grainCrop, 2, rules), "4.5 rounds up");
            Assert.AreEqual(6, HomeBase.GardenerYield(grainCrop, 3, rules));

            Assert.Less(HomeBase.GardenerSeedChance(1, rules), HomeBase.GardenerSeedChance(2, rules));
            Assert.Less(HomeBase.GardenerSeedChance(2, rules), HomeBase.GardenerSeedChance(3, rules));
        }

        [Test]
        public void AGardener_SavesSeed_AtItsLevelsOdds()
        {
            Gardener(rank: 3);
            Random.InitState(42);
            int saved = 0;
            const int harvests = 400;
            for (int i = 0; i < harvests; i++)
            {
                home.Plots[0].Restore(grainCrop, 100f, 1f);
                int before = home.Stock.Count(seed);
                home.AdvanceFarm(0.01f);
                Assert.IsTrue(home.Plots[0].IsEmpty, "every harvest happens, without fail");
                saved += home.Stock.Count(seed) - before;
            }

            Assert.AreEqual(HomeBase.GardenerSeedChance(3, rules), saved / (float)harvests, 0.06f);
        }

        [Test]
        public void AGardenerWithNothingToDo_IsIdle()
        {
            var (gardener, _) = Gardener(rank: 2);
            home.SetAutoCrop(0, grainCrop); // chosen, but no seed in stock

            home.AdvanceWork(1f);

            Assert.IsTrue(gardener.Idle);
            Assert.IsTrue(home.Plots[0].IsEmpty);
        }
        [Test]
        public void AHungryCrewWorksBadly_ButNotZero()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);
            rules.unfedWorkMultiplier = 0.5f;
            rules.workSpeedMultiplier = 1f;
            rules.staminaPerWorkHour = 0f;

            clock.AdvanceHours(24f); // nothing in the tray, so it works the day hungry

            Assert.AreEqual(1, worker.DaysUnfed);
            // A fed rank-1 hauler does half a shift a day; hungry, half of that again.
            Assert.AreEqual(0.25f, worker.ShiftProgress, 0.02f);
            Assert.AreEqual(0, home.Stock.Count(wood), "not enough for a delivery yet");
        }

        [Test]
        public void Foraging_AtHome_AlwaysTurnsUpSomething()
        {
            rules.forageFoods = new[] { grain };
            rules.forageItems = new[] { seed };
            rules.forageItemChance = 1f;
            float hour = clock.Hour;

            Assert.IsTrue(home.TryForage(out string message));

            Assert.AreEqual(1, home.Stock.Count(grain));
            Assert.AreEqual(1, home.Stock.Count(seed));
            Assert.AreEqual(hour + rules.forageHours, clock.Hour, 1e-3f, "foraging costs time");
            StringAssert.Contains("Grain", message);
        }

        [Test]
        public void TheDayReport_SaysWhyNothingHappened()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            home.TryAssign(worker, watering, out _);
            FillTray(2);

            clock.AdvanceHours(24f); // nothing is planted

            StringAssert.Contains("nothing planted", home.LastDayReport);
        }

        // --- Crew --------------------------------------------------------------------------

        [Test]
        public void Assignment_NeedsAptitudeAndAFreeSlot()
        {
            var worker = home.AddCaptured(thornling, "Thorny");

            Assert.IsFalse(home.TryAssign(worker, foraging, out string message), "no aptitude for foraging");
            StringAssert.Contains("aptitude", message);
            Assert.IsTrue(home.TryAssign(worker, watering, out _));

            rules.startingWorkerSlots = 1;
            var second = home.AddCaptured(thornling, "Prickle");
            Assert.IsFalse(home.TryAssign(second, watering, out message));
            StringAssert.Contains("room", message);
        }

        [Test]
        public void TheCrewWatersTheFarmDuringTheDay()
        {
            home.Stock.Add(seed, 2);
            home.TryPlant(0, grainCrop, out _);
            home.TryPlant(1, grainCrop, out _);
            home.Stock.Add(grain, 5); // upkeep
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, watering, out _);
            FillTray(2);
            rules.workSpeedMultiplier = 1f;
            rules.staminaPerWorkHour = 0f;

            // A 12-hour working day at suitability 2 is exactly one shift, so give it a day and
            // a bit: the shift lands well inside the span instead of on its last instant.
            clock.AdvanceHours(26f);

            Assert.AreEqual(1, worker.Contribution["plots watered"], "one shift waters one plot");
            Assert.IsTrue(home.Plots[0].Water > 0f ^ home.Plots[1].Water > 0f, "only one of the two got water");
            StringAssert.Contains("plot", worker.LastDelivery);
        }

        [Test]
        public void EachWateringShift_GoesToTheDriestPlot()
        {
            home.Stock.Add(seed, 2);
            home.TryPlant(0, grainCrop, out _);
            home.TryPlant(1, grainCrop, out _);
            home.Plots[0].AddWater(50f);
            home.Plots[1].AddWater(20f);
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, watering, out _);
            rules.staminaPerWorkHour = 0f;
            rules.waterDrainPerHour = 0f;

            // Suitability 2 at double speed finishes a 24-hour shift in 6 working hours: 7 is one shift.
            clock.SetTime(1, 14f);
            home.AdvanceWork(7f);

            Assert.AreEqual(50f, home.Plots[0].Water, 1e-3f, "the damper plot was left alone");
            Assert.AreEqual(80f, home.Plots[1].Water, 1e-3f, "the driest one got the can");
        }

        // --- Shop --------------------------------------------------------------------------

        [Test]
        public void TheShop_SellsForCoins_AndBuysBackAtAShare()
        {
            var crystal = Definition<ItemDefinition>("Capture Crystal", "capture-crystal");
            var crystals = new ShopEntry { goods = crystal, price = 30, forSale = true };
            var woodLine = new ShopEntry { goods = wood, price = 6, forSale = false };
            rules.sellPriceFraction = 0.5f;
            Assert.AreEqual(rules.startingCoins, home.Coins, "a fresh base starts with the purse");

            Assert.IsTrue(home.TryBuy(crystals, 2, out _));
            Assert.AreEqual(2, home.Stock.Count(crystal));
            Assert.AreEqual(rules.startingCoins - 60, home.Coins);

            Assert.IsFalse(home.TryBuy(woodLine, 1, out _), "the shop only buys wood, it doesn't stock it");
            Assert.IsFalse(home.TryBuy(crystals, 100, out string message), "can't afford it");
            StringAssert.Contains("Not enough coins", message);

            home.Stock.Add(wood, 4);
            Assert.IsTrue(home.TrySell(woodLine, 4, out _));
            Assert.AreEqual(0, home.Stock.Count(wood));
            Assert.AreEqual(rules.startingCoins - 60 + 12, home.Coins, "half of 6, four times");
            Assert.IsFalse(home.TrySell(woodLine, 1, out _), "nothing left to sell");
        }

        // --- Release, essence and rank -----------------------------------------------------

        [Test]
        public void ReleasingACreature_LeavesEssenceOfItsKindAndRank()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Rank = 3;

            Assert.IsTrue(home.TryRelease(worker, out _));

            Assert.AreEqual(0, home.Crew.Count);
            Assert.AreEqual(1, home.Essences.Count);
            Assert.AreSame(thornling, home.Essences[0].Species);
            Assert.AreEqual(3, home.Essences[0].Tier, "tier is the rank it had reached");
            Assert.AreEqual(rules.essencePerRelease, home.Essences[0].Count);
        }

        [Test]
        public void Essence_FillsMoreForHigherTiers_SameElement_AndSameKind()
        {
            var fire = Definition<ElementDefinition>("Fire", "fire");
            var water = Definition<ElementDefinition>("Water", "water");
            var emberling = Species("Emberling", fire);
            var cinderpup = Species("Cinderpup", fire);
            var puddlet = Species("Puddlet", water);
            var target = home.AddCaptured(emberling, "Target");
            rules.essencePointsPerTier = 10f;

            float Points(CreatureSpeciesDefinition from, int tier) => home.EssencePointsFor(target, new EssenceStack(from, tier, 1));

            Assert.AreEqual(10f, Points(puddlet, 1), 1e-3f, "another element: plain");
            Assert.AreEqual(20f, Points(puddlet, 2), 1e-3f, "tier 2 fills twice as much");
            Assert.AreEqual(13f, Points(cinderpup, 1), 1e-3f, "same element: x1.3");
            Assert.AreEqual(26f, Points(emberling, 1), 1e-3f, "same kind: x2 on top of x1.3");
        }

        [Test]
        public void AFullRankBar_RanksTheCreatureUp_AndItWorksFaster()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            for (int i = 0; i < 3; i++)
                home.TryRelease(home.AddCaptured(thornling, "Spare"), out _);
            rules.essencePointsPerTier = 25f;
            rules.rankPointsBase = 100f;
            float before = home.RankWorkMultiplier(worker);

            // Same kind (no element set): 50 points each, 100 to reach rank 2.
            var essence = home.Essences[0];
            Assert.IsTrue(home.TryFeedEssence(worker, essence, out _));
            Assert.AreEqual(1, worker.Rank);
            Assert.AreEqual(50f, worker.RankPoints, 1e-3f);

            Assert.IsTrue(home.TryFeedEssence(worker, essence, out string message));
            Assert.AreEqual(2, worker.Rank);
            Assert.AreEqual(0f, worker.RankPoints, 1e-3f);
            StringAssert.Contains("rank 2", message);
            Assert.Greater(home.RankWorkMultiplier(worker), before);
            Assert.Greater(home.RankEndurance(worker), 1f);

            Assert.IsTrue(home.TryFeedEssence(worker, essence, out _));
            Assert.AreEqual(0, home.Essences.Count, "all three were used up");
            Assert.IsFalse(home.TryFeedEssence(worker, essence, out _));
        }

        CreatureSpeciesDefinition Species(string name, ElementDefinition element)
        {
            var species = Definition<CreatureSpeciesDefinition>(name, name.ToLowerInvariant());
            var so = new UnityEditor.SerializedObject(species);
            so.FindProperty("affinity").objectReferenceValue = element;
            so.ApplyModifiedPropertiesWithoutUndo();
            return species;
        }

        [Test]
        public void ShiftProgress_FillsUpBeforeAnythingIsDelivered()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);
            FillTray(2);

            rules.workSpeedMultiplier = 1f; // isolate the shift maths from the global speed-up
            rules.staminaPerWorkHour = 0f;

            clock.AdvanceHours(24f); // suitability 1: a 12-hour working day is half a shift

            Assert.AreEqual(0.5f, worker.ShiftProgress, 0.01f);
            Assert.AreEqual(0, home.Stock.Count(wood), "nothing handed over mid-shift");

            clock.AdvanceHours(24f); // completes the shift

            // A skill-1 hauler makes one find of 1-2; wood is the only thing it can reach here.
            Assert.That(home.Stock.Count(wood), Is.InRange(1, 2));
            Assert.AreEqual(home.Stock.Count(wood), worker.Contribution["Wood"]);
        }

        [Test]
        public void ABetterWorkerFinishesShiftsFaster()
        {
            // A species that's a natural at hauling, against the Thornling's middling rank 1.
            var packbeast = Definition<CreatureSpeciesDefinition>("Packbeast", "packbeast");
            SetSuitability(packbeast, (hauling, 3));

            var able = home.AddCaptured(packbeast, "Able");
            able.Taming = BaseCreature.MaxTaming;
            home.TryAssign(able, hauling, out _);
            var poor = home.AddCaptured(thornling, "Poor");
            poor.Taming = BaseCreature.MaxTaming;
            home.TryAssign(poor, hauling, out _);
            FillTray(4);
            rules.staminaPerWorkHour = 0f;
            var shifts = new Dictionary<BaseCreature, int> { [able] = 0, [poor] = 0 };
            home.Delivered += worker => shifts[worker]++;

            // A day and a bit (14 working hours), so neither of them lands exactly on a shift
            // boundary and the comparison is about aptitude rather than rounding.
            clock.AdvanceHours(26f);

            // At double speed rank 3 gets through three and a half shifts, rank 1 barely one.
            Assert.AreEqual(3, shifts[able], "rank 3: three shifts");
            Assert.AreEqual(1, shifts[poor], "rank 1: one shift");
        }

        // --- Gathering by skill ------------------------------------------------------------

        BaseCreature Gatherer(JobDefinition job, int skill)
        {
            var species = Definition<CreatureSpeciesDefinition>($"Gatherer{skill}", $"gatherer-{skill}-{job.name}");
            SetSuitability(species, (job, skill));
            var worker = home.AddCaptured(species, $"Skill {skill}");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, job, out _);
            return worker;
        }

        /// <summary>Everything a worker brings in over some days, by what it was.</summary>
        Dictionary<string, int> WorkFor(BaseCreature worker, int days)
        {
            rules.staminaPerWorkHour = 0f;
            rules.stressPerWorkHour = 0f;
            for (int day = 0; day < days; day++)
            {
                FillTray(1);
                clock.AdvanceHours(24f);
            }
            return worker.Contribution.ToDictionary(entry => entry.Key, entry => entry.Value);
        }

        [Test]
        public void ANoviceForager_OnlyBringsCommonFood()
        {
            home.GatherRandom = new System.Random(1);
            var worker = Gatherer(foraging, 1);

            var brought = WorkFor(worker, 10);

            Assert.IsTrue(brought.ContainsKey("Grain"), "it brings the common food");
            Assert.IsFalse(brought.ContainsKey("Meat"), "the fine food is beyond it");
        }

        [Test]
        public void AMasterForager_BringsFineFood_AndMoreOfIt()
        {
            home.GatherRandom = new System.Random(2);
            var novice = Gatherer(foraging, 1);
            var master = Gatherer(foraging, 3);

            WorkFor(novice, 6);
            int noviceTotal = novice.Contribution.Values.Sum();
            int masterTotal = master.Contribution.Values.Sum();

            Assert.IsTrue(master.Contribution.ContainsKey("Meat"), "the fine food is within its reach");
            Assert.Greater(masterTotal, noviceTotal * 3, "more finds per shift, more in each, and faster shifts");
        }

        [Test]
        public void AScavenger_BringsItems_NeverFood_WhenNoChestHoldsFood()
        {
            home.GatherRandom = new System.Random(3);
            var worker = Gatherer(hauling, 3);

            var brought = WorkFor(worker, 4);

            Assert.IsTrue(brought.ContainsKey("Wood"));
            Assert.IsFalse(brought.ContainsKey("Grain") || brought.ContainsKey("Meat"), "food is the forager's job");
            Assert.IsFalse(brought.ContainsKey("Grain Seed"), "a tier-0 item is never hauled");
        }

        [Test]
        public void GatherPools_SplitFoodFromItems()
        {
            CollectionAssert.AreEquivalent(new[] { "Grain", "Meat" }, home.GatherPool(WorkKind.Foraging).Select(p => p.goods.name));
            CollectionAssert.AreEquivalent(new[] { "Grain Seed", "Wood" }, home.GatherPool(WorkKind.Scavenging).Select(p => p.goods.name));
        }

        // --- Lumbering, mining, scavenging -----------------------------------------------------

        [TestCase(WorkKind.Lumbering, TestName = "Lumbering: each shift brings back wood")]
        [TestCase(WorkKind.Mining, TestName = "Mining: each shift brings back stone")]
        public void LumberjacksAndMiners_BringBackTheirJobsProduct(WorkKind kind)
        {
            var stone = Definition<ItemDefinition>("Stone", "stone");
            var product = kind == WorkKind.Lumbering ? wood : stone;
            var job = Definition<JobDefinition>(kind.ToString(), kind.ToString().ToLowerInvariant());
            job.Init(kind, "", new ItemAmount[0], null, 0, hoursPerShift: 24f);
            job.SetProduct(product);
            home.GatherRandom = new System.Random(4);
            var worker = Gatherer(job, 2);

            var brought = WorkFor(worker, 3);

            CollectionAssert.AreEquivalent(new[] { product.DisplayName }, brought.Keys, "only its product, nothing else");
            Assert.Greater(home.Stock.Count(product), 0);
        }

        [Test]
        public void AScavenger_FindsWhatTheWorldsChestsHold()
        {
            var potion = Definition<ItemDefinition>("Potion", "potion"); // gather tier 0: only chests have it
            var map = Definition<Overworld.WorldMapDefinition>("Meadow", "meadow");
            map.Init(new Vector2(10f, 6f), new List<Overworld.MapExit>(), new List<World.WildSpawn>(), Vector2Int.zero,
                new List<Overworld.ChestLoot> { new() { goods = potion, min = 1, max = 1, weight = 1f } }, Vector2Int.one, Vector2Int.one, 0f);
            var so = new UnityEditor.SerializedObject(registry);
            Fill(so.FindProperty("maps"), map);
            so.ApplyModifiedPropertiesWithoutUndo();

            var pool = home.GatherPool(WorkKind.Scavenging);

            Assert.AreEqual(1, pool.Single(p => p.goods == potion).tier, "a chest-only find counts as common");
        }

        // --- Companion -------------------------------------------------------------------------

        [Test]
        public void TakingACompanion_TakesItOffItsJob_AndItCantBeGivenOneWhileAway()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            home.TryAssign(worker, watering, out _);

            Assert.IsTrue(home.TrySetCompanion(worker, out string message));

            Assert.AreSame(worker, home.Companion);
            Assert.IsNull(worker.Job);
            StringAssert.Contains("Watering", message, "says which job it left");
            Assert.IsFalse(home.TryAssign(worker, watering, out _), "a companion doesn't work at the base");

            Assert.IsTrue(home.TrySetCompanion(null, out _));
            Assert.IsNull(home.Companion);
            Assert.IsTrue(home.TryAssign(worker, watering, out _), "back at the base it can work again");
        }

        [Test]
        public void ReleasingTheCompanion_LeavesNoCompanion()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            home.TrySetCompanion(worker, out _);

            home.TryRelease(worker, out _);

            Assert.IsNull(home.Companion);
        }

        [Test]
        public void OnlyACrewMember_CanBeTheCompanion()
        {
            var stranger = new BaseCreature("Stranger", thornling);

            Assert.IsFalse(home.TrySetCompanion(stranger, out _));
            Assert.IsNull(home.Companion);
        }

        [Test]
        public void TheCrewOnlyWorkDuringTheDay()
        {
            rules.workStartHour = 7f;
            rules.workEndHour = 19f;
            home.Stock.Add(seed, 1);
            home.TryPlant(0, grainCrop, out _);
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, watering, out _);

            // AdvanceWork measures the span ending at the current time: 20:00 → 04:00 is all night.
            clock.SetTime(2, 4f);
            home.AdvanceWork(8f);
            Assert.AreEqual(0f, worker.ShiftProgress, "asleep all night");

            // 06:00 to 10:00 spans dawn: only the hours from 07:00 count.
            clock.SetTime(2, 10f);
            home.AdvanceWork(4f);
            float expected = 3f * 2f * rules.workSpeedMultiplier / 24f;
            Assert.AreEqual(expected, worker.ShiftProgress, 0.01f, "3 working hours of the 4");
        }

        [Test]
        public void WorkingHours_AreCountedAcrossNights()
        {
            rules.workStartHour = 7f;
            rules.workEndHour = 19f;

            Assert.AreEqual(12f, home.WorkingHoursIn(0f, 24f), 1e-3f, "one full working day");
            Assert.AreEqual(0f, home.WorkingHoursIn(19f, 24f), 1e-3f, "an evening");
            Assert.AreEqual(2f, home.WorkingHoursIn(17f, 21f), 1e-3f, "clipped at knocking-off time");
            Assert.AreEqual(24f, home.WorkingHoursIn(0f, 48f), 1e-3f, "two days");
        }

        [Test]
        public void Crafting_TurnsCrystalsIntoCaptureBalls()
        {
            var crystal = Definition<ItemDefinition>("Capture Crystal", "capture-crystal");
            var ball = Definition<ItemDefinition>("Capture Ball", "capture-ball");
            var recipe = Definition<CraftingRecipeDefinition>("Capture Ball", "craft-capture-ball");
            recipe.Init(
                new[] { new ItemAmount { item = crystal, amount = 2 } },
                new ItemAmount { item = ball, amount = 1 },
                hours: 1f);

            Assert.IsFalse(home.TryCraft(recipe, out string message));
            StringAssert.Contains("Not enough", message);

            home.Stock.Add(crystal, 3);
            Assert.IsTrue(home.TryCraft(recipe, out _));

            Assert.AreEqual(1, home.Stock.Count(ball));
            Assert.AreEqual(1, home.Stock.Count(crystal), "two crystals went into it");
        }

        [Test]
        public void CapturingSpendsABall_OfTheKindThrown()
        {
            var plain = Ball("Capture Ball", "capture-ball", 1f);
            var ultra = Ball("Capture Ball Ultra", "capture-ball-ultra", 2.5f);
            rules.captureBalls = new[] { plain, ultra };

            Assert.IsFalse(home.TryUseCaptureBall(plain), "none to throw");

            home.Stock.Add(plain, 2);
            home.Stock.Add(ultra, 1);
            Assert.AreEqual(3, home.CaptureBalls, "every kind counts towards the total");

            Assert.IsTrue(home.TryUseCaptureBall(ultra));
            Assert.AreEqual(0, home.CaptureBallCount(ultra), "the ultra went, not a plain one");
            Assert.AreEqual(2, home.CaptureBallCount(plain));
        }

        [Test]
        public void WorkingSpendsStamina_AndAWornOutWorkerTakesABreather()
        {
            rules.staminaPerWorkHour = 20f;   // empty in 5 working hours
            rules.staminaPerBreakHour = 25f;
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);

            clock.SetTime(1, 13f);
            home.AdvanceWork(6f);             // 07:00-13:00, six working hours

            Assert.AreEqual(0f, worker.Stamina, "worked itself flat");
            Assert.IsTrue(worker.OnBreak);
            Assert.Greater(worker.Stress, 0f);

            float progress = worker.ShiftProgress;
            clock.SetTime(1, 16f);
            home.AdvanceWork(3f);             // three hours of breather

            Assert.AreEqual(progress, worker.ShiftProgress, "no work done while resting");
            Assert.IsFalse(worker.OnBreak, "back on its feet");
            Assert.GreaterOrEqual(worker.Stamina, rules.backToWorkStamina);
        }

        [Test]
        public void ANightsSleepPutsStaminaAndStressRight()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Stamina = 5f;
            worker.Stress = 90f;
            worker.OnBreak = true;
            FillTray(1);

            clock.AdvanceHours(24f);

            Assert.AreEqual(BaseCreature.MaxTaming, worker.Stamina);
            Assert.AreEqual(0f, worker.Stress);
            Assert.IsFalse(worker.OnBreak);
        }

        [Test]
        public void AStaminaMeal_IsEatenWhenAWorkerStopsForABreather()
        {
            var hearty = Food("Hearty Stew", stamina: 40f, stressRelief: 25f, speedBoost: 1f, boostHours: 0f);
            RegisterFoods(hearty);
            home.Stock.Add(hearty, 1);
            home.TryFillTray(hearty, out _);

            rules.staminaPerWorkHour = 20f;
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);

            clock.SetTime(1, 13f);
            home.AdvanceWork(6f); // works itself flat, then eats

            Assert.AreEqual(40f, worker.Stamina, 1f, "the stew went in when it stopped");
            Assert.AreEqual(0f, home.MealsInTray, "and came out of the tray");
        }

        [Test]
        public void ABoostingMeal_HasTheWorkerGoingFaster()
        {
            var brew = Food("Strong Brew", stamina: 0f, stressRelief: 0f, speedBoost: 1.5f, boostHours: 6f);
            RegisterFoods(brew);
            home.Stock.Add(brew, 1);
            home.TryFillTray(brew, out _);
            var worker = home.AddCaptured(thornling, "Thorny");

            clock.SetTime(1, 23f);
            clock.AdvanceHours(2f);  // crosses midnight: it eats at the start of the new day

            Assert.AreEqual(1.5f, worker.SpeedBoost, "the brew has it working faster");

            clock.AdvanceHours(8f);  // the 6-hour boost runs out
            Assert.AreEqual(1f, worker.SpeedBoost);
        }

        [Test]
        public void TheWorkSpeedMultiplierScalesEverything()
        {
            rules.workSpeedMultiplier = 2f;
            rules.staminaPerWorkHour = 0f;
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);   // suitability 1

            clock.SetTime(1, 13f);
            home.AdvanceWork(6f);

            // Six working hours at double speed is half a 24-hour shift.
            Assert.AreEqual(0.5f, worker.ShiftProgress, 0.01f);
        }

        [Test]
        public void AWorkerWithNothingToDo_ReportsItselfIdle()
        {
            home.Stock.Add(grain, 5);
            var worker = home.AddCaptured(thornling, "Thorny");
            home.TryAssign(worker, watering, out _); // nothing planted

            clock.AdvanceHours(6f);

            Assert.IsTrue(worker.Idle);
            Assert.AreEqual(0f, worker.ShiftProgress);
        }

        [Test]
        public void AnUnfedCrewLosesTaming()
        {
            var worker = home.AddCaptured(thornling, "Thorny");
            home.TryAssign(worker, hauling, out _);
            float taming = worker.Taming;

            clock.AdvanceHours(24f); // nothing in the tray to eat

            Assert.Less(worker.Taming, taming);
            Assert.AreEqual(1, worker.DaysUnfed);
        }

        [Test]
        public void TheCrewEatFromTheTray_NotTheStores()
        {
            home.Stock.Add(grain, 5);
            Assert.IsTrue(home.TryFillTray(grain, out _));
            var worker = home.AddCaptured(thornling, "Thorny");
            float taming = worker.Taming;

            clock.AdvanceHours(24f);

            Assert.Greater(worker.Taming, taming, "it ate from the tray");
            Assert.AreEqual(0, home.MealsInTray, "the tray is empty now");
            Assert.AreEqual(4, home.Stock.Count(grain), "the stores are untouched");
        }

        [Test]
        public void AnEmptyTrayMeansAHungryCrew_EvenWithFullStores()
        {
            home.Stock.Add(grain, 10);
            var worker = home.AddCaptured(thornling, "Thorny");

            clock.AdvanceHours(24f);

            Assert.AreEqual(1, worker.DaysUnfed);
            Assert.AreEqual(10, home.Stock.Count(grain), "the crew can't reach the stores");
            Assert.IsFalse(home.HasFoodForCrew);
        }

        [Test]
        public void TheTrayCanBeEmptiedBackIntoTheStores()
        {
            home.Stock.Add(grain, 2);
            home.TryFillTray(grain, out _);
            home.TryFillTray(grain, out _);
            Assert.AreEqual(2, home.MealsInTray);

            Assert.AreEqual(2, home.EmptyTray());
            Assert.AreEqual(2, home.Stock.Count(grain));
            Assert.AreEqual(0, home.MealsInTray);
        }

        // --- Building ----------------------------------------------------------------------

        [Test]
        public void Building_CostsMaterials_AndOpensUpSlotsAndPlots()
        {
            var hut = Definition<BuildingDefinition>("Creature Hut", "hut");
            hut.Init("", new[] { new ItemAmount { item = wood, amount = 5 } }, workerSlots: 2, farmPlots: 1, plotsWateredDaily: 0);

            Assert.IsFalse(home.TryBuild(hut, out string message));
            StringAssert.Contains("Not enough", message);

            home.Stock.Add(wood, 5);
            int slots = home.WorkerSlots;
            Assert.IsTrue(home.TryBuild(hut, out _));

            Assert.AreEqual(slots + 2, home.WorkerSlots);
            Assert.AreEqual(3, home.Plots.Count);
            Assert.AreEqual(0, home.Stock.Count(wood));
            Assert.IsFalse(home.TryBuild(hut, out _), "already built");
        }

        [Test]
        public void BaseUpgrades_UnlockOnePerTrainerLevel_AndCostMaterials()
        {
            rules.upgradeCost = new[] { new ItemAmount { item = wood, amount = 5 } };
            home.Stock.Add(wood, 20);

            Assert.AreEqual(0, home.UpgradesAvailable(playerLevel: 1));
            Assert.IsFalse(home.TryBuildUpgrade(1, out _), "nothing unlocked at level 1");

            Assert.AreEqual(2, home.UpgradesAvailable(playerLevel: 3));
            Assert.IsTrue(home.TryBuildUpgrade(3, out _));
            Assert.IsTrue(home.TryBuildUpgrade(3, out _));
            Assert.IsFalse(home.TryBuildUpgrade(3, out _), "both level-ups spent");

            Assert.AreEqual(2, home.Upgrades);
            Assert.AreEqual(10, home.Stock.Count(wood));
            Assert.AreEqual(1.1f, home.UpgradeMultiplier, 1e-4f, "5% each");
        }

        [Test]
        public void TheTrainingStation_UpgradesOncePerBaseLevel_ForRisingCosts()
        {
            var stone = Definition<ItemDefinition>("Stone", "stone");
            rules.upgradeCost = new ItemAmount[0];
            rules.trainingStationBonus = 0.1f;
            rules.trainingStationCosts = new[]
            {
                new UpgradeCost { cost = new[] { new ItemAmount { item = wood, amount = 2 } } },
                new UpgradeCost { cost = new[] { new ItemAmount { item = stone, amount = 3 } } },
            };
            home.Stock.Add(wood, 50);
            home.Stock.Add(stone, 50);
            float hour = clock.TotalHours;

            Assert.AreEqual(1, home.TrainingStationLevel);
            Assert.IsTrue(home.TryUpgradeTrainingStation(out _), "a level 1 base allows one");
            Assert.AreEqual(48, home.Stock.Count(wood));
            Assert.Greater(clock.TotalHours, hour, "upgrading takes time");
            Assert.IsFalse(home.TryUpgradeTrainingStation(out _), "the second needs base level 2");
            Assert.IsTrue(home.TrainingStationAtCap);

            home.TryBuildUpgrade(playerLevel: 2, out _);
            Assert.IsTrue(home.TryUpgradeTrainingStation(out _));
            Assert.AreEqual(47, home.Stock.Count(stone), "the second step costs its own, pricier materials");
            Assert.AreEqual(3, home.TrainingStationLevel);
            Assert.AreEqual(1.2f, home.TrainingStationMultiplier, 1e-4f, "10% each");

            // Past the last listed step the last cost keeps growing: twice, then three times.
            home.TryBuildUpgrade(playerLevel: 3, out _);
            Assert.AreEqual(6, home.TrainingStationUpgradeCost()[0].amount);
            home.TryBuildUpgrade(playerLevel: 4, out _);
            Assert.IsTrue(home.TryUpgradeTrainingStation(out _));
            Assert.AreEqual(9, home.TrainingStationUpgradeCost()[0].amount);
        }

        [Test]
        public void TheTrainingStation_SurvivesASave()
        {
            rules.trainingStationCosts = new[] { new UpgradeCost { cost = new ItemAmount[0] } };
            Assert.IsTrue(home.TryUpgradeTrainingStation(out _));

            var creature = CreatureState.Create(null, "Pip");
            string json = SaveService.ToJson(SaveService.Capture(clock, creature, new PlayerProgress(), home));
            var loaded = new HomeBase(new GameClock(1200f), rules, registry);
            SaveService.Restore(SaveService.FromJson(json), new GameClock(1200f), CreatureState.Create(null, "Pip"), new PlayerProgress(), loaded, registry);

            Assert.AreEqual(2, loaded.TrainingStationLevel);
        }

        [Test]
        public void TheCompanion_SurvivesASave()
        {
            home.AddCaptured(thornling, "Stays");
            var companion = home.AddCaptured(thornling, "Comes");
            home.TrySetCompanion(companion, out _);

            string json = SaveService.ToJson(SaveService.Capture(clock, CreatureState.Create(null, "Pip"), new PlayerProgress(), home));
            var loaded = new HomeBase(new GameClock(1200f), rules, registry);
            SaveService.Restore(SaveService.FromJson(json), new GameClock(1200f), CreatureState.Create(null, "Pip"), new PlayerProgress(), loaded, registry);

            Assert.IsNotNull(loaded.Companion);
            Assert.AreEqual("Comes", loaded.Companion.Name);
            Assert.AreSame(loaded.Crew[1], loaded.Companion, "it's one of the loaded crew, not a copy");
            loaded.Dispose();
        }

        [Test]
        public void AnOldSavesHaulers_CarryOnAsScavengers()
        {
            var so = new UnityEditor.SerializedObject(registry);
            Fill(so.FindProperty("jobs"), watering, hauling, foraging); // "hauling" is the Scavenging job here
            so.ApplyModifiedPropertiesWithoutUndo();
            var old = SaveService.FromJson("{\"version\":7,\"day\":2,\"creature\":{\"name\":\"Pip\"}," +
                                           "\"home\":{\"crew\":[{\"name\":\"Old hand\",\"jobId\":\"hauling\",\"taming\":50}]}}");

            SaveService.Restore(old, new GameClock(1200f), CreatureState.Create(null, "Pip"), new PlayerProgress(), home, registry);

            Assert.AreSame(hauling, home.Crew[0].Job);
            Assert.AreEqual(WorkKind.Scavenging, home.Crew[0].Job.Kind);
        }

        [Test]
        public void TheTrainingStation_WontUpgrade_WithoutTheMaterials()
        {
            rules.trainingStationCosts = new[] { new UpgradeCost { cost = new[] { new ItemAmount { item = wood, amount = 4 } } } };
            home.Stock.Add(wood, 3);

            Assert.IsFalse(home.TryUpgradeTrainingStation(out string message));
            StringAssert.Contains("4 Wood (have 3)", message);
            Assert.AreEqual(3, home.Stock.Count(wood), "nothing spent");
            Assert.AreEqual(1, home.TrainingStationLevel);
        }

        [Test]
        public void BaseUpgrades_MakeRoomForMoreHuts()
        {
            var hut = Definition<BuildingDefinition>("Creature Hut", "hut");
            hut.Init("", new ItemAmount[0], workerSlots: 2, farmPlots: 1, plotsWateredDaily: 0, repeatsWithUpgrades: true);

            Assert.IsTrue(home.TryBuild(hut, out _));
            Assert.IsFalse(home.TryBuild(hut, out string message), "one until the base is upgraded");
            StringAssert.Contains("Upgrade", message);

            home.TryBuildUpgrade(playerLevel: 2, out _);
            Assert.IsTrue(home.TryBuild(hut, out _));
            Assert.AreEqual(2, home.CountBuilt(hut));
            Assert.AreEqual(rules.startingWorkerSlots + 4, home.WorkerSlots);
            Assert.AreEqual(4, home.Plots.Count);
        }

        [Test]
        public void BaseUpgrades_SpeedUpTheCrew()
        {
            // Upgraded first: building takes hours, which would otherwise count as work.
            home.TryBuildUpgrade(playerLevel: 3, out _);
            home.TryBuildUpgrade(playerLevel: 3, out _);
            var worker = home.AddCaptured(thornling, "Thorny");
            worker.Taming = BaseCreature.MaxTaming;
            home.TryAssign(worker, hauling, out _);
            rules.workSpeedMultiplier = 1f;
            rules.staminaPerWorkHour = 0f;

            clock.SetTime(1, 13f);
            home.AdvanceWork(6f);

            Assert.AreEqual(6f / 24f * 1.1f, worker.ShiftProgress, 1e-3f);
        }

        [Test]
        public void AWellWatersAPlotByItself()
        {
            var well = Definition<BuildingDefinition>("Well", "well");
            well.Init("", new ItemAmount[0], 0, 0, plotsWateredDaily: 1);
            home.Stock.Add(seed, 1);
            home.TryPlant(0, grainCrop, out _);
            home.TryBuild(well, out _);

            clock.AdvanceHours(24f);

            Assert.Greater(home.Plots[0].Growth, 0f, "the well kept it going by itself");
        }

        // --- Capturing ---------------------------------------------------------------------

        [Test]
        public void CaptureChance_IsZeroUntilWeakened_ThenRises()
        {
            Assert.AreEqual(0f, CaptureCalculator.Chance(1f, 1f, rules), "fresh and untouched");
            Assert.AreEqual(0f, CaptureCalculator.Chance(rules.captureHpThreshold + 0.01f, 1f, rules));

            float atThreshold = CaptureCalculator.Chance(rules.captureHpThreshold, 1f, rules);
            float nearlyDown = CaptureCalculator.Chance(0.01f, 1f, rules);

            Assert.AreEqual(rules.captureBaseChance, atThreshold, 1e-3f);
            Assert.Greater(nearlyDown, atThreshold);
            Assert.LessOrEqual(nearlyDown, 1f);
        }

        [Test]
        public void AnExhaustedCreatureCanBeCaught_EvenWithoutAScratch()
        {
            // Full HP, but it has spent everything swinging at us.
            float spent = CaptureCalculator.Chance(1f, 0f, rules);
            Assert.Greater(spent, 0f, "running it out of stamina is a way in");

            // Still nothing while it has stamina in the tank and no injuries.
            Assert.AreEqual(0f, CaptureCalculator.Chance(1f, rules.captureStaminaThreshold + 0.01f, rules));
            Assert.AreEqual(rules.captureBaseChance, CaptureCalculator.Chance(1f, rules.captureStaminaThreshold, rules), 1e-3f,
                "right on the line it's worth a throw, barely");

            // Exhaustion is the slower road: a beating of the same depth is worth more.
            float beaten = CaptureCalculator.Chance(0f, 1f, rules);
            Assert.Greater(beaten, spent, "hurting it still works better than tiring it");
        }

        [Test]
        public void StubbornSpeciesAndBetterBalls_MoveTheOdds()
        {
            float plain = CaptureCalculator.Chance(0.1f, 1f, rules);
            float stubborn = CaptureCalculator.Chance(0.1f, 1f, rules, speciesRate: 0.5f);
            float withUltra = CaptureCalculator.Chance(0.1f, 1f, rules, speciesRate: 0.5f, ballMultiplier: 2.5f);

            Assert.Less(stubborn, plain, "a rare form doesn't come quietly");
            Assert.Greater(withUltra, stubborn, "a better ball makes up for it");
            Assert.LessOrEqual(withUltra, 1f, "never more than certain");
        }

        [Test]
        public void CapturedCreatures_ArriveWaryAndWorkAtHalfStrength()
        {
            var worker = home.AddCaptured(thornling, "Thorny");

            Assert.AreEqual(rules.startingTaming, worker.Taming);
            Assert.AreEqual(2, worker.SuitabilityFor(watering));
            Assert.Less(worker.OutputFor(watering), 2f, "wary creatures work badly");

            worker.Taming = BaseCreature.MaxTaming;
            Assert.AreEqual(2f, worker.OutputFor(watering), 1e-3f);
        }

        // --- Helpers -----------------------------------------------------------------------

        FoodItemDefinition Food(string name, float stamina, float stressRelief, float speedBoost, float boostHours)
        {
            var food = Definition<FoodItemDefinition>(name, name.ToLowerInvariant().Replace(" ", "-"));
            var so = new UnityEditor.SerializedObject(food);
            so.FindProperty("crewEffect.stamina").floatValue = stamina;
            so.FindProperty("crewEffect.stressRelief").floatValue = stressRelief;
            so.FindProperty("crewEffect.speedBoost").floatValue = speedBoost;
            so.FindProperty("crewEffect.boostHours").floatValue = boostHours;
            so.ApplyModifiedPropertiesWithoutUndo();
            return food;
        }

        /// <summary>The base only knows about foods the registry lists.</summary>
        void RegisterFoods(params FoodItemDefinition[] foods)
        {
            var so = new UnityEditor.SerializedObject(registry);
            Fill(so.FindProperty("foods"), foods);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Puts meals in the crew's tray, which is the only place they eat from.</summary>
        void FillTray(int meals)
        {
            home.Stock.Add(grain, meals);
            for (int i = 0; i < meals; i++)
                home.TryFillTray(grain, out _);
        }

        /// <summary>A capture ball of a given grade.</summary>
        CaptureBallDefinition Ball(string displayName, string id, float multiplier)
        {
            var ball = Definition<CaptureBallDefinition>(displayName, id);
            ball.Init(multiplier);
            return ball;
        }

        T Definition<T>(string displayName, string id) where T : GameDefinition
        {
            var definition = ScriptableObject.CreateInstance<T>();
            definition.name = displayName;
            created.Add(definition);
            var so = new UnityEditor.SerializedObject(definition);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        static void SetSuitability(CreatureSpeciesDefinition species, params (JobDefinition job, int rank)[] suitabilities)
        {
            var so = new UnityEditor.SerializedObject(species);
            var list = so.FindProperty("workSuitability");
            list.arraySize = suitabilities.Length;
            for (int i = 0; i < suitabilities.Length; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("job").objectReferenceValue = suitabilities[i].job;
                entry.FindPropertyRelative("rank").intValue = suitabilities[i].rank;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Fill(UnityEditor.SerializedProperty list, params Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
