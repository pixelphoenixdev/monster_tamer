using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class LifecycleTests
    {
        readonly List<Object> created = new();
        LifecycleRules rules;
        GameClock clock;
        CreatureState creature;
        PlayerProgress player;
        LifecycleSystem lifecycle;
        CreatureSpeciesDefinition hatchling, fighter, guardian, elder;

        [SetUp]
        public void SetUp()
        {
            hatchling = Species("Pipling", LifeStage.Juvenile);
            fighter = Species("Riptide", LifeStage.Adult);
            guardian = Species("Bastion", LifeStage.Adult);
            elder = Species("Ancient", LifeStage.Elder);

            // Attack ≥ 25 leads to Riptide; anything else falls back to Bastion.
            var toFighter = Branch("to-riptide", fighter, false, new StatRequirement { stat = StatId.Attack, minimum = 25f });
            var toGuardian = Branch("to-bastion", guardian, true);
            SetBranches(hatchling, toFighter, toGuardian);
            SetBranches(fighter, Branch("riptide-elder", elder, true));
            SetBranches(guardian, Branch("bastion-elder", elder, true));

            rules = Make<LifecycleRules>();
            rules.hatchlingSpecies = hatchling;
            rules.daysAsEgg = 1;
            rules.daysAsJuvenile = 2;
            rules.daysAsAdult = 2;
            rules.daysAsElder = 2;

            clock = new GameClock(1200f, day: 1, hour: 8f);
            creature = CreatureState.Create(hatchling, "Pip");
            player = new PlayerProgress();
            lifecycle = new LifecycleSystem(creature, clock, rules, player);
        }

        [TearDown]
        public void TearDown()
        {
            lifecycle.Dispose();
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        [Test]
        public void Juvenile_TrainedHard_EvolvesDownTheDemandingBranch()
        {
            creature.Stats.Set(StatId.Attack, 30f);

            lifecycle.Advance();

            Assert.AreSame(fighter, creature.Species);
            Assert.AreEqual(LifeStage.Adult, creature.Stage);
            Assert.AreEqual(0, creature.DayOfStage);
        }

        [Test]
        public void Juvenile_LeftUntrained_TakesTheFallbackBranch()
        {
            lifecycle.Advance();

            Assert.AreSame(guardian, creature.Species);
        }

        [Test]
        public void Evolving_RaisesEveryCombatStat20Percent_FromCurrent()
        {
            creature.Stats.Set(StatId.MaxHP, 80f);
            creature.Stats.Set(StatId.Stamina, 120f);
            creature.Stats.Set(StatId.Attack, 30f);
            creature.Stats.Set(StatId.Defense, 20f);
            creature.Stats.Set(StatId.Speed, 15f);
            creature.Stats.Set(StatId.Obedience, 40f);
            creature.Stats.Set(StatId.Stress, 30f);

            lifecycle.Advance(); // to Riptide, which has no flat bonus of its own here

            Assert.AreSame(fighter, creature.Species);
            Assert.AreEqual(96f, creature.Stats.Get(StatId.MaxHP), 1e-3f);
            Assert.AreEqual(144f, creature.Stats.Get(StatId.Stamina), 1e-3f);
            Assert.AreEqual(36f, creature.Stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(24f, creature.Stats.Get(StatId.Defense), 1e-3f);
            Assert.AreEqual(18f, creature.Stats.Get(StatId.Speed), 1e-3f);
            Assert.AreEqual(40f, creature.Stats.Get(StatId.Obedience), 1e-3f, "its character doesn't change");
            Assert.AreEqual(30f, creature.Stats.Get(StatId.Stress), 1e-3f, "and it isn't 20% more stressed");
        }

        [Test]
        public void GrowingOlder_WithoutEvolving_GivesNoBoost()
        {
            SetBranches(fighter); // Riptide has nowhere to go
            creature.Stats.Set(StatId.Attack, 30f);
            lifecycle.Advance(); // Juvenile → Riptide (boosted to 36)

            lifecycle.Advance(); // Adult → Elder, but it stays as it was

            Assert.AreSame(fighter, creature.Species);
            Assert.AreEqual(36f, creature.Stats.Get(StatId.Attack), 1e-3f);
        }

        [Test]
        public void Evolving_IsDiscoveredForTheChart_AndGrantsPlayerXp()
        {
            creature.Stats.Set(StatId.Attack, 30f);

            lifecycle.Advance();

            Assert.AreEqual(rules.xpPerEvolution, player.Xp);
            Assert.AreEqual(1, player.DiscoveredBranchIds.Count);
            Assert.IsTrue(player.HasDiscovered(hatchling.Branches[0]), "living it reveals that branch");
            Assert.IsFalse(player.HasDiscovered(hatchling.Branches[1]), "the road not taken stays hidden");
        }

        [Test]
        public void DaysPassing_MovesThroughEveryStage()
        {
            var stages = new List<LifeStage>();
            for (int i = 0; i < 7; i++)
            {
                clock.AdvanceHours(24f);
                stages.Add(creature.Stage);
            }

            CollectionAssert.Contains(stages, LifeStage.Adult);
            CollectionAssert.Contains(stages, LifeStage.Elder);
            CollectionAssert.Contains(stages, LifeStage.Egg, "elder death leaves an egg");
        }

        [Test]
        public void Death_LeavesAnEggThatInheritsTalentFromTheBond()
        {
            creature.Stage = LifeStage.Elder;
            creature.Stats.Set(StatId.Obedience, 100f);
            creature.Stats.Set(StatId.Loyalty, 100f);
            creature.Stats.Set(StatId.Attack, 60f);
            creature.Fatigue = 50f;
            LifeSummary summary = default;
            lifecycle.Died += s => summary = s;

            lifecycle.Advance();

            Assert.AreEqual(LifeStage.Egg, creature.Stage);
            Assert.AreEqual(2, creature.Generation);
            Assert.AreEqual(rules.talentBase + rules.talentFromBond, creature.Talent, 1e-3f, "perfect bond gives the full bonus");
            Assert.AreEqual(rules.talentBase + rules.talentFromBond, summary.InheritedTalent, 1e-3f);
            Assert.AreEqual(10f, creature.Stats.Get(StatId.Attack), "stats reset for the new generation");
            Assert.AreEqual(0f, creature.Fatigue);
            Assert.AreEqual(0, creature.KnownCommands.Count);
        }

        [Test]
        public void Death_WithAWretchedBond_InheritsAlmostNothing()
        {
            creature.Stage = LifeStage.Elder;
            creature.Stats.Set(StatId.Obedience, 0f);
            creature.Stats.Set(StatId.Loyalty, 0f);

            lifecycle.Advance();

            Assert.AreEqual(rules.talentBase, creature.Talent, 1e-3f);
        }

        [Test]
        public void Egg_HatchesIntoTheHatchlingForm_KeepingItsInheritance()
        {
            creature.ResetAsEgg(1.4f);

            lifecycle.Advance();

            Assert.AreEqual(LifeStage.Juvenile, creature.Stage);
            Assert.AreSame(hatchling, creature.Species);
            Assert.AreEqual(1.4f, creature.Talent, 1e-3f, "talent carries across the generation");
            Assert.AreEqual(2, creature.Generation);

            Assert.IsNull(creature.ParentStats, "used up at hatching");
        }

        [Test]
        public void Hatchling_TakesAfterItsParent_StatByStat()
        {
            // The parent trained Attack to double its Defense before it died.
            creature.Stage = LifeStage.Elder;
            creature.Stats.Set(StatId.Attack, 60f);
            creature.Stats.Set(StatId.Defense, 30f);
            creature.Stats.Set(StatId.Obedience, 0f);
            creature.Stats.Set(StatId.Loyalty, 0f); // talent 1, to keep the numbers plain
            lifecycle.Advance(); // dies, leaving an egg
            Assert.AreEqual(60f, creature.ParentStats.Get(StatId.Attack), "the egg remembers its parent");

            lifecycle.Advance(); // hatches

            var baseStats = hatchling.CreateStats();
            float share = rules.parentGrowthShare * creature.Talent;
            float attack = creature.Stats.Get(StatId.Attack);
            float defense = creature.Stats.Get(StatId.Defense);
            Assert.AreEqual(baseStats.Get(StatId.Attack) + (60f - baseStats.Get(StatId.Attack)) * share, attack, 1e-3f);
            Assert.AreEqual(baseStats.Get(StatId.Defense) + (30f - baseStats.Get(StatId.Defense)) * share, defense, 1e-3f);
            Assert.Greater(attack - baseStats.Get(StatId.Attack), 2f * (defense - baseStats.Get(StatId.Defense)),
                "a hard-hitting parent passes down more Attack than Defense");
            Assert.AreEqual(baseStats.Get(StatId.Obedience), creature.Stats.Get(StatId.Obedience), "bond isn't inherited");
        }

        [Test]
        public void InheritedStats_GrowWithTalent_AndNeverFallBelowTheBase()
        {
            var baseStats = hatchling.CreateStats();
            var parent = baseStats.Clone();
            parent.Set(StatId.Attack, 50f);
            parent.Set(StatId.Speed, 0f); // weaker than a hatchling

            var plain = LifecycleSystem.InheritedStats(baseStats, parent, talent: 1f, growthShare: 0.25f);
            var gifted = LifecycleSystem.InheritedStats(baseStats, parent, talent: 2f, growthShare: 0.25f);

            Assert.Greater(gifted.Get(StatId.Attack), plain.Get(StatId.Attack));
            Assert.AreEqual(baseStats.Get(StatId.Speed), plain.Get(StatId.Speed), "a weak stat isn't passed down as a handicap");
            Assert.AreEqual(baseStats.Get(StatId.Attack), LifecycleSystem.InheritedStats(baseStats, null, 2f, 0.25f).Get(StatId.Attack), "no parent, no inheritance");
        }

        [Test]
        public void PlayerLevel_RisesWithXp()
        {
            player.AddXp(rules.xpPerLevel * 2 + 5, rules.xpPerLevel);

            Assert.AreEqual(3, player.Level);
            Assert.AreEqual(5, player.Xp);
        }

        // --- Helpers -----------------------------------------------------------------------

        T Make<T>() where T : ScriptableObject
        {
            var obj = ScriptableObject.CreateInstance<T>();
            created.Add(obj);
            return obj;
        }

        CreatureSpeciesDefinition Species(string name, LifeStage stage)
        {
            var species = Make<CreatureSpeciesDefinition>();
            species.name = name;
            var so = new UnityEditor.SerializedObject(species);
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("lifeStage").enumValueIndex = (int)stage;
            so.FindProperty("baseStats.attack").floatValue = 10f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return species;
        }

        EvolutionBranchDefinition Branch(string name, CreatureSpeciesDefinition result, bool fallback, params StatRequirement[] requirements)
        {
            var branch = Make<EvolutionBranchDefinition>();
            branch.name = name;
            branch.Init(result, fallback, "hint", requirements);
            return branch;
        }

        static void SetBranches(CreatureSpeciesDefinition species, params EvolutionBranchDefinition[] branches)
        {
            var so = new UnityEditor.SerializedObject(species);
            var list = so.FindProperty("branches");
            list.arraySize = branches.Length;
            for (int i = 0; i < branches.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = branches[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
