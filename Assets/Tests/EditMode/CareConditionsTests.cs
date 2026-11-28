using System.Linq;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class CareConditionsTests
    {
        CareRules rules;
        CreatureState creature;
        CareSystem care;

        [SetUp]
        public void SetUp()
        {
            rules = ScriptableObject.CreateInstance<CareRules>();
            creature = CreatureState.Create(null, "Pip");
            foreach (var id in new[] { StatId.MaxHP, StatId.Stamina, StatId.Attack, StatId.Defense, StatId.Speed })
                creature.Stats.Set(id, 40f);
            creature.Stats.Set(StatId.Obedience, 40f);
            creature.Stats.Set(StatId.Discipline, 40f);
            // Every meter in the middle: no conditions.
            creature.Fullness = 50f;
            creature.Fatigue = 50f;
            creature.Sleepiness = 50f;
            creature.Stats.Set(StatId.Stress, 50f);
            care = new CareSystem(creature, new GameClock(1200f, 1, 12f), rules);
        }

        [TearDown]
        public void TearDown()
        {
            care.Dispose();
            Object.DestroyImmediate(rules);
        }

        [TestCase(0.199f, -1)]
        [TestCase(0.2f, 0)]
        [TestCase(0.699f, 0)]
        [TestCase(0.7f, 1)]
        [TestCase(0.899f, 1)]
        [TestCase(0.9f, 2)]
        [TestCase(1f, 2)]
        [TestCase(0f, -1)]
        public void Tiers_FollowTheThresholds(float good, int tier)
        {
            Assert.AreEqual(tier, CareConditions.Tier(good, rules));
        }

        [Test]
        public void GoodValues_ReadFullAsGood()
        {
            creature.Fullness = 80f;
            creature.Fatigue = 30f;
            creature.Sleepiness = 10f;
            creature.Stats.Set(StatId.Stress, 95f);

            Assert.AreEqual(0.8f, CareConditions.GoodValue(creature, CareMeter.Fullness), 1e-4f);
            Assert.AreEqual(0.7f, CareConditions.GoodValue(creature, CareMeter.Energy), 1e-4f, "low fatigue is high energy");
            Assert.AreEqual(0.9f, CareConditions.GoodValue(creature, CareMeter.Rest), 1e-4f, "low sleepiness is well rested");
            Assert.AreEqual(0.05f, CareConditions.GoodValue(creature, CareMeter.Calm), 1e-4f, "high stress is no calm at all");
        }

        [Test]
        public void MiddlingMeters_GiveNoConditions()
        {
            CollectionAssert.IsEmpty(CareConditions.Active(creature, rules));
        }

        [Test]
        public void EachMeter_HasItsNames()
        {
            creature.Fullness = 10f;            // Hungry
            creature.Fatigue = 20f;             // Energy 0.8: Energetic
            creature.Sleepiness = 5f;           // Rest 0.95: Fully Rested
            creature.Stats.Set(StatId.Stress, 85f); // Calm 0.15: Stressed

            var names = CareConditions.Active(creature, rules).Select(c => c.Name).ToArray();

            CollectionAssert.AreEqual(new[] { "Hungry", "Energetic", "Fully Rested", "Stressed" }, names);
        }

        [Test]
        public void ADebuff_TakesATenth_OffBothStats()
        {
            creature.Fullness = 10f; // Hungry: Attack, MaxHP

            var stats = care.BuildBattleStats();

            Assert.AreEqual(36f, stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(36f, stats.Get(StatId.MaxHP), 1e-3f);
            Assert.AreEqual(40f, stats.Get(StatId.Defense), 1e-3f);
        }

        [Test]
        public void TierOne_AddsATenth_AndTierTwo_AddsAFifth()
        {
            creature.Fatigue = 25f;    // Energy 0.75: Energetic (+10% Stamina, Speed)
            creature.Sleepiness = 5f;  // Rest 0.95: Fully Rested (+20% Defense, Stamina)

            var stats = care.BuildBattleStats();

            Assert.AreEqual(44f, stats.Get(StatId.Speed), 1e-3f);
            Assert.AreEqual(48f, stats.Get(StatId.Defense), 1e-3f);
            Assert.AreEqual(52f, stats.Get(StatId.Stamina), 1e-3f, "both meters touch Stamina, and they add up");
        }

        [Test]
        public void ABuff_IsTheSameShare_ForAYoungCreatureAndAGrownOne()
        {
            creature.Fullness = 95f; // Hearty: +20% Attack
            creature.Stats.Set(StatId.Attack, 10f);
            Assert.AreEqual(12f, care.BuildBattleStats().Get(StatId.Attack), 1e-3f);

            creature.Stats.Set(StatId.Attack, 50f);
            Assert.AreEqual(60f, care.BuildBattleStats().Get(StatId.Attack), 1e-3f);
        }

        [Test]
        public void Calm_MovesTheBondStatsThatDecideObedience()
        {
            creature.Stats.Set(StatId.Stress, 0f); // Serene

            var stats = care.BuildBattleStats();

            Assert.AreEqual(50f, stats.Get(StatId.Obedience), 1e-3f);
            Assert.AreEqual(50f, stats.Get(StatId.Discipline), 1e-3f);
        }

        [Test]
        public void CareConditions_StackWithInjured_AfterTheMultipliers()
        {
            creature.IsInjured = true;   // Attack ×0.7 = 28
            creature.Fullness = 95f;     // Hearty: +20% Attack

            var stats = care.BuildBattleStats();

            Assert.AreEqual(33.6f, stats.Get(StatId.Attack), 1e-3f);
        }

        [Test]
        public void TheCreaturesOwnStats_AreNeverChanged()
        {
            creature.Fullness = 100f;
            creature.Fatigue = 0f;

            care.BuildBattleStats();

            Assert.AreEqual(40f, creature.Stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(40f, creature.Stats.Get(StatId.Speed), 1e-3f);
        }
    }
}
