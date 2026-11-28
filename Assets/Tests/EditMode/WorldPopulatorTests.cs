using System.Collections.Generic;
using System.Linq;
using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using CreatureGame.World;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class WorldPopulatorTests
    {
        readonly List<Object> created = new();
        WorldMapDefinition map;
        CreatureSpeciesDefinition bramblet, thornling;
        ItemDefinition wood, stone;

        [SetUp]
        public void SetUp()
        {
            bramblet = Make<CreatureSpeciesDefinition>("Bramblet");
            thornling = Make<CreatureSpeciesDefinition>("Thornling");
            wood = Make<ItemDefinition>("Wood");
            stone = Make<ItemDefinition>("Stone");

            map = Make<WorldMapDefinition>("Meadow");
            map.Init(new Vector2(12f, 7f), new List<MapExit>(),
                new List<WildSpawn>
                {
                    new() { species = bramblet, weight = 3f, strength = 0.8f },
                    new() { species = thornling, weight = 1f, strength = 1.2f },
                },
                new Vector2Int(2, 4),
                new List<ChestLoot>
                {
                    new() { goods = wood, min = 2, max = 4, weight = 2f },
                    new() { goods = stone, min = 1, max = 1, weight = 1f },
                },
                new Vector2Int(1, 3), new Vector2Int(1, 2), bedChance: 1f);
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

        [Test]
        public void FirstVisit_PlacesChestsEnemiesAndBeds_WithinTheRules()
        {
            var state = new MapState { mapId = map.Id };

            Assert.IsTrue(WorldPopulator.Refresh(map, state, day: 3, new System.Random(1), trainerOnThisMap: true),
                "a map never generated fills in even with the trainer on it");

            Assert.AreEqual(3, state.generatedDay);
            Assert.That(state.chests.Count, Is.InRange(1, 3));
            Assert.That(state.enemies.Count, Is.InRange(2, 4));
            Assert.AreEqual(1, state.beds.Count, "bed chance 1");

            var inner = new Rect(-map.HalfExtents + Vector2.one * WorldPopulator.EdgeMargin,
                (map.HalfExtents - Vector2.one * WorldPopulator.EdgeMargin) * 2f);
            foreach (var chest in state.chests)
            {
                Assert.IsTrue(inner.Contains(chest.Position), $"chest at {chest.Position}");
                Assert.That(chest.loot.Count, Is.InRange(1, 2));
                foreach (var loot in chest.loot)
                {
                    Assert.That(loot.goodsId, Is.EqualTo("Wood").Or.EqualTo("Stone"));
                    if (loot.goodsId == "Wood")
                        Assert.That(loot.amount, Is.InRange(2, 4));
                    else
                        Assert.AreEqual(1, loot.amount);
                }
            }
            foreach (var enemy in state.enemies)
            {
                Assert.IsTrue(inner.Contains(enemy.Position), $"enemy at {enemy.Position}");
                Assert.AreEqual(map.Enemies[enemy.spawnIndex].species.Id, enemy.speciesId);
                Assert.AreEqual(map.Enemies[enemy.spawnIndex].strength * map.EnemyStrength, enemy.strength, 1e-4f);
                Assert.IsFalse(enemy.defeated);
            }
            Assert.AreEqual(state.enemies.Count, state.enemies.Select(e => e.id).Distinct().Count(), "ids are unique");

            foreach (MapEdge edge in System.Enum.GetValues(typeof(MapEdge)))
            {
                var arrival = ExitZone.OnEdge(edge, map.HalfExtents).arrival;
                foreach (var enemy in state.enemies)
                    Assert.GreaterOrEqual(Vector2.Distance(arrival, enemy.Position), WorldPopulator.EnemyClearance,
                        $"enemy too close to the {edge} entrance");
            }
        }

        [Test]
        public void TheSameDay_KeepsWhatsThere()
        {
            var state = new MapState { mapId = map.Id };
            WorldPopulator.Refresh(map, state, 3, new System.Random(1), false);
            state.chests[0].opened = true;
            var ids = state.enemies.Select(e => e.id).ToList();

            Assert.IsFalse(WorldPopulator.Refresh(map, state, 3, new System.Random(99), false));

            Assert.IsTrue(state.chests[0].opened);
            CollectionAssert.AreEqual(ids, state.enemies.Select(e => e.id));
        }

        [Test]
        public void ANewDay_RefreshesTheMap_WhenTheTrainerIsElsewhere()
        {
            var state = new MapState { mapId = map.Id };
            WorldPopulator.Refresh(map, state, 3, new System.Random(1), false);
            state.enemies[0].defeated = true;

            Assert.IsTrue(WorldPopulator.Refresh(map, state, 4, new System.Random(2), trainerOnThisMap: false));

            Assert.AreEqual(4, state.generatedDay);
            Assert.IsTrue(state.enemies.All(e => !e.defeated && e.id.Contains("-d4-")));
        }

        [Test]
        public void ANewDay_LeavesTheMapAlone_WhileTheTrainerIsOnIt()
        {
            var state = new MapState { mapId = map.Id };
            WorldPopulator.Refresh(map, state, 3, new System.Random(1), false);
            state.enemies[0].defeated = true;

            Assert.IsFalse(WorldPopulator.Refresh(map, state, 4, new System.Random(2), trainerOnThisMap: true));

            Assert.AreEqual(3, state.generatedDay);
            Assert.IsTrue(state.enemies[0].defeated);
        }

        [Test]
        public void TheSameSeed_GivesTheSameMap()
        {
            var a = new MapState { mapId = map.Id };
            var b = new MapState { mapId = map.Id };
            WorldPopulator.Generate(map, a, 5, new System.Random(42));
            WorldPopulator.Generate(map, b, 5, new System.Random(42));

            Assert.AreEqual(SaveService.ToJson(new SaveData { world = new WorldState { maps = { a } } }),
                SaveService.ToJson(new SaveData { world = new WorldState { maps = { b } } }));
        }

        [Test]
        public void WorldState_SurvivesASaveAndLoad()
        {
            var world = new WorldState();
            var state = world.For(map.Id);
            WorldPopulator.Generate(map, state, 7, new System.Random(3));
            state.chests[0].opened = true;
            state.enemies[0].defeated = true;
            var clock = new GameClock(1200f);

            string json = SaveService.ToJson(SaveService.Capture(clock, CreatureState.Create(null, "Pip"), new PlayerProgress(), null, world));
            var loadedWorld = new WorldState();
            SaveService.Restore(SaveService.FromJson(json), new GameClock(1200f), CreatureState.Create(null, "x"), new PlayerProgress(),
                null, ScriptableObject.CreateInstance<ContentRegistry>(), loadedWorld);

            var loaded = loadedWorld.For(map.Id);
            Assert.AreEqual(7, loaded.generatedDay);
            Assert.AreEqual(state.chests.Count, loaded.chests.Count);
            Assert.IsTrue(loaded.chests[0].opened);
            Assert.IsTrue(loaded.enemies[0].defeated);
            Assert.AreEqual(state.enemies[0].Position, loaded.enemies[0].Position);
            Assert.AreEqual(state.chests[0].loot[0].goodsId, loaded.chests[0].loot[0].goodsId);
        }

        [Test]
        public void AnOldSaveWithNoWorld_LoadsAnEmptyWorld()
        {
            var world = new WorldState();
            world.For("Meadow").generatedDay = 2;
            var old = SaveService.FromJson("{\"version\":5,\"day\":3,\"creature\":{\"name\":\"Pip\"}}");

            SaveService.Restore(old, new GameClock(1200f), CreatureState.Create(null, "x"), new PlayerProgress(),
                null, ScriptableObject.CreateInstance<ContentRegistry>(), world);

            CollectionAssert.IsEmpty(world.maps);
        }
    }
}
