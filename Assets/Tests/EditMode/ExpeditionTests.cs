using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.World;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class ExpeditionTests
    {
        readonly List<Object> created = new();
        ExpeditionZoneDefinition zone;
        CreatureSpeciesDefinition dayCreature, nightCreature;
        ItemDefinition wood, moonstone;
        ResourceNodeDefinition deadwood, moonbloom;

        [SetUp]
        public void SetUp()
        {
            dayCreature = Definition<CreatureSpeciesDefinition>("Bramblet", "bramblet");
            nightCreature = Definition<CreatureSpeciesDefinition>("Nightthorn", "nightthorn");
            wood = Definition<ItemDefinition>("Wood", "wood");
            moonstone = Definition<ItemDefinition>("Moonstone", "moonstone");

            deadwood = Definition<ResourceNodeDefinition>("Deadwood", "deadwood");
            deadwood.Init(TimeOfDayAvailability.Always, new[] { new ItemAmount { item = wood, amount = 2 } }, 0.5f);
            moonbloom = Definition<ResourceNodeDefinition>("Moonbloom", "moonbloom");
            moonbloom.Init(TimeOfDayAvailability.NightOnly, new[] { new ItemAmount { item = moonstone, amount = 1 } }, 0.5f);

            zone = Definition<ExpeditionZoneDefinition>("Thicket", "thicket");
            zone.Init(
                requiredPlayerLevel: 2,
                day: new List<WildSpawn> { Spawn(dayCreature, 1f, 1f, wood, 2) },
                night: new List<WildSpawn> { Spawn(nightCreature, 1f, 1.5f, moonstone, 1) },
                nodes: new List<ResourceNodeDefinition> { deadwood, moonbloom });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        [Test]
        public void Zones_AreGatedByTrainerLevel()
        {
            var player = new PlayerProgress();
            Assert.IsFalse(zone.IsOpenTo(player));

            player.AddXp(100, 100); // level 2
            Assert.IsTrue(zone.IsOpenTo(player));
        }

        [Test]
        public void NightBringsDifferentCreaturesAndDifferentFinds()
        {
            Assert.AreSame(dayCreature, zone.EncountersFor(night: false)[0].species);
            Assert.AreSame(nightCreature, zone.EncountersFor(night: true)[0].species);

            CollectionAssert.AreEquivalent(new[] { deadwood }, zone.NodesFor(night: false));
            CollectionAssert.AreEquivalent(new[] { deadwood, moonbloom }, zone.NodesFor(night: true));
        }

        [Test]
        public void EncounterPicking_FollowsTheWeights()
        {
            var table = new List<WildSpawn> { Spawn(dayCreature, 3f, 1f, wood, 1), Spawn(nightCreature, 1f, 1f, wood, 1) };

            int first = 0;
            const int samples = 1000;
            for (int i = 0; i < samples; i++)
                if (ExpeditionRules.PickEncounter(table, (i + 0.5f) / samples)?.species == dayCreature)
                    first++;

            Assert.AreEqual(0.75f, first / (float)samples, 0.01f);
        }

        [Test]
        public void EmptyTable_YieldsNoEncounter()
        {
            Assert.IsNull(ExpeditionRules.PickEncounter(new List<WildSpawn>(), 0.5f));
        }

        [Test]
        public void WildCreatures_GetTougherWithDepthAndAtNight()
        {
            var spawn = Spawn(dayCreature, 1f, 1f, wood, 1);

            float shallow = ExpeditionRules.Strength(spawn, zone, depth: 0, night: false);
            float deep = ExpeditionRules.Strength(spawn, zone, depth: 3, night: false);
            float deepAtNight = ExpeditionRules.Strength(spawn, zone, depth: 3, night: true);

            Assert.AreEqual(1f, shallow, 1e-3f);
            Assert.Greater(deep, shallow);
            Assert.Greater(deepAtNight, deep);
        }

        [Test]
        public void LootAndTheWalkHome_BothGrowWithDepth()
        {
            Assert.Greater(ExpeditionRules.LootAmount(2, zone, depth: 3), ExpeditionRules.LootAmount(2, zone, depth: 0));
            Assert.Greater(ExpeditionRules.HoursHome(zone, depth: 3), ExpeditionRules.HoursHome(zone, depth: 0));
        }

        [Test]
        public void LootGoesIntoTheBaseStores()
        {
            var stock = new Inventory();
            var report = new List<string>();

            ExpeditionRules.GrantLoot(stock, new[] { new ItemAmount { item = wood, amount = 2 } }, zone, depth: 0, report);

            Assert.AreEqual(2, stock.Count(wood));
            Assert.AreEqual(1, report.Count);
            StringAssert.Contains("Wood", report[0]);
        }

        [Test]
        public void FoodDrops_AreRolledOneByOne()
        {
            var berry = Definition<Care.FoodItemDefinition>("Sweet Berry", "sweet-berry");
            var meat = Definition<Care.FoodItemDefinition>("Meat Chunk", "meat-chunk");
            var drops = new[]
            {
                new FoodDrop { food = berry, amount = 1, chance = 0.6f },
                new FoodDrop { food = meat, amount = 2, chance = 0.2f },
            };
            var stock = new Inventory();
            var report = new List<string>();

            // A roll of 0.5 lands under the berry's 60% but over the meat's 20%.
            ExpeditionRules.GrantFood(stock, drops, zone, depth: 0, () => 0.5f, report);
            Assert.AreEqual(1, stock.Count(berry));
            Assert.AreEqual(0, stock.Count(meat));
            Assert.AreEqual(1, report.Count);

            ExpeditionRules.GrantFood(stock, drops, zone, depth: 0, () => 0.1f);
            Assert.AreEqual(2, stock.Count(berry));
            Assert.AreEqual(2, stock.Count(meat), "a lucky roll gets both");
        }

        static WildSpawn Spawn(CreatureSpeciesDefinition species, float weight, float strength, ItemDefinition loot, int amount) => new()
        {
            species = species,
            weight = weight,
            strength = strength,
            loot = new[] { new ItemAmount { item = loot, amount = amount } },
        };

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
    }
}
