using System.Collections.Generic;
using System.IO;
using CreatureGame.Base;
using CreatureGame.Battle;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class SaveServiceTests
    {
        readonly List<Object> created = new();
        ContentRegistry registry;
        CreatureSpeciesDefinition species;
        CommandDefinition command;
        SkillDefinition skill;
        string path;

        [SetUp]
        public void SetUp()
        {
            species = Make<CreatureSpeciesDefinition>("Riptide", "riptide");
            command = Make<CommandDefinition>("Attack", "attack");
            skill = Make<SkillDefinition>("Tidal Slam", "tidal-slam");

            registry = ScriptableObject.CreateInstance<ContentRegistry>();
            created.Add(registry);
            var so = new UnityEditor.SerializedObject(registry);
            Fill(so.FindProperty("species"), species);
            Fill(so.FindProperty("commands"), command);
            Fill(so.FindProperty("skills"), skill);
            so.ApplyModifiedPropertiesWithoutUndo();

            path = Path.Combine(Path.GetTempPath(), "creature-save-test.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(path))
                File.Delete(path);
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        [Test]
        public void SaveAndLoad_RestoresTheWholeRun()
        {
            var clock = new GameClock(1200f, day: 4, hour: 17.5f);
            var creature = CreatureState.Create(species, "Pip");
            var player = new PlayerProgress();
            player.AddXp(150, 100);

            creature.Stage = LifeStage.Elder;
            creature.AgeDays = 9;
            creature.DayOfStage = 2;
            creature.Generation = 3;
            creature.BattlesFought = 5;
            creature.Talent = 1.35f;
            creature.Fullness = 42f;
            creature.Fatigue = 18f;
            creature.Sleepiness = 63f;
            creature.IsInjured = true;
            creature.HpFraction = 0.75f;
            creature.AddNutrient(Nutrient.Protein, 30f);
            creature.Stats.Set(StatId.Attack, 44f);
            creature.Stats.SetMastery("attack", 12f);
            creature.AddBuff(new ActiveBuff { stat = StatId.Attack, amount = 3f, expiresAtHour = 99f, source = "Meat Chunk" });
            creature.AddWellness(new WellnessEffect { kind = WellnessKind.EarlyRiser, expiresAtHour = 101f });
            creature.Learn(command);
            creature.LearnSkill(skill);
            creature.ToggleEquipped(skill);

            string json = SaveService.ToJson(SaveService.Capture(clock, creature, player));

            // Load into a fresh run, as a restart would.
            var loadedClock = new GameClock(1200f);
            var loaded = CreatureState.Create(null, "wrong");
            var loadedPlayer = new PlayerProgress();
            SaveService.Restore(SaveService.FromJson(json), loadedClock, loaded, loadedPlayer, registry);

            Assert.AreEqual(4, loadedClock.Day);
            Assert.AreEqual(17.5f, loadedClock.Hour, 1e-3f);
            Assert.AreEqual(2, loadedPlayer.Level);
            Assert.AreEqual(50, loadedPlayer.Xp);

            Assert.AreEqual("Pip", loaded.Name);
            Assert.AreSame(species, loaded.Species);
            Assert.AreEqual(LifeStage.Elder, loaded.Stage);
            Assert.AreEqual(9, loaded.AgeDays);
            Assert.AreEqual(3, loaded.Generation);
            Assert.AreEqual(5, loaded.BattlesFought);
            Assert.AreEqual(1.35f, loaded.Talent, 1e-3f);
            Assert.AreEqual(42f, loaded.Fullness, 1e-3f);
            Assert.AreEqual(63f, loaded.Sleepiness, 1e-3f);
            Assert.IsTrue(loaded.IsInjured);
            Assert.AreEqual(0.75f, loaded.HpFraction, 1e-3f);
            Assert.AreEqual(30f, loaded.GetNutrient(Nutrient.Protein), 1e-3f);
            Assert.AreEqual(44f, loaded.Stats.Get(StatId.Attack), 1e-3f);
            Assert.AreEqual(12f, loaded.Stats.GetMastery("attack"), 1e-3f);
            Assert.AreEqual(3f, loaded.BuffTotal(StatId.Attack), 1e-3f);
            Assert.AreEqual(1, loaded.Wellness.Count);
            Assert.AreEqual(WellnessKind.EarlyRiser, loaded.Wellness[0].kind);
            Assert.AreEqual(101f, loaded.Wellness[0].expiresAtHour, 1e-3f);
            CollectionAssert.AreEqual(new[] { command }, loaded.KnownCommands);
            CollectionAssert.AreEqual(new[] { skill }, loaded.EquippedSkills);
        }

        [Test]
        public void SaveAndLoad_SurvivesAFullGenerationCycle()
        {
            // Project plan §4 epic 6: raise → die → hatch → reload.
            var rules = ScriptableObject.CreateInstance<LifecycleRules>();
            created.Add(rules);
            rules.hatchlingSpecies = species;
            var clock = new GameClock(1200f);
            var creature = CreatureState.Create(species, "Pip");
            var player = new PlayerProgress();
            var lifecycle = new LifecycleSystem(creature, clock, rules, player);

            creature.Stage = LifeStage.Elder;
            creature.Stats.Set(StatId.Obedience, 80f);
            creature.Stats.Set(StatId.Loyalty, 80f);
            lifecycle.Advance();               // dies, leaving an egg
            Assert.AreEqual(LifeStage.Egg, creature.Stage);
            lifecycle.Advance();               // the egg hatches
            float talent = creature.Talent;
            lifecycle.Dispose();

            SaveService.SaveToFile(SaveService.Capture(clock, creature, player), path);
            Assert.IsTrue(SaveService.TryLoadFromFile(out var data, path));

            var loaded = CreatureState.Create(null, "wrong");
            SaveService.Restore(data, new GameClock(1200f), loaded, new PlayerProgress(), registry);

            Assert.AreEqual(2, loaded.Generation);
            Assert.AreEqual(LifeStage.Juvenile, loaded.Stage);
            Assert.AreEqual(talent, loaded.Talent, 1e-3f);
        }

        [Test]
        public void AnEggKeepsItsParentsStats_ThroughASaveAndLoad()
        {
            var creature = CreatureState.Create(species, "Pip");
            creature.Stats.Set(StatId.Attack, 77f);
            creature.ResetAsEgg(1.2f);

            SaveService.SaveToFile(SaveService.Capture(new GameClock(1200f), creature, new PlayerProgress()), path);
            Assert.IsTrue(SaveService.TryLoadFromFile(out var data, path));
            var loaded = CreatureState.Create(null, "wrong");
            SaveService.Restore(data, new GameClock(1200f), loaded, new PlayerProgress(), registry);

            Assert.IsNotNull(loaded.ParentStats, "the hatchling will still take after its parent");
            Assert.AreEqual(77f, loaded.ParentStats.Get(StatId.Attack), 1e-3f);
        }

        [Test]
        public void LoadingFromAMissingFile_ReportsFailure()
        {
            Assert.IsFalse(SaveService.TryLoadFromFile(out _, Path.Combine(Path.GetTempPath(), "does-not-exist.json")));
        }

        [Test]
        public void OlderSaves_AreBroughtUpToTheCurrentVersion()
        {
            var data = SaveService.FromJson("{\"version\":0,\"day\":2,\"creature\":{\"name\":\"Old\"}}");

            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            Assert.AreEqual(2, data.day);
        }

        [Test]
        public void AVersion5Save_LoadsWideAwake()
        {
            var old = SaveService.FromJson("{\"version\":5,\"day\":3,\"creature\":{\"name\":\"Pip\",\"fatigue\":40}}");
            var loaded = CreatureState.Create(null, "wrong");
            loaded.Sleepiness = 90f;
            SaveService.Restore(old, new GameClock(1200f), loaded, new PlayerProgress(), registry);

            Assert.AreEqual(SaveData.CurrentVersion, old.version);
            Assert.AreEqual(0f, loaded.Sleepiness, 1e-3f);
            Assert.AreEqual(40f, loaded.Fatigue, 1e-3f);
        }

        [Test]
        public void ASaveFromBeforeTheBaseExisted_LeavesTheBaseAlone()
        {
            var rules = ScriptableObject.CreateInstance<BaseRules>();
            created.Add(rules);
            var clock = new GameClock(1200f);
            var home = new HomeBase(clock, rules, registry);
            home.Stock.Add(species, 0); // no-op, just to be explicit that stock starts empty
            int plots = home.Plots.Count;

            var old = SaveService.FromJson("{\"version\":1,\"day\":3,\"creature\":{\"name\":\"Pip\"}}");
            SaveService.Restore(old, clock, CreatureState.Create(null, "Pip"), new PlayerProgress(), home, registry);

            Assert.AreEqual(plots, home.Plots.Count, "an old save must not wipe the new base");
            home.Dispose();
        }

        T Make<T>(string displayName, string id) where T : GameDefinition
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

        static void Fill(UnityEditor.SerializedProperty list, Object item)
        {
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = item;
        }
    }
}
