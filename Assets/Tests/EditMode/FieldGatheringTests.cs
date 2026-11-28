using System.Collections.Generic;
using System.Linq;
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
    /// <summary>Trees, boulders, scrap piles and berry bushes, and the party skills that unlock them.</summary>
    public class FieldGatheringTests
    {
        readonly List<Object> created = new();
        WorldMapDefinition map;
        BaseRules rules;
        ItemDefinition wood, stone, potion;
        FoodItemDefinition berry;
        JobDefinition lumbering, mining, scavenging;

        [SetUp]
        public void SetUp()
        {
            wood = Make<ItemDefinition>("Wood");
            stone = Make<ItemDefinition>("Stone");
            potion = Make<ItemDefinition>("Potion");
            berry = Make<FoodItemDefinition>("Berry");

            map = Make<WorldMapDefinition>("Meadow");
            map.Init(new Vector2(12f, 7f), new List<MapExit>(), new List<WildSpawn>(), Vector2Int.zero,
                new List<ChestLoot>
                {
                    new() { goods = wood, min = 1, max = 1, weight = 9f },  // common
                    new() { goods = potion, min = 1, max = 1, weight = 1f }, // rare
                },
                new Vector2Int(1, 1), new Vector2Int(1, 2), bedChance: 0f);
            map.SetNodeCounts(new Vector2Int(2, 2), new Vector2Int(1, 1), new Vector2Int(1, 1), new Vector2Int(3, 3));

            rules = Make<BaseRules>("Rules");
            rules.treeYield = wood;
            rules.boulderYield = stone;
            rules.bushYield = berry;

            lumbering = Job(WorkKind.Lumbering);
            mining = Job(WorkKind.Mining);
            scavenging = Job(WorkKind.Scavenging);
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

        JobDefinition Job(WorkKind kind)
        {
            var job = Make<JobDefinition>(kind.ToString());
            job.Init(kind, "", new ItemAmount[0], null, 0);
            return job;
        }

        CreatureSpeciesDefinition Species(string name, params (JobDefinition job, int rank)[] skills)
        {
            var species = Make<CreatureSpeciesDefinition>(name);
            var so = new UnityEditor.SerializedObject(species);
            var list = so.FindProperty("workSuitability");
            list.arraySize = skills.Length;
            for (int i = 0; i < skills.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("job").objectReferenceValue = skills[i].job;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("rank").intValue = skills[i].rank;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return species;
        }

        // --- Placing them ------------------------------------------------------------------------

        [Test]
        public void EachDay_TheMapGetsItsTreesBouldersScrapAndBushes()
        {
            var state = new MapState { mapId = map.Id };

            WorldPopulator.Generate(map, state, 3, new System.Random(1));

            Assert.AreEqual(2, state.nodes.Count(n => n.kind == FieldNodeKind.Tree));
            Assert.AreEqual(1, state.nodes.Count(n => n.kind == FieldNodeKind.Boulder));
            Assert.AreEqual(1, state.nodes.Count(n => n.kind == FieldNodeKind.ScrapPile));
            Assert.AreEqual(3, state.nodes.Count(n => n.kind == FieldNodeKind.BerryBush));
            Assert.IsTrue(state.nodes.All(n => !n.used && n.id.Contains("-d3-")));
            Assert.AreEqual(state.nodes.Count, state.nodes.Select(n => n.id).Distinct().Count(), "ids are unique");

            state.nodes[0].used = true;
            WorldPopulator.Generate(map, state, 4, new System.Random(2));
            Assert.IsTrue(state.nodes.All(n => !n.used), "they're back the next day");
        }

        [Test]
        public void UsedNodes_SurviveASaveAndLoad()
        {
            var world = new WorldState();
            var state = world.For(map.Id);
            WorldPopulator.Generate(map, state, 7, new System.Random(3));
            state.nodes[0].used = true;

            string json = SaveService.ToJson(SaveService.Capture(new GameClock(1200f), CreatureState.Create(null, "Pip"), new PlayerProgress(), null, world));
            var loaded = new WorldState();
            SaveService.Restore(SaveService.FromJson(json), new GameClock(1200f), CreatureState.Create(null, "x"), new PlayerProgress(),
                null, ScriptableObject.CreateInstance<ContentRegistry>(), loaded);

            var nodes = loaded.For(map.Id).nodes;
            Assert.AreEqual(state.nodes.Count, nodes.Count);
            Assert.IsTrue(nodes[0].used);
            Assert.AreEqual(state.nodes[0].kind, nodes[0].kind);
            Assert.AreEqual(state.nodes[0].Position, nodes[0].Position);
        }

        // --- Who can use them ---------------------------------------------------------------------

        [TestCase(FieldNodeKind.Tree, WorkKind.Lumbering)]
        [TestCase(FieldNodeKind.Boulder, WorkKind.Mining)]
        [TestCase(FieldNodeKind.ScrapPile, WorkKind.Scavenging)]
        [TestCase(FieldNodeKind.BerryBush, WorkKind.Foraging)]
        public void EachKindOfNode_NeedsItsSkill(FieldNodeKind kind, WorkKind skill) =>
            Assert.AreEqual(skill, FieldNode.SkillFor(kind));

        [Test]
        public void PartySkills_TakeTheBestOfTheCreatureAndTheCompanion()
        {
            var main = CreatureState.Create(Species("Pipling", (lumbering, 1)), "Pip");
            var companion = new BaseCreature("Moley", Species("Cindermole", (mining, 3), (lumbering, 2)));

            Assert.AreEqual((1, "Pip"), PartySkills.Best(main, null, WorkKind.Lumbering), "the creature's own skill counts");
            Assert.AreEqual((0, (string)null), PartySkills.Best(main, null, WorkKind.Mining), "nobody can mine");
            Assert.AreEqual((3, "Moley"), PartySkills.Best(main, companion, WorkKind.Mining));
            Assert.AreEqual((2, "Moley"), PartySkills.Best(main, companion, WorkKind.Lumbering), "the better of the two");
        }

        [Test]
        public void ASleepingCreature_CantLendAHand()
        {
            var main = CreatureState.Create(Species("Pipling", (lumbering, 2)), "Pip");
            main.IsAsleep = true;

            Assert.AreEqual(0, PartySkills.Best(main, null, WorkKind.Lumbering).rank);
        }

        // --- What they give -----------------------------------------------------------------------

        [Test]
        public void WithoutTheSkill_ANodeGivesNothing_AndStaysThere()
        {
            var node = new FieldNodeState { kind = FieldNodeKind.Tree };
            var stock = new Inventory();

            CollectionAssert.IsEmpty(FieldNode.Gather(node, rank: 0, map, rules, stock, new System.Random(1)));

            Assert.IsFalse(node.used);
            Assert.AreEqual(0, stock.Count(wood));
        }

        [TestCase(FieldNodeKind.Tree, "Wood")]
        [TestCase(FieldNodeKind.Boulder, "Stone")]
        [TestCase(FieldNodeKind.BerryBush, "Berry")]
        public void ANode_GivesItsYield_IntoTheStores_Once(FieldNodeKind kind, string goods)
        {
            var node = new FieldNodeState { kind = kind };
            var stock = new Inventory();

            var found = FieldNode.Gather(node, rank: 1, map, rules, stock, new System.Random(1));

            Assert.AreEqual(1, found.Count);
            StringAssert.EndsWith(goods, found[0]);
            Assert.IsTrue(node.used);
            int got = stock.Counts.Values.Sum();
            Assert.That(got, Is.InRange(2, 3), "rank 1: 2-3");

            CollectionAssert.IsEmpty(FieldNode.Gather(node, 1, map, rules, stock, new System.Random(2)), "used up for today");
            Assert.AreEqual(got, stock.Counts.Values.Sum());
        }

        [Test]
        public void ABetterRank_GathersMore()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                int novice = FieldNode.Roll(FieldNodeKind.Tree, 1, map, rules, new System.Random(seed)).Sum(f => f.amount);
                int master = FieldNode.Roll(FieldNodeKind.Tree, 3, map, rules, new System.Random(seed)).Sum(f => f.amount);
                Assert.Greater(master, novice);
            }
        }

        [Test]
        public void AScrapPile_GivesMoreThanAnyChest_AndRareFindsMoreOften()
        {
            const int piles = 400;
            int finds = 0, rare = 0, picks = 0;
            var rng = new System.Random(5);
            for (int i = 0; i < piles; i++)
            {
                var found = FieldNode.Roll(FieldNodeKind.ScrapPile, 1, map, rules, rng);
                finds += found.Sum(f => f.amount);
                rare += found.Where(f => f.goods == potion).Sum(f => f.amount);
                picks += found.Sum(f => f.amount);
            }

            // A chest here holds at most 2 things (1 each); a rank-1 scrap pile makes 2 + 1 + 1 = 4 picks.
            Assert.AreEqual(4f, finds / (float)piles, 1e-3f);
            // A chest picks the potion 1 time in 10; scrap evens that out (bias 0.5: 1 in 4).
            Assert.AreEqual(0.25f, rare / (float)picks, 0.05f);
        }

        [Test]
        public void ABetterScavenger_FindsMoreInScrap()
        {
            int novice = FieldNode.Roll(FieldNodeKind.ScrapPile, 1, map, rules, new System.Random(9)).Sum(f => f.amount);
            int master = FieldNode.Roll(FieldNodeKind.ScrapPile, 3, map, rules, new System.Random(9)).Sum(f => f.amount);

            Assert.Greater(master, novice);
        }
    }
}
