using System.Collections.Generic;
using System.Linq;
using CreatureGame.Battle;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class CareSystemTests
    {
        readonly List<Object> created = new();
        CareRules rules;
        GameClock clock;
        CreatureState creature;
        CareSystem care;

        [SetUp]
        public void SetUp()
        {
            rules = Make<CareRules>();
            clock = new GameClock(1200f, day: 1, hour: 8f);
            creature = CreatureState.Create(null, "Pip");
            care = new CareSystem(creature, clock, rules);
        }

        [TearDown]
        public void TearDown()
        {
            care.Dispose();
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        // --- Feeding -----------------------------------------------------------------------

        [Test]
        public void Feed_AddsFullnessNutrientsAndBuff()
        {
            creature.Fullness = 20f;
            var meat = Food(fullness: 30f, Nutrient.Protein, 40f, StatId.Attack, buff: 3f, hours: 6f);

            Assert.IsTrue(care.Feed(meat).Success);

            Assert.AreEqual(50f, creature.Fullness, 0.5f); // minus a little drain while eating
            Assert.AreEqual(40f, creature.GetNutrient(Nutrient.Protein));
            Assert.AreEqual(3f, creature.BuffTotal(StatId.Attack));
            Assert.AreEqual(creature.Stats.Get(StatId.Attack) + 3f, creature.BuildEffectiveStats().Get(StatId.Attack));
        }

        [Test]
        public void Feed_IsRefusedWhenFull()
        {
            creature.Fullness = rules.fullThreshold;
            var meat = Food(30f, Nutrient.Protein, 40f);

            Assert.IsFalse(care.Feed(meat).Success);
            Assert.AreEqual(0f, creature.GetNutrient(Nutrient.Protein));
        }

        [Test]
        public void FoodBuff_WearsOffAfterItsDuration()
        {
            creature.Fullness = 0f;
            care.Feed(Food(10f, Nutrient.Protein, 10f, StatId.Attack, buff: 3f, hours: 2f));

            care.Wait(1f);
            Assert.AreEqual(3f, creature.BuffTotal(StatId.Attack));
            care.Wait(1.5f);
            Assert.AreEqual(0f, creature.BuffTotal(StatId.Attack));
        }

        // --- Training ----------------------------------------------------------------------

        [Test]
        public void Training_GainsMoreWithBankedNutrient_AndBurnsIt()
        {
            var drill = Drill(StatId.Attack, Nutrient.Protein);
            float start = creature.Stats.Get(StatId.Attack);

            care.Train(drill);
            float unfuelledGain = creature.Stats.Get(StatId.Attack) - start;

            creature.AddNutrient(Nutrient.Protein, 50f);
            float beforeFuelled = creature.Stats.Get(StatId.Attack);
            care.Train(drill);
            float fuelledGain = creature.Stats.Get(StatId.Attack) - beforeFuelled;

            Assert.AreEqual(1f, unfuelledGain, 1e-3f);
            Assert.AreEqual(4f, fuelledGain, 1e-3f);
            Assert.AreEqual(20f, creature.GetNutrient(Nutrient.Protein), 1e-3f);
        }

        [Test]
        public void FullFuel_NeedsTheWholeNutrientUseBanked()
        {
            var drill = Drill(StatId.Attack, Nutrient.Protein); // uses 30

            creature.AddNutrient(Nutrient.Protein, 29f);
            Assert.IsFalse(care.HasFullFuel(drill));

            creature.AddNutrient(Nutrient.Protein, 1f);
            Assert.IsTrue(care.HasFullFuel(drill));
        }

        [Test]
        public void FullFuel_IsAlwaysTrue_ForADrillThatBurnsNoNutrient()
        {
            Assert.IsTrue(care.HasFullFuel(Drill(StatId.Speed, Nutrient.None)));
        }

        [Test]
        public void FullFuel_MeansTheFullGain()
        {
            var drill = Drill(StatId.Attack, Nutrient.Protein);
            creature.Fatigue = 0f;
            creature.AddNutrient(Nutrient.Protein, 30f);
            Assert.IsTrue(care.HasFullFuel(drill));
            float before = creature.Stats.Get(StatId.Attack);

            care.Train(drill);

            Assert.AreEqual(drill.BaseGain + drill.ReserveBonusGain, creature.Stats.Get(StatId.Attack) - before, 1e-3f);
        }

        [Test]
        public void Training_MakesTheCreatureMoreDisciplined()
        {
            float discipline = creature.Stats.Get(StatId.Discipline);

            care.Train(Drill(StatId.Attack, Nutrient.None));

            Assert.AreEqual(discipline + rules.disciplinePerDrill, creature.Stats.Get(StatId.Discipline), 1e-3f);
        }

        [Test]
        public void PractisingASkill_RaisesMasteryAndObedience()
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            skill.name = "Tidal Slam";
            created.Add(skill);
            float obedience = creature.Stats.Get(StatId.Obedience);
            float hour = clock.Hour;

            var result = care.PracticeSkill(skill);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(rules.masteryPerPractice, creature.Stats.GetMastery(skill.Id), 1e-3f);
            Assert.AreEqual(obedience + rules.obediencePerPractice, creature.Stats.Get(StatId.Obedience), 1e-3f);
            Assert.AreEqual(hour + rules.skillPracticeHours, clock.Hour, 1e-3f, "practice takes time");
            StringAssert.Contains("Tidal Slam", result.Message);
        }

        [Test]
        public void PractisingASkill_IsRefusedForASleepingCreature()
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(skill);
            creature.IsAsleep = true;

            Assert.IsFalse(care.PracticeSkill(skill).Success);
        }

        [Test]
        public void Training_WhileSleepy_GainsLess()
        {
            var drill = Drill(StatId.Speed, Nutrient.None);
            creature.Fatigue = rules.collapseFatigue - 1f;
            float start = creature.Stats.Get(StatId.Speed);

            care.Train(drill);

            // A nutrient-free drill always gets its full gain when rested.
            Assert.Less(creature.Stats.Get(StatId.Speed) - start, drill.BaseGain + drill.ReserveBonusGain);
        }

        [Test]
        public void Training_TiresTheCreature_ButDoesNotStressIt()
        {
            var drill = Drill(StatId.Attack, Nutrient.None);
            creature.Fatigue = 0f;
            creature.Stats.Set(StatId.Stress, 20f);

            care.Train(drill);
            care.Train(drill);

            Assert.Greater(creature.Fatigue, 0f, "drills are tiring");
            Assert.LessOrEqual(creature.Stats.Get(StatId.Stress), 20f, "but not stressful, however many in a row");
        }

        [Test]
        public void Training_GainsMoreWithTheBaseUpgradeBonus()
        {
            var drill = Drill(StatId.Speed, Nutrient.None);
            creature.Fatigue = 0f;
            float start = creature.Stats.Get(StatId.Speed);
            care.Train(drill);
            float plain = creature.Stats.Get(StatId.Speed) - start;

            care.TrainingEfficiency = () => 1.1f;
            creature.Fatigue = 0f;
            start = creature.Stats.Get(StatId.Speed);
            care.Train(drill);

            Assert.AreEqual(plain * 1.1f, creature.Stats.Get(StatId.Speed) - start, 1e-3f);
        }

        [Test]
        public void Training_GainsLess_TheFurtherAStatIsPastTheLinesStart()
        {
            var reference = new CreatureStats();
            reference.Set(StatId.Attack, 10f);
            care.TrainingReference = reference;
            var drill = Drill(StatId.Attack, Nutrient.None);

            float GainAt(float attack)
            {
                creature.Fatigue = 0f;
                creature.Stats.Set(StatId.Attack, attack);
                care.Train(drill);
                return creature.Stats.Get(StatId.Attack) - attack;
            }

            float atStart = GainAt(10f);
            Assert.AreEqual(atStart / (1f + rules.trainingFalloff), GainAt(20f), 1e-3f, "double the start");
            Assert.Less(GainAt(30f), GainAt(20f));

            creature.Talent = 2f;
            Assert.AreEqual(GainAt(10f), GainAt(20f), 1e-3f, "a talented line's head start isn't held against it");
        }

        [Test]
        public void WildCreatures_GrowStrongerAsYourCreatureAges()
        {
            var lifecycle = Make<LifecycleRules>();
            Assert.AreEqual(1f, lifecycle.WildStrengthFor(0));
            Assert.AreEqual(1f + 4f * lifecycle.wildStrengthPerDay, lifecycle.WildStrengthFor(4), 1e-4f);
        }

        [Test]
        public void TrainingWhileHighlyStressed_CostsObedienceAndLoyalty()
        {
            creature.Stats.Set(StatId.Stress, rules.highStress);
            float obedience = creature.Stats.Get(StatId.Obedience);

            care.Train(Drill(StatId.Attack, Nutrient.None));

            Assert.Less(creature.Stats.Get(StatId.Obedience), obedience);
        }

        // --- Time, fatigue & sleep ---------------------------------------------------------

        [Test]
        public void TimeAwayFromHome_DrainsFullnessAndBuildsFatigue()
        {
            care.AtBase = false;
            creature.Fullness = 50f;
            creature.Fatigue = 0f;

            care.Wait(4f);

            Assert.AreEqual(50f - 4f * rules.fullnessDrainPerHourAwake, creature.Fullness, 1e-3f);
            Assert.AreEqual(4f * rules.fatiguePerHourAwake, creature.Fatigue, 1e-3f);
        }

        [Test]
        public void AtHome_FatigueAndStressSlowlyEaseOff()
        {
            care.AtBase = true;
            creature.Fullness = 80f;
            creature.Fatigue = 30f;
            creature.Stats.Set(StatId.Stress, 30f);

            care.Wait(4f);

            Assert.AreEqual(30f - 4f * rules.fatigueRecoveryPerHourAtBase, creature.Fatigue, 1e-3f);
            Assert.AreEqual(30f - 4f * rules.stressRecoveryPerHourAtBase, creature.Stats.Get(StatId.Stress), 1e-3f);
        }

        [Test]
        public void Starving_RaisesStress()
        {
            creature.Fullness = 0f;
            float stress = creature.Stats.Get(StatId.Stress);

            care.Wait(3f);

            Assert.Greater(creature.Stats.Get(StatId.Stress), stress);
        }

        [Test]
        public void Exhaustion_NoLongerPutsTheCreatureToSleep()
        {
            care.AtBase = false; // at home fatigue eases off; out in the world it builds
            creature.Fatigue = rules.collapseFatigue - 1f;

            care.Wait(3f);

            Assert.AreEqual(CreatureState.MeterMax, creature.Fatigue, 1e-3f);
            Assert.IsFalse(creature.IsAsleep, "only the player puts it to bed now");
        }

        [Test]
        public void Sleepiness_BuildsWhileAwake_AtHomeOrAway()
        {
            creature.Sleepiness = 10f;
            care.Wait(2f);
            Assert.AreEqual(10f + 2f * rules.sleepinessPerHourAwake, creature.Sleepiness, 1e-3f);

            care.AtBase = false;
            care.Wait(2f);
            Assert.AreEqual(10f + 4f * rules.sleepinessPerHourAwake, creature.Sleepiness, 1e-3f);
        }

        [Test]
        public void SleepRecovery_Is12AndAHalfAnHour()
        {
            Assert.AreEqual(12.5f, rules.sleepinessRecoveryPerHourAsleep, 1e-4f, "25% faster than the original 10/h");
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<CareRules>("Assets/ScriptableObjects/Care/CareRules.asset");
            Assert.AreEqual(12.5f, asset.sleepinessRecoveryPerHourAsleep, 1e-4f, "the game's own rules too");
        }

        [Test]
        public void Sleepiness_FallsWhileAsleep()
        {
            creature.Sleepiness = 80f;
            creature.IsAsleep = true;
            creature.SleepUntilHour = clock.TotalHours + 10f;

            care.Wait(3f);

            Assert.AreEqual(80f - 3f * rules.sleepinessRecoveryPerHourAsleep, creature.Sleepiness, 1e-3f);
        }

        [Test]
        public void GettingSleepy_IsAnnouncedOnce_AndTheCreatureStaysAwake()
        {
            creature.Sleepiness = rules.sleepyThreshold - 1f;
            creature.Fullness = 100f;
            var notices = new List<string>();
            care.Notice += notices.Add;

            Assert.IsFalse(care.IsSleepy);
            care.Wait(1f);
            care.Wait(1f);
            care.Wait(5f);

            Assert.IsTrue(care.IsSleepy);
            Assert.IsFalse(creature.IsAsleep);
            Assert.AreEqual(1, notices.FindAll(n => n.Contains("sleepy")).Count);
        }

        [Test]
        public void ASleepingCreatureWithNothingLeftToSleepOff_WakesOnTheNextTick()
        {
            // An old save from mid-collapse: asleep, with no record of when to wake.
            creature.IsAsleep = true;
            creature.Fatigue = 50f;
            creature.SleepUntilHour = 0f;

            care.Wait(0.1f);

            Assert.IsFalse(creature.IsAsleep);
        }

        [Test]
        public void Sleep_AlwaysWakesTheCreature_EvenIfSomethingFailsOvernight()
        {
            clock.Advanced += _ => throw new System.InvalidOperationException("something broke overnight");

            Assert.Throws<System.InvalidOperationException>(() => care.Sleep(BedOption.Nap));

            Assert.IsFalse(creature.IsAsleep, "not left asleep, and the game not left fast-forwarding");
        }

        [TestCase(18f, 80f, new[] { BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: sleepy at 18:00, before bedtime")]
        [TestCase(19f, 80f, new[] { BedOption.UntilMorning, BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: sleepy at 19:00, bedtime")]
        [TestCase(1.99f, 80f, new[] { BedOption.UntilMorning, BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: sleepy at 01:59")]
        [TestCase(2f, 80f, new[] { BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: sleepy at 02:00, too late for a night")]
        [TestCase(4f, 80f, new[] { BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: sleepy at 04:00")]
        [TestCase(22f, 60f, new[] { BedOption.UntilMorning, BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: not sleepy at 22:00, but 60 sleepiness")]
        [TestCase(22f, 50f, new[] { BedOption.UntilMorning, BedOption.UntilRefreshed, BedOption.Nap }, TestName = "BedOptions: 50 sleepiness offers refreshed")]
        [TestCase(22f, 49f, new[] { BedOption.UntilMorning, BedOption.Nap }, TestName = "BedOptions: 49 sleepiness doesn't, but it's still night")]
        [TestCase(20f, 0f, new[] { BedOption.UntilMorning, BedOption.Nap }, TestName = "BedOptions: wide awake at 20:00 can still go to bed for the night")]
        [TestCase(12f, 10f, new[] { BedOption.Nap }, TestName = "BedOptions: rested at noon")]
        public void BedOptions_DependOnTheHourAndSleepiness(float hour, float sleepiness, BedOption[] expected)
        {
            StartAt(hour);
            creature.Sleepiness = sleepiness;
            creature.Fatigue = 0f;

            CollectionAssert.AreEqual(expected, care.BedOptions());
        }

        [Test]
        public void BedOptions_AWornOutCreature_CanSleepUntilRefreshed_EvenIfNotSleepy()
        {
            StartAt(12f);
            creature.Sleepiness = 10f;
            creature.Fatigue = rules.sleepyFatigue;

            CollectionAssert.AreEqual(new[] { BedOption.UntilRefreshed, BedOption.Nap }, care.BedOptions());
            Assert.AreEqual(rules.sleepyFatigue / rules.fatigueRecoveryPerHourAsleep, care.HoursOf(BedOption.UntilRefreshed), 1e-3f,
                "long enough to sleep off the fatigue, not just the sleepiness");
        }

        [Test]
        public void BedOptions_AreEmptyForAnEgg_OrAnAlreadySleepingCreature()
        {
            creature.Stage = LifeStage.Egg;
            CollectionAssert.IsEmpty(care.BedOptions());

            creature.Stage = LifeStage.Juvenile;
            creature.IsAsleep = true;
            CollectionAssert.IsEmpty(care.BedOptions());
        }

        [Test]
        public void Sleep_RefusesAnOptionTheBedDoesNotOffer()
        {
            StartAt(12f);
            creature.Sleepiness = 10f;

            Assert.IsFalse(care.Sleep(BedOption.UntilMorning).Success);
            Assert.IsFalse(care.Sleep(BedOption.UntilRefreshed).Success);
            Assert.AreEqual(12f, clock.Hour, 1e-3f, "no time passes");
        }

        [Test]
        public void SleepUntilMorning_WakesAtFive_AcrossMidnight_AndClearsFatigue()
        {
            StartAt(23f);
            creature.Sleepiness = 95f;
            creature.Fatigue = 80f; // 6h × 14/h clears it
            creature.HpFraction = 0.5f;

            Assert.IsTrue(care.Sleep(BedOption.UntilMorning).Success);

            Assert.AreEqual(2, clock.Day);
            Assert.AreEqual(5f, clock.Hour, 1e-3f);
            Assert.AreEqual(0f, creature.Fatigue);
            Assert.AreEqual(95f - 6f * rules.sleepinessRecoveryPerHourAsleep, creature.Sleepiness, 1e-3f);
            Assert.Greater(creature.HpFraction, 0.5f);
            Assert.IsFalse(creature.IsAsleep);
        }

        [Test]
        public void SleepUntilMorning_JustAfterMidnight_StillWakesAtFive()
        {
            StartAt(1f);
            creature.Sleepiness = 90f;

            Assert.IsTrue(care.Sleep(BedOption.UntilMorning).Success);

            Assert.AreEqual(1, clock.Day);
            Assert.AreEqual(5f, clock.Hour, 1e-3f);
        }

        [Test]
        public void SleepUntilRefreshed_EndsWhenSleepinessHitsZero_WhateverTheTime()
        {
            StartAt(13f);
            creature.Sleepiness = 55f;

            Assert.IsTrue(care.Sleep(BedOption.UntilRefreshed).Success);

            Assert.AreEqual(13f + 55f / rules.sleepinessRecoveryPerHourAsleep, clock.Hour, 1e-3f);
            Assert.AreEqual(0f, creature.Sleepiness);
            Assert.IsFalse(creature.IsAsleep);
        }

        [Test]
        public void SleepUntilRefreshed_StillEndsAtZero_AfterASaveAndLoadMidSleep()
        {
            StartAt(13f);
            creature.Sleepiness = 80f;
            // Asleep as Sleep() leaves it the moment before time starts passing, then saved.
            creature.IsAsleep = true;
            creature.SleepKind = BedOption.UntilRefreshed;
            creature.SleepUntilHour = clock.TotalHours + care.HoursOf(BedOption.UntilRefreshed);
            var registry = Make<ContentRegistry>();
            string json = SaveService.ToJson(SaveService.Capture(clock, creature, new PlayerProgress()));

            var loadedClock = new GameClock(1200f);
            var loaded = CreatureState.Create(null, "wrong");
            SaveService.Restore(SaveService.FromJson(json), loadedClock, loaded, new PlayerProgress(), registry);
            using var loadedCare = new CareSystem(loaded, loadedClock, rules);

            loadedCare.Wait(4f);
            Assert.IsTrue(loaded.IsAsleep, "halfway through");
            loadedCare.Wait(4.5f);

            Assert.IsFalse(loaded.IsAsleep);
            Assert.AreEqual(0f, loaded.Sleepiness);
        }

        [Test]
        public void Nap_TakesTwoHours_AndTakesOffItsShareOfSleepiness()
        {
            creature.Fatigue = 50f;
            creature.Sleepiness = 40f;

            Assert.IsTrue(care.Sleep(BedOption.Nap).Success);

            Assert.AreEqual(8f + rules.napHours, clock.Hour, 1e-3f);
            Assert.AreEqual(40f - rules.napHours * rules.sleepinessRecoveryPerHourAsleep, creature.Sleepiness, 1e-3f);
            Assert.AreEqual(50f - rules.napHours * rules.fatigueRecoveryPerHourAsleep, creature.Fatigue, 1e-3f);
        }

        // --- Waking well (wellness effects) -----------------------------------------------

        [Test]
        public void SleepingUntilRefreshed_WakesRefreshed_ForFourHours()
        {
            StartAt(13f);
            creature.Sleepiness = 60f;
            creature.Fullness = 100f;
            var notices = new List<string>();
            care.Notice += notices.Add;

            var result = care.Sleep(BedOption.UntilRefreshed);

            Assert.IsTrue(creature.HasWellness(WellnessKind.Refreshed));
            StringAssert.Contains("Refreshed", result.Message);
            care.Wait(3.9f);
            Assert.IsTrue(creature.HasWellness(WellnessKind.Refreshed));
            care.Wait(0.2f);
            Assert.IsFalse(creature.HasWellness(WellnessKind.Refreshed));
            Assert.AreEqual(1, notices.FindAll(n => n.Contains("no longer Refreshed")).Count);
        }

        [Test]
        public void ANightThatClearsAllSleepiness_WakesAnEarlyRiser()
        {
            StartAt(19f);
            creature.Sleepiness = rules.sleepyThreshold; // 10h × 12.5/h clears it well before 05:00

            var result = care.Sleep(BedOption.UntilMorning);

            Assert.AreEqual(0f, creature.Sleepiness);
            Assert.IsTrue(creature.HasWellness(WellnessKind.EarlyRiser));
            StringAssert.Contains("Early Riser", result.Message);
        }

        [Test]
        public void ANightThatLeavesSomeSleepiness_IsNoEarlyRiser()
        {
            StartAt(23f);
            creature.Sleepiness = 95f; // 6h × 12.5/h leaves 20

            care.Sleep(BedOption.UntilMorning);

            Assert.Greater(creature.Sleepiness, 0f);
            Assert.IsFalse(creature.HasWellness(WellnessKind.EarlyRiser));
            CollectionAssert.IsEmpty(creature.Wellness);
        }

        [Test]
        public void ANap_GivesNoWellness()
        {
            creature.Sleepiness = 10f;

            care.Sleep(BedOption.Nap);

            CollectionAssert.IsEmpty(creature.Wellness);
        }

        [Test]
        public void AFreshEffect_ReplacesOneOfTheSameKind()
        {
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.Refreshed, expiresAtHour = 10f });
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.Refreshed, expiresAtHour = 20f });
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = 15f });

            Assert.AreEqual(2, creature.Wellness.Count);
            Assert.AreEqual(20f, creature.Wellness.First(w => w.kind == WellnessKind.Refreshed).expiresAtHour);
        }

        [TestCase(WellnessStat.MaxHP, 1f, 1.1f)]
        [TestCase(WellnessStat.MaxStamina, 1.05f, 1.1f)]
        [TestCase(WellnessStat.StaminaRegen, 1.05f, 1.2f)]
        [TestCase(WellnessStat.HpRegen, 1.05f, 1.2f)]
        [TestCase(WellnessStat.FatigueRegen, 1f, 1.2f)]
        [TestCase(WellnessStat.Training, 1.05f, 1.1f)]
        public void WellnessMultipliers_MatchTheRules_AndStack(WellnessStat stat, float refreshed, float earlyRiser)
        {
            float later = clock.TotalHours + 4f;
            Assert.AreEqual(1f, care.WellnessMultiplier(stat), 1e-4f);

            creature.AddWellness(new WellnessEffect { kind = WellnessKind.Refreshed, expiresAtHour = later });
            Assert.AreEqual(refreshed, care.WellnessMultiplier(stat), 1e-4f);

            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = later });
            Assert.AreEqual(refreshed * earlyRiser, care.WellnessMultiplier(stat), 1e-4f);
        }

        [Test]
        public void Wellness_BoostsTrainingGains()
        {
            var drill = Drill(StatId.Speed, Nutrient.None);
            creature.Fatigue = 0f;
            float start = creature.Stats.Get(StatId.Speed);
            care.Train(drill);
            float plain = creature.Stats.Get(StatId.Speed) - start;

            creature.Fatigue = 0f;
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = clock.TotalHours + 4f });
            start = creature.Stats.Get(StatId.Speed);
            care.Train(drill);

            Assert.AreEqual(plain * 1.1f, creature.Stats.Get(StatId.Speed) - start, 1e-3f);
        }

        [Test]
        public void Wellness_BoostsHpAndFatigueRecoveryAsleep()
        {
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = clock.TotalHours + 10f });
            creature.IsAsleep = true;
            creature.SleepUntilHour = clock.TotalHours + 10f;
            creature.HpFraction = 0.2f;
            creature.Fatigue = 80f;

            care.Wait(1f);

            Assert.AreEqual(0.2f + rules.hpRecoveryPerHourAsleep * 1.2f, creature.HpFraction, 1e-4f);
            Assert.AreEqual(80f - rules.fatigueRecoveryPerHourAsleep * 1.2f, creature.Fatigue, 1e-3f);
        }

        [Test]
        public void Wellness_BoostsFatigueRecoveryAwakeAtHome()
        {
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = clock.TotalHours + 10f });
            creature.Fatigue = 50f;
            creature.Fullness = 100f;

            care.Wait(2f);

            Assert.AreEqual(50f - 2f * rules.fatigueRecoveryPerHourAtBase * 1.2f, creature.Fatigue, 1e-3f);
        }

        [Test]
        public void WakingFromASleepResumedAfterAReload_StillGrantsWellness()
        {
            StartAt(13f);
            creature.Sleepiness = 60f;
            creature.IsAsleep = true;
            creature.SleepKind = BedOption.UntilRefreshed;
            creature.SleepUntilHour = clock.TotalHours + care.HoursOf(BedOption.UntilRefreshed);
            var notices = new List<string>();
            care.Notice += notices.Add;

            care.Wait(7f);

            Assert.IsFalse(creature.IsAsleep);
            Assert.IsTrue(creature.HasWellness(WellnessKind.Refreshed));
            Assert.AreEqual(1, notices.FindAll(n => n.Contains("woke up Refreshed")).Count);
        }

        // --- Conditions in battle ----------------------------------------------------------

        static readonly StatId[] CombatStats = { StatId.MaxHP, StatId.Stamina, StatId.Attack, StatId.Defense, StatId.Speed };

        void SetCombatStats(float value)
        {
            foreach (var id in CombatStats)
                creature.Stats.Set(id, value);
            creature.Stats.Set(StatId.Obedience, 40f);
            // Middling care meters: no care conditions to muddy the sums (see CareConditionsTests).
            creature.Fullness = 50f;
            creature.Fatigue = 50f;
            creature.Sleepiness = 50f;
            creature.Stats.Set(StatId.Stress, 50f);
        }

        [Test]
        public void BattleStats_AreTheCreaturesOwn_WithNoConditionEitherWay()
        {
            SetCombatStats(40f); // middling meters: not sleepy, not injured, no care buffs or debuffs

            var stats = care.BuildBattleStats();

            foreach (var id in CombatStats)
                Assert.AreEqual(40f, stats.Get(id), 1e-3f, id.ToString());
        }

        [Test]
        public void Sleepy_CutsAttackDefenseAndStamina_ByAQuarter()
        {
            SetCombatStats(40f);
            creature.Sleepiness = rules.sleepyThreshold;

            var stats = care.BuildBattleStats();

            Assert.AreEqual(30f, stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(30f, stats.Get(StatId.Defense), 1e-3f);
            Assert.AreEqual(30f, stats.Get(StatId.Stamina), 1e-3f);
            Assert.AreEqual(40f, stats.Get(StatId.MaxHP), 1e-3f);
            Assert.AreEqual(40f, stats.Get(StatId.Speed), 1e-3f);
            Assert.AreEqual(40f, creature.Stats.Get(StatId.Attack), 1e-3f, "the creature's own stats are untouched");
        }

        [Test]
        public void Injured_CutsEveryCombatStat_By30Percent_ButNotBond()
        {
            SetCombatStats(40f);
            creature.IsInjured = true;

            var stats = care.BuildBattleStats();

            foreach (var id in CombatStats)
                Assert.AreEqual(28f, stats.Get(id), 1e-3f, id.ToString());
            Assert.AreEqual(40f, stats.Get(StatId.Obedience), 1e-3f);
        }

        [Test]
        public void SleepyAndInjured_Stack()
        {
            SetCombatStats(40f);
            creature.Sleepiness = 90f;
            creature.IsInjured = true;

            var stats = care.BuildBattleStats();

            Assert.AreEqual(40f * 0.75f * 0.7f, stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(40f * 0.7f, stats.Get(StatId.Speed), 1e-3f);
        }

        [Test]
        public void EarlyRiser_RaisesMaxHpAndStamina_InBattle()
        {
            SetCombatStats(40f);
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = clock.TotalHours + 4f });

            var stats = care.BuildBattleStats();

            Assert.AreEqual(44f, stats.Get(StatId.MaxHP), 1e-3f);
            Assert.AreEqual(44f, stats.Get(StatId.Stamina), 1e-3f);
            Assert.AreEqual(40f, stats.Get(StatId.Attack), 1e-3f);
        }

        [TestCase(BedOption.UntilMorning, 21f, 90f, false)]
        [TestCase(BedOption.UntilRefreshed, 13f, 60f, false)]
        [TestCase(BedOption.Nap, 13f, 20f, true)]
        public void AProperSleepHealsAnInjury_ANapDoesNot(BedOption option, float hour, float sleepiness, bool stillInjured)
        {
            StartAt(hour);
            creature.Sleepiness = sleepiness;
            creature.IsInjured = true;

            Assert.IsTrue(care.Sleep(option).Success);

            Assert.AreEqual(stillInjured, creature.IsInjured);
        }

        [Test]
        public void Fatigue_CapsBattleStamina()
        {
            creature.Fatigue = 0f;
            Assert.AreEqual(1f, care.StaminaCapFraction, 1e-3f);

            creature.Fatigue = 100f;
            Assert.AreEqual(1f - rules.fatigueStaminaPenalty, care.StaminaCapFraction, 1e-3f);
        }

        [Test]
        public void NewDay_StartingHighlyStressed_CostsBond()
        {
            creature.Stats.Set(StatId.Stress, 90f);
            float loyalty = creature.Stats.Get(StatId.Loyalty);
            creature.Fullness = 100f;

            care.Wait(17f); // 08:00 → 01:00 next day

            Assert.Less(creature.Stats.Get(StatId.Loyalty), loyalty);
        }

        // --- Praise / correct & battle -----------------------------------------------------

        [Test]
        public void Praise_OnlyAfterBattle_AndOnlyOnce()
        {
            var praise = Action(requiresBattleFeedback: true, changes: new[] { new StatChange { stat = StatId.Loyalty, amount = 3f } });
            float loyalty = creature.Stats.Get(StatId.Loyalty);

            Assert.IsFalse(care.Perform(praise).Success);

            care.ApplyBattleResult(new CreatureStats(), 1f, knockedOut: false);
            Assert.IsTrue(care.Perform(praise).Success);
            Assert.AreEqual(loyalty + 3f, creature.Stats.Get(StatId.Loyalty), 1e-3f);
            Assert.IsFalse(care.Perform(praise).Success);
        }

        [Test]
        public void BattleResult_CarriesMasteryInjuryFatigueAndTime()
        {
            var battleStats = new CreatureStats();
            battleStats.SetMastery("attack", 7f);
            care.AtBase = false; // results are applied in the battle scene, before heading home
            creature.Fatigue = 0f;

            care.ApplyBattleResult(battleStats, 0.4f, knockedOut: false);

            Assert.AreEqual(7f, creature.Stats.GetMastery("attack"));
            Assert.AreEqual(0.4f, creature.HpFraction, 1e-3f);
            Assert.GreaterOrEqual(creature.Fatigue, rules.battleFatigue);
            Assert.AreEqual(8f + rules.battleHours, clock.Hour, 1e-3f);
            Assert.IsTrue(creature.FeedbackPending);
        }

        [Test]
        public void KnockedOut_ComesHomeBadlyHurtAndStressed()
        {
            float stress = creature.Stats.Get(StatId.Stress);

            care.ApplyBattleResult(new CreatureStats(), 0f, knockedOut: true);

            Assert.AreEqual(rules.knockoutHpFraction, creature.HpFraction, 1e-3f);
            Assert.Greater(creature.Stats.Get(StatId.Stress), stress);
        }

        // --- Teaching commands -------------------------------------------------------------

        [Test]
        public void Teaching_NeedsIntelligenceAndPrerequisite()
        {
            var attack = Command("attack", 0f, null);
            var attackStrong = Command("attack-strong", 40f, attack);
            creature.Stats.Set(StatId.Intelligence, 20f);

            Assert.IsFalse(care.CanTeach(attackStrong, out string reason));
            StringAssert.Contains("Attack", reason, "prerequisite comes first");

            creature.Learn(attack);
            Assert.IsFalse(care.CanTeach(attackStrong, out reason));
            StringAssert.Contains("Intelligence", reason);

            creature.Stats.Set(StatId.Intelligence, 40f);
            Assert.IsTrue(care.Teach(attackStrong).Success);
            Assert.IsTrue(creature.Knows(attackStrong));
            Assert.AreEqual(0f, creature.Stats.GetMastery(attackStrong.Id));
        }

        [Test]
        public void Teaching_StressesTheCreature_ButDoesNotTireIt()
        {
            var attack = Command("attack", 0f, null);
            care.AtBase = false; // isolate from winding down at home
            rules.fatiguePerHourAwake = 0f;
            creature.Fatigue = 10f;
            creature.Stats.Set(StatId.Stress, 10f);

            Assert.IsTrue(care.Teach(attack).Success);

            Assert.AreEqual(10f, creature.Fatigue, 1e-3f, "no fatigue from teaching");
            Assert.AreEqual(10f + rules.teachStress, creature.Stats.Get(StatId.Stress), 1e-3f);
        }

        [Test]
        public void BattleResult_CarriesObedienceChangedInTheFight()
        {
            float obedience = creature.Stats.Get(StatId.Obedience);

            care.ApplyBattleResult(new CreatureStats(), 1f, knockedOut: false, chargeTime: false, obedienceChange: 2f);
            Assert.AreEqual(obedience + 2f, creature.Stats.Get(StatId.Obedience), 1e-3f);

            care.ApplyBattleResult(new CreatureStats(), 1f, knockedOut: false, chargeTime: false, obedienceChange: -1f);
            Assert.AreEqual(obedience + 1f, creature.Stats.Get(StatId.Obedience), 1e-3f, "wrong feedback carries home too");
        }

        // --- Helpers -----------------------------------------------------------------------

        /// <summary>Rebuilds the clock and care system at a given hour of day 1.</summary>
        void StartAt(float hour)
        {
            care.Dispose();
            clock = new GameClock(1200f, day: 1, hour: hour);
            care = new CareSystem(creature, clock, rules);
        }

        T Make<T>() where T : ScriptableObject
        {
            var obj = ScriptableObject.CreateInstance<T>();
            created.Add(obj);
            return obj;
        }

        FoodItemDefinition Food(float fullness, Nutrient nutrient, float amount, StatId buffStat = StatId.Attack, float buff = 0f, float hours = 0f)
        {
            var food = Make<FoodItemDefinition>();
            food.name = "Food";
            food.Init(fullness,
                new[] { new NutrientAmount { nutrient = nutrient, amount = amount } },
                new FoodItemDefinition.Buff { stat = buffStat, amount = buff, durationHours = hours },
                new StatChange[0],
                timeCostHours: 0.1f);
            return food;
        }

        TrainingDrillDefinition Drill(StatId stat, Nutrient nutrient)
        {
            var drill = Make<TrainingDrillDefinition>();
            drill.name = "Drill";
            drill.Init(stat, nutrient, baseGain: 1f, reserveBonusGain: 3f, nutrientUse: 30f,
                timeCostHours: 1f, fatigueChange: 5f, fullnessChange: 0f);
            return drill;
        }

        CareActionDefinition Action(bool countsAsRest = false, bool requiresBattleFeedback = false, params StatChange[] changes)
        {
            var action = Make<CareActionDefinition>();
            action.name = "Action";
            action.Init(timeCostHours: 0.5f, changes, fatigueChange: 0f, fullnessChange: 0f, hpRestore: 0f, countsAsRest, requiresBattleFeedback);
            return action;
        }

        CommandDefinition Command(string id, float intelligence, CommandDefinition prerequisite)
        {
            var command = Make<CommandDefinition>();
            command.name = id == "attack" ? "Attack" : "Attack Strong";
            command.SetLearning(intelligence, prerequisite);
            return command;
        }
    }
}
