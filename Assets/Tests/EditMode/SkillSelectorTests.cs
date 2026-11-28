using System.Collections.Generic;
using CreatureGame.Battle;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class SkillSelectorTests
    {
        SkillDefinition fast, strong, light;
        List<SkillDefinition> all;

        [SetUp]
        public void SetUp()
        {
            fast = Skill("Fast", power: 30f, cost: 10f, cast: 0.1f);
            strong = Skill("Strong", power: 90f, cost: 40f, cast: 1.5f);
            light = Skill("Light", power: 40f, cost: 5f, cast: 0.6f);
            all = new List<SkillDefinition> { fast, strong, light };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var skill in all)
                Object.DestroyImmediate(skill);
        }

        [Test]
        public void Best_PicksByCriterion()
        {
            Assert.AreSame(fast, SkillSelector.Best(all, SkillCriterion.FastestCast));
            Assert.AreSame(strong, SkillSelector.Best(all, SkillCriterion.HighestPower));
            Assert.AreSame(light, SkillSelector.Best(all, SkillCriterion.LowestCost));
        }

        [Test]
        public void SharpTemperature_AlmostAlwaysPicksBest()
        {
            var settings = new InterpretationSettings();
            float temperature = SkillSelector.Temperature(1f, settings);

            float bestShare = Share(fast, SkillCriterion.FastestCast, temperature);

            Assert.Greater(bestShare, 0.99f);
        }

        [Test]
        public void DimTemperature_OftenPicksALooseMatch()
        {
            var settings = new InterpretationSettings();
            float temperature = SkillSelector.Temperature(0f, settings);

            float bestShare = Share(strong, SkillCriterion.HighestPower, temperature);

            Assert.Greater(bestShare, 0.34f, "still favours the best match");
            Assert.Less(bestShare, 0.75f, "but often picks something else");
        }

        [Test]
        public void ZeroNoise_AlwaysPicksBest()
        {
            var settings = new InterpretationSettings { noiseMultiplier = 0f };

            Assert.AreEqual(1f, Share(light, SkillCriterion.LowestCost, SkillSelector.Temperature(0f, settings)));
        }

        [Test]
        public void Precision_RisesWithIntelligenceAndMastery()
        {
            var settings = new InterpretationSettings();

            Assert.Greater(SkillSelector.Precision(80f, 0f, settings), SkillSelector.Precision(20f, 0f, settings));
            Assert.Greater(SkillSelector.Precision(50f, 100f, settings), SkillSelector.Precision(50f, 0f, settings));
            Assert.AreEqual(1f, SkillSelector.Precision(100f, 100f, settings));
        }

        [Test]
        public void EqualScores_SpreadEvenly()
        {
            var a = Skill("A", 50f, 10f, 0.5f);
            var b = Skill("B", 50f, 10f, 0.5f);
            var pair = new List<SkillDefinition> { a, b };
            all.Add(a);
            all.Add(b);

            int picksA = 0;
            const int samples = 1000;
            for (int i = 0; i < samples; i++)
                if (SkillSelector.Choose(pair, SkillCriterion.HighestPower, 0.5f, (i + 0.5f) / samples) == a)
                    picksA++;

            Assert.AreEqual(samples / 2, picksA, 1);
        }

        [Test]
        public void Choose_WithNoCandidates_ReturnsNull()
        {
            Assert.IsNull(SkillSelector.Choose(new List<SkillDefinition>(), SkillCriterion.HighestPower, 1f, 0.5f));
        }

        /// <summary>Fraction of an even sweep of random values that picks <paramref name="expected"/>.</summary>
        float Share(SkillDefinition expected, SkillCriterion criterion, float temperature)
        {
            const int samples = 1000;
            int hits = 0;
            for (int i = 0; i < samples; i++)
                if (SkillSelector.Choose(all, criterion, temperature, (i + 0.5f) / samples) == expected)
                    hits++;
            return hits / (float)samples;
        }

        static SkillDefinition Skill(string name, float power, float cost, float cast)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            skill.name = name;
            skill.Init(null, power, cost, cast, recovery: 0.5f, range: 1.4f, cooldown: 1f);
            return skill;
        }
    }
}
