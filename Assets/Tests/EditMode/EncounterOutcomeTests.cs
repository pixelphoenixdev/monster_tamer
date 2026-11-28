using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using CreatureGame.World;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class EncounterOutcomeTests
    {
        readonly List<Object> created = new();
        WorldMapDefinition map;
        ItemDefinition wood;
        FoodItemDefinition berry;
        LifecycleRules lifecycle;
        CareRules care;
        WorldState world;
        Encounter encounter;

        [SetUp]
        public void SetUp()
        {
            wood = Make<ItemDefinition>("Wood");
            berry = Make<FoodItemDefinition>("Berry");
            var species = Make<CreatureSpeciesDefinition>("Bramblet");
            lifecycle = Make<LifecycleRules>("Lifecycle");
            care = Make<CareRules>("Care");

            map = Make<WorldMapDefinition>("Meadow");
            map.Init(new Vector2(12f, 7f), new List<MapExit>(),
                new List<WildSpawn>
                {
                    new()
                    {
                        species = species, weight = 1f, strength = 1f,
                        loot = new[] { new ItemAmount { item = wood, amount = 2 } },
                        food = new[] { new FoodDrop { food = berry, amount = 1, chance = 0.5f } },
                    },
                },
                new Vector2Int(1, 1), new List<ChestLoot>(), Vector2Int.zero, Vector2Int.one, 0f);

            world = new WorldState();
            WorldPopulator.Generate(map, world.For(map.Id), 1, new System.Random(1));
            encounter = Encounter.From(map.Id, world.For(map.Id).enemies[0], new Vector2(1f, 2f));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        T Make<T>(string name) where T : ScriptableObject
        {
            var obj = ScriptableObject.CreateInstance<T>();
            obj.name = name;
            created.Add(obj);
            return obj;
        }

        HomeBase Home() => new(new GameClock(1200f), Make<BaseRules>("BaseRules"), Make<ContentRegistry>("Registry"));

        static int TotalXp(PlayerProgress player, LifecycleRules rules) => (player.Level - 1) * rules.xpPerLevel + player.Xp;

        [Test]
        public void Winning_TakesTheEnemyOffTheMap_AndPaysLootAndXp()
        {
            var stock = new Inventory();
            var player = new PlayerProgress();

            var found = EncounterOutcome.ApplyWin(encounter, world, map, stock, player, lifecycle, () => 0f);

            Assert.IsTrue(world.For(map.Id).Enemy(encounter.enemyId).defeated);
            Assert.AreEqual(2, stock.Count(wood));
            Assert.AreEqual(1, stock.Count(berry), "a roll under the chance drops the food");
            CollectionAssert.AreEquivalent(new[] { "2 x Wood", "1 x Berry" }, found);
            Assert.AreEqual(lifecycle.xpPerWorldWin, TotalXp(player, lifecycle));
        }

        [Test]
        public void Winning_WithAnUnluckyRoll_DropsNoFood()
        {
            var stock = new Inventory();

            EncounterOutcome.ApplyWin(encounter, world, map, stock, new PlayerProgress(), lifecycle, () => 0.9f);

            Assert.AreEqual(2, stock.Count(wood));
            Assert.AreEqual(0, stock.Count(berry));
        }

        [Test]
        public void Catching_TakesTheEnemyOffTheMap_WithNoLoot()
        {
            EncounterOutcome.ApplyCaptured(encounter, world);

            Assert.IsTrue(world.For(map.Id).Enemy(encounter.enemyId).defeated);
        }

        [Test]
        public void Losing_CostsThePurse_50Loyalty_AndLeavesTheCreatureInjured()
        {
            var home = Home();
            int purse = home.Coins;
            Assert.Greater(purse, 0);
            var creature = CreatureState.Create(null, "Pip");
            creature.Stats.Set(StatId.Loyalty, 80f);

            int lost = EncounterOutcome.ApplyLoss(home, creature, care);

            Assert.AreEqual(purse, lost);
            Assert.AreEqual(0, home.Coins);
            Assert.AreEqual(30f, creature.Stats.Get(StatId.Loyalty), 1e-3f);
            Assert.IsTrue(creature.IsInjured);
        }

        [Test]
        public void Losing_CantTakeLoyaltyBelowZero()
        {
            var creature = CreatureState.Create(null, "Pip");
            creature.Stats.Set(StatId.Loyalty, 20f);

            EncounterOutcome.ApplyLoss(Home(), creature, care);

            Assert.AreEqual(0f, creature.Stats.Get(StatId.Loyalty), 1e-3f);
        }
    }
}
