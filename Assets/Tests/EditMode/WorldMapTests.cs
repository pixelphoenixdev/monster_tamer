using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Overworld;
using CreatureGame.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class WorldMapTests
    {
        readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        WorldMapDefinition Map(string name)
        {
            var map = ScriptableObject.CreateInstance<WorldMapDefinition>();
            map.name = name;
            created.Add(map);
            return map;
        }

        static void Wire(WorldMapDefinition map, params MapExit[] exits) =>
            map.Init(new Vector2(10f, 6f), new List<MapExit>(exits), new List<WildSpawn>(), Vector2Int.zero,
                new List<ChestLoot>(), Vector2Int.zero, Vector2Int.one, 0f);

        [Test]
        public void ConnectedMaps_HaveNoProblems()
        {
            var a = Map("A");
            var b = Map("B");
            Wire(a, new MapExit { edge = MapEdge.West, target = null }, new MapExit { edge = MapEdge.East, target = b, arriveAt = MapEdge.West });
            Wire(b, new MapExit { edge = MapEdge.West, target = a, arriveAt = MapEdge.East });

            CollectionAssert.IsEmpty(WorldMapChecks.FindProblems(new[] { a, b }));
        }

        [Test]
        public void AOneWayExit_IsAProblem()
        {
            var a = Map("A");
            var b = Map("B");
            Wire(a, new MapExit { edge = MapEdge.East, target = b, arriveAt = MapEdge.West });
            Wire(b);

            var problems = WorldMapChecks.FindProblems(new[] { a, b });

            Assert.AreEqual(1, problems.Count);
            StringAssert.Contains("no exit on its West edge", problems[0]);
        }

        [Test]
        public void AnExitThatComesBackSomewhereElse_IsAProblem()
        {
            var a = Map("A");
            var b = Map("B");
            Wire(a, new MapExit { edge = MapEdge.East, target = b, arriveAt = MapEdge.West });
            Wire(b, new MapExit { edge = MapEdge.West, target = a, arriveAt = MapEdge.North });

            CollectionAssert.IsNotEmpty(WorldMapChecks.FindProblems(new[] { a, b }));
        }

        [Test]
        public void TheAuthoredMaps_AreAllConnectedAndComplete()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>("Assets/ScriptableObjects/ContentRegistry.asset");
            Assert.IsNotNull(registry);
            Assert.GreaterOrEqual(registry.Maps.Count, 7);

            CollectionAssert.IsEmpty(WorldMapChecks.FindProblems(registry.Maps));

            bool anyWayHome = false, anyNorth = false, anySouth = false;
            foreach (var map in registry.Maps)
            {
                Assert.AreSame(map, registry.Get<WorldMapDefinition>(map.Id), "maps resolve by id for saves");
                foreach (var exit in map.Exits)
                {
                    anyWayHome |= exit.target == null;
                    anyNorth |= exit.edge == MapEdge.North;
                    anySouth |= exit.edge == MapEdge.South;
                }
            }
            Assert.IsTrue(anyWayHome, "some map leads back to the base");
            Assert.IsTrue(anyNorth && anySouth, "the world goes up and down, not just east");
        }
    }
}
