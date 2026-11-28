using System.Collections.Generic;
using CreatureGame.Creatures;
using NUnit.Framework;

namespace CreatureGame.Tests
{
    public class CreatureStatsTests
    {
        [Test]
        public void Set_ClampsToStatRange()
        {
            var stats = new CreatureStats();

            stats.Set(StatId.Obedience, 150f);
            stats.Set(StatId.Stress, -10f);
            stats.Set(StatId.MaxHP, 0f);
            stats.Set(StatId.Attack, 5000f);

            Assert.AreEqual(CreatureStats.BehavioralMax, stats.Get(StatId.Obedience));
            Assert.AreEqual(0f, stats.Get(StatId.Stress));
            Assert.AreEqual(1f, stats.Get(StatId.MaxHP));
            Assert.AreEqual(CreatureStats.CombatMax, stats.Get(StatId.Attack));
        }

        [Test]
        public void Add_RaisesStatChangedWithOldAndNewValues()
        {
            var stats = new CreatureStats();
            stats.Set(StatId.Loyalty, 40f);
            var events = new List<(StatId, float, float)>();
            stats.StatChanged += (id, oldValue, newValue) => events.Add((id, oldValue, newValue));

            stats.Add(StatId.Loyalty, 5f);

            CollectionAssert.AreEqual(new[] { (StatId.Loyalty, 40f, 45f) }, events);
        }

        [Test]
        public void Set_ToSameValue_DoesNotRaiseEvent()
        {
            var stats = new CreatureStats();
            stats.Set(StatId.Obedience, 100f);
            int raised = 0;
            stats.StatChanged += (_, _, _) => raised++;

            stats.Add(StatId.Obedience, 10f);

            Assert.AreEqual(0, raised);
        }

        [Test]
        public void Mastery_DefaultsToZeroAndClamps()
        {
            var stats = new CreatureStats();

            Assert.AreEqual(0f, stats.GetMastery("attack"));

            stats.AddMastery("attack", 30f);
            stats.AddMastery("attack", 200f);

            Assert.AreEqual(CreatureStats.MasteryMax, stats.GetMastery("attack"));
            Assert.AreEqual(1, stats.MasteryEntries.Count);
        }

        [Test]
        public void Clone_IsIndependentOfOriginal()
        {
            var original = new CreatureStats();
            original.Set(StatId.Speed, 25f);
            original.SetMastery("guard", 10f);

            var copy = original.Clone();
            copy.Set(StatId.Speed, 99f);
            copy.SetMastery("guard", 50f);

            Assert.AreEqual(25f, original.Get(StatId.Speed));
            Assert.AreEqual(10f, original.GetMastery("guard"));
            Assert.AreEqual(99f, copy.Get(StatId.Speed));
            Assert.AreEqual(50f, copy.GetMastery("guard"));
        }
    }
}
