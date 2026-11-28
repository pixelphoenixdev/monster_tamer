using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class WorldHudTests
    {
        CareRules rules;
        CareSystem care;
        CreatureState creature;

        [SetUp]
        public void SetUp()
        {
            rules = ScriptableObject.CreateInstance<CareRules>();
            creature = CreatureState.Create(null, "Pip");
            // Middling care meters, so only what a test sets shows up.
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

        [Test]
        public void ARestedHealthyCreature_HasNoBadges()
        {
            CollectionAssert.IsEmpty(WorldHud.Badges(care, 12f));
        }

        [Test]
        public void Badges_ShowSleepyInjuredAndWellness()
        {
            creature.Sleepiness = rules.sleepyThreshold;
            creature.IsInjured = true;
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = 14.5f });

            CollectionAssert.AreEqual(new[] { "Sleepy", "Injured", "Early Riser 2.5h" }, WorldHud.Badges(care, 12f));
        }

        [Test]
        public void CareConditions_ShowAsBadges_DebuffsMarkedBad()
        {
            creature.Fullness = 95f;                 // Hearty
            creature.Stats.Set(StatId.Stress, 90f);  // Stressed

            var entries = WorldHud.BadgeEntries(care, 12f);

            CollectionAssert.AreEqual(new[] { ("Hearty", false), ("Stressed", true) }, entries);
        }

        [Test]
        public void AnAsleepCreature_ShowsAsleep_NotSleepy()
        {
            creature.Sleepiness = 90f;
            creature.IsAsleep = true;

            CollectionAssert.AreEqual(new[] { "Asleep", "Drowsy" }, WorldHud.Badges(care, 12f), "90 sleepiness is under 20% rest");
        }
    }
}
