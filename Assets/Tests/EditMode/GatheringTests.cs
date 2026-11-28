using System.Collections.Generic;
using System.Linq;
using CreatureGame.Base;
using CreatureGame.Core;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class GatheringTests
    {
        readonly List<Object> created = new();
        List<(GameDefinition goods, int tier)> pool;
        ItemDefinition common, good, fine, never;

        [SetUp]
        public void SetUp()
        {
            common = Item("Wood", 1);
            good = Item("Potion", 2);
            fine = Item("CaptureBallPlus", 3);
            never = Item("CaptureBallUltra", 0);
            pool = new List<(GameDefinition, int)> { (common, 1), (good, 2), (fine, 3), (never, 0) };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        ItemDefinition Item(string name, int tier)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.name = name;
            item.GatherTier = tier;
            created.Add(item);
            return item;
        }

        static int Tier(GameDefinition goods) => ((ItemDefinition)goods).GatherTier;

        [TestCase(1, 1, 2)]
        [TestCase(2, 4, 6)]
        [TestCase(3, 9, 12)]
        public void EachSkill_MakesThatManyPicks_OfTheRightSize(int skill, int minTotal, int maxTotal)
        {
            var rng = new System.Random(5);
            for (int i = 0; i < 200; i++)
            {
                var found = Gathering.Roll(pool, skill, rng);
                int total = found.Sum(f => f.amount);
                Assert.That(total, Is.InRange(minTotal, maxTotal), $"skill {skill}: {skill} picks of {skill}-{skill + 1} each");
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AGatherer_OnlyReachesTiersUpToItsSkill_AndNeverTierZero(int skill)
        {
            var rng = new System.Random(11);
            for (int i = 0; i < 300; i++)
                foreach (var (goods, _) in Gathering.Roll(pool, skill, rng))
                {
                    Assert.LessOrEqual(Tier(goods), skill);
                    Assert.AreNotSame(never, goods);
                }
        }

        [Test]
        public void HigherSkill_BringsBetterThings_AndMoreOfThem()
        {
            float AverageTier(int skill, out float averageTotal)
            {
                var rng = new System.Random(3);
                float tiers = 0f, picks = 0f, total = 0f;
                for (int i = 0; i < 2000; i++)
                    foreach (var (goods, amount) in Gathering.Roll(pool, skill, rng))
                    {
                        tiers += Tier(goods) * amount;
                        picks += amount;
                        total += amount;
                    }
                averageTotal = total / 2000f;
                return tiers / picks;
            }

            float tier1 = AverageTier(1, out float total1);
            float tier2 = AverageTier(2, out float total2);
            float tier3 = AverageTier(3, out float total3);

            Assert.Less(tier1, tier2);
            Assert.Less(tier2, tier3);
            Assert.Less(total1, total2);
            Assert.Less(total2, total3);
            Assert.Greater(tier3, 2.3f, "a master gatherer mostly brings the fine stuff");
        }

        [Test]
        public void TheSameThing_PickedTwice_IsOneEntry()
        {
            var onlyWood = new List<(GameDefinition, int)> { (common, 1) };

            var found = Gathering.Roll(onlyWood, 3, new System.Random(1));

            Assert.AreEqual(1, found.Count);
            Assert.That(found[0].amount, Is.InRange(9, 12));
        }

        [Test]
        public void NothingReachable_BringsNothing()
        {
            CollectionAssert.IsEmpty(Gathering.Roll(new List<(GameDefinition, int)>(), 3, new System.Random(1)));
            CollectionAssert.IsEmpty(Gathering.Roll(new List<(GameDefinition, int)> { (fine, 3) }, 1, new System.Random(1)),
                "a novice can't reach the fine things");
            CollectionAssert.IsEmpty(Gathering.Roll(pool, 0, new System.Random(1)), "no skill, no gathering");
        }

        [Test]
        public void Weights_LeanHarderTowardsFineThings_AsSkillGrows()
        {
            Assert.AreEqual(1f, Gathering.Weight(3, 1), "a novice picks evenly");
            Assert.AreEqual(3f, Gathering.Weight(3, 2));
            Assert.AreEqual(9f, Gathering.Weight(3, 3));
        }
    }
}
