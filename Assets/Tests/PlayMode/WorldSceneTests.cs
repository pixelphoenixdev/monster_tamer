using System;
using System.Collections;
using System.IO;
using System.Linq;
using CreatureGame.Core;
using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    /// <summary>Loads the real World and Base scenes, with the save pointed at a throwaway file.</summary>
    public class WorldSceneTests
    {
        string saveDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.runInBackground = true;
            saveDirectory = Path.Combine(Path.GetTempPath(), $"creature-world-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = saveDirectory;
            OverworldEnemy.FreezeAll = true; // these tests aren't about being chased
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ChoicePrompt.Cancel();
            if (GameSession.Instance != null)
                UnityEngine.Object.Destroy(GameSession.Instance.gameObject);
            yield return null;
            SaveService.DirectoryOverride = SaveIsolation.Directory; // never null mid-run: see SaveIsolation
            OverworldEnemy.FreezeAll = false;
            if (Directory.Exists(saveDirectory))
                Directory.Delete(saveDirectory, recursive: true);
        }

        /// <summary>Waits until the World scene has drawn the given map (or any map, if null).</summary>
        public static IEnumerator WaitForMap(string mapId = null, float timeout = 10f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                var world = WorldMapController.Current;
                if (world != null && world.Map != null && (mapId == null || world.Map.Id == mapId))
                    yield break;
                yield return null;
            }
            Assert.Fail($"The World scene never showed map {mapId ?? "(any)"}");
        }

        static void AssertDrawnFromState(WorldMapController world)
        {
            var state = world.State;
            Assert.AreEqual(GameSession.Instance.Clock.Day, state.generatedDay, "generated for today");
            Assert.AreEqual(state.chests.Count, world.ChestObjects.Count, "chests");
            Assert.AreEqual(state.enemies.Count(e => !e.defeated), world.EnemyObjects.Count, "enemies");
            Assert.AreEqual(state.beds.Count, world.BedObjects.Count, "beds");
            Assert.AreEqual(world.Map.Exits.Count, world.Exits.Count, "exits");
            Assert.That(state.enemies.Count, Is.InRange(world.Map.EnemyCount.x, world.Map.EnemyCount.y));
        }

        [UnityTest]
        public IEnumerator WorldScene_DrawsTheMapFromTodaysState()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap();

            var world = WorldMapController.Current;
            Assert.AreEqual("Meadow", world.Map.Id, "played directly, it falls back to the Meadow");
            Assert.AreSame(world.State, GameSession.Instance.World.For("Meadow"), "the drawing and the saved state agree");
            AssertDrawnFromState(world);

            var arrival = ExitZone.OnEdge(MapEdge.West, world.Map.HalfExtents).arrival;
            Assert.AreEqual(arrival.x, world.Trainer.Position.x, 1e-3f, "arrives at the west edge by default");
        }

        /// <summary>Waits until the Base scene is up and its gate has placed the trainer.</summary>
        public static IEnumerator WaitForBase(float timeout = 10f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name == SceneNames.Base && PlayerCharacter.Current != null)
                {
                    yield return null; // let Start run
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail("The Base scene never loaded");
        }

        /// <summary>Walks the trainer into an exit, as the player would.</summary>
        public static void StepInto(ExitZone exit) => PlayerCharacter.Current.PlaceAt(exit.Area.center);

        static ExitZone ExitOn(MapEdge edge)
        {
            var world = WorldMapController.Current;
            var area = ExitZone.OnEdge(edge, world.Map.HalfExtents).area;
            return world.Exits.First(e => e.Area == area);
        }

        [UnityTest]
        public IEnumerator WalkingThroughExits_BaseToMeadowToThicketAndBackHome()
        {
            SceneManager.LoadScene(SceneNames.Base);
            yield return WaitForBase();
            var session = GameSession.Instance;
            Assert.IsTrue(session.Care.AtBase);

            // Out through the yard's gate…
            var gate = UnityEngine.Object.FindObjectsByType<ExitZone>(FindObjectsSortMode.None).Single();
            StepInto(gate);
            yield return null;
            Assert.AreEqual("Travelling to Sunny Meadow…", TravelScreen.Showing, "the travel screen covers the trip");
            yield return WaitForMap("Meadow");
            Assert.IsFalse(session.Care.AtBase, "out in the world");
            Assert.AreEqual(ExitZone.OnEdge(MapEdge.West, WorldMapController.Current.Map.HalfExtents).arrival, PlayerCharacter.Current.Position);

            // …east into the thicket…
            StepInto(ExitOn(MapEdge.East));
            yield return WaitForMap("Thicket");
            Assert.AreEqual(ExitZone.OnEdge(MapEdge.West, WorldMapController.Current.Map.HalfExtents).arrival, PlayerCharacter.Current.Position);

            // …back west to the meadow, arriving on its east side…
            StepInto(ExitOn(MapEdge.West));
            yield return WaitForMap("Meadow");
            Assert.AreEqual(ExitZone.OnEdge(MapEdge.East, WorldMapController.Current.Map.HalfExtents).arrival, PlayerCharacter.Current.Position);

            // …and home through the meadow's west edge, walking in at the gate.
            StepInto(ExitOn(MapEdge.West));
            yield return WaitForBase();
            var homeGate = UnityEngine.Object.FindObjectsByType<ExitZone>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(homeGate.ArrivalPoint, PlayerCharacter.Current.Position);
            Assert.IsTrue(session.Care.AtBase);
            Assert.IsFalse(session.Travel.ArrivingHome, "the arrival was handled");
        }

        [UnityTest]
        public IEnumerator WalkingTheGrid_NorthEastSouthSouthEastNorth()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");

            // Each hop: leave by this edge, expect this map, arriving on the opposite edge.
            var hops = new (MapEdge leave, string map, MapEdge arrive)[]
            {
                (MapEdge.North, "Hills", MapEdge.South),
                (MapEdge.East, "Ridge", MapEdge.West),
                (MapEdge.South, "Thicket", MapEdge.North),
                (MapEdge.South, "Marsh", MapEdge.North),
                (MapEdge.East, "Grotto", MapEdge.West),
                (MapEdge.North, "Hollow", MapEdge.South),
            };
            foreach (var hop in hops)
            {
                StepInto(ExitOn(hop.leave));
                yield return WaitForMap(hop.map);
                var world = WorldMapController.Current;
                Assert.AreEqual(ExitZone.OnEdge(hop.arrive, world.Map.HalfExtents).arrival, PlayerCharacter.Current.Position,
                    $"{hop.map}: arrived on the {hop.arrive} edge");
                AssertDrawnFromState(world);
            }
        }

        [UnityTest]
        public IEnumerator OpeningAChest_FillsTheStores_Once()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            var chest = WorldMapController.Current.ChestObjects[0].GetComponent<Chest>();
            var interactor = PlayerCharacter.Current.GetComponent<PlayerInteractor>();
            Assert.IsFalse(chest.State.opened);
            Assert.IsNotEmpty(chest.State.loot);

            var before = chest.State.loot.Select(l => l.goodsId).Distinct().ToDictionary(id => id, id => StockOf(session, id));
            PlayerCharacter.Current.PlaceAt(chest.Position + new Vector2(0.5f, 0f));
            Assert.IsTrue(interactor.TryInteract(), "the chest is in reach");

            Assert.IsTrue(chest.State.opened);
            Assert.IsTrue(session.World.For("Meadow").Chest(chest.State.id).opened, "remembered in the world state");
            foreach (var group in chest.State.loot.GroupBy(l => l.goodsId))
                Assert.AreEqual(before[group.Key] + group.Sum(l => l.amount), StockOf(session, group.Key), group.Key);
            StringAssert.StartsWith("Found", Toast.Last);

            var after = chest.State.loot.Select(l => l.goodsId).Distinct().ToDictionary(id => id, id => StockOf(session, id));
            Assert.IsFalse(chest.CanInteract, "an opened chest has nothing to offer");
            chest.Interact(PlayerCharacter.Current);
            foreach (var entry in after)
                Assert.AreEqual(entry.Value, StockOf(session, entry.Key), "opening it again gives nothing");
            Assert.AreEqual("It's empty.", Toast.Last);
        }

        /// <summary>Waits until the arena is up and has set itself up for the fight.</summary>
        public static IEnumerator WaitForArena(float timeout = 10f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name == SceneNames.BattleArena && UnityEngine.Object.FindFirstObjectByType<Battle.EncounterBattle>() != null)
                {
                    yield return null; // let Start run
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail("The arena never loaded");
        }

        /// <summary>Lets the nearest roaming enemy catch the trainer, as in play.</summary>
        public static OverworldEnemy LetAnEnemyCatchTheTrainer()
        {
            var enemy = WorldMapController.Current.EnemyObjects[0].GetComponent<OverworldEnemy>();
            OverworldEnemy.FreezeAll = false;
            enemy.IgnoreTrainerUntil = 0f;
            PlayerCharacter.Current.PlaceAt(enemy.State.Position + new Vector2(0.4f, 0f));
            return enemy;
        }

        [UnityTest]
        public IEnumerator BeingCaughtByAnEnemy_StartsAFightWithThatCreature()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            var enemy = LetAnEnemyCatchTheTrainer();
            var state = enemy.State;
            Vector2 caughtAt = PlayerCharacter.Current.Position;

            yield return WaitForArena();

            var encounter = session.PendingEncounter;
            Assert.IsNotNull(encounter);
            Assert.AreEqual("Meadow", encounter.mapId);
            Assert.AreEqual(state.id, encounter.enemyId);
            Assert.AreEqual(caughtAt, encounter.returnPosition);

            var fight = UnityEngine.Object.FindFirstObjectByType<Battle.EncounterBattle>();
            Assert.IsTrue(fight.IsWorldFight);
            var opponent = UnityEngine.Object.FindFirstObjectByType<Battle.ArenaDirector>().Enemy;
            var species = session.Content.Get<Creatures.CreatureSpeciesDefinition>(state.speciesId);
            Assert.AreSame(species, opponent.Species);
            Assert.AreEqual(species.CreateStats().Get(Creatures.StatId.MaxHP) * state.strength, opponent.Stats.Get(Creatures.StatId.MaxHP), 1e-3f);
            Assert.AreEqual(species.CreateStats().Get(Creatures.StatId.Attack) * state.strength, opponent.Stats.Get(Creatures.StatId.Attack), 1e-3f);
            Assert.AreEqual(opponent.MaxHP, opponent.CurrentHP, 1e-3f, "starts at full health");
            Assert.IsFalse(session.Clock.IsPaused, "the clock keeps running in a world fight");
        }

        static int TotalXp(GameSession session) => (session.Player.Level - 1) * session.LifecycleRules.xpPerLevel + session.Player.Xp;

        [UnityTest]
        public IEnumerator WinningAWorldFight_ReturnsToTheSameSpot_WithTheEnemyGone()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            int xp = TotalXp(session);
            LetAnEnemyCatchTheTrainer();
            yield return WaitForArena();
            var encounter = session.PendingEncounter;
            OverworldEnemy.FreezeAll = true; // nothing else on the map should pounce on the way back

            var opponent = UnityEngine.Object.FindFirstObjectByType<Battle.ArenaDirector>().Enemy;
            opponent.TakeDamage(opponent.MaxHP * 10f);
            yield return WaitForMap("Meadow");

            Assert.AreEqual(encounter.returnPosition, PlayerCharacter.Current.Position, "back where the fight started");
            var enemyState = session.World.For("Meadow").Enemy(encounter.enemyId);
            Assert.IsTrue(enemyState.defeated);
            Assert.IsFalse(WorldMapController.Current.EnemyObjects.Any(e => e.GetComponent<OverworldEnemy>().State.id == encounter.enemyId),
                "the beaten enemy is no longer on the map");
            Assert.IsNull(session.PendingEncounter);
            Assert.AreEqual(xp + session.LifecycleRules.xpPerBattle + session.LifecycleRules.xpPerWorldWin, TotalXp(session));
            StringAssert.StartsWith("Beat", Toast.Last);
        }

        [UnityTest]
        public IEnumerator LosingAWorldFight_SendsTheTrainerHome_PoorerWithAnInjuredCreature()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            session.Creature.Stats.Set(Creatures.StatId.Loyalty, 90f);
            Assert.Greater(session.Base.Coins, 0);
            LetAnEnemyCatchTheTrainer();
            yield return WaitForArena();
            var encounter = session.PendingEncounter;

            var creature = UnityEngine.Object.FindFirstObjectByType<Battle.BattleCommander>().Creature;
            creature.TakeDamage(creature.MaxHP * 10f);
            yield return WaitForBase();

            Assert.AreEqual(0, session.Base.Coins);
            Assert.AreEqual(40f, session.Creature.Stats.Get(Creatures.StatId.Loyalty), 1e-3f);
            Assert.IsTrue(session.Creature.IsInjured);
            Assert.IsFalse(session.World.For("Meadow").Enemy(encounter.enemyId).defeated, "the enemy is still out there");
            Assert.IsNull(session.PendingEncounter);
            var gate = UnityEngine.Object.FindObjectsByType<ExitZone>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(gate.ArrivalPoint, PlayerCharacter.Current.Position);
        }

        [UnityTest]
        public IEnumerator RunningFromAWorldFight_ReturnsWithTheEnemyStillThere_AndAGracePeriod()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            LetAnEnemyCatchTheTrainer();
            yield return WaitForArena();
            var encounter = session.PendingEncounter;

            UnityEngine.Object.FindFirstObjectByType<Battle.BattleSessionLink>().Leave(knockedOut: false); // as Escape does
            yield return WaitForMap("Meadow");

            Assert.AreEqual(encounter.returnPosition, PlayerCharacter.Current.Position);
            var enemy = WorldMapController.Current.EnemyObjects.Select(e => e.GetComponent<OverworldEnemy>()).Single(e => e.State.id == encounter.enemyId);
            Assert.IsFalse(enemy.State.defeated);
            Assert.GreaterOrEqual(enemy.IgnoreTrainerUntil - Time.unscaledTime, 1.8f, "a couple of seconds to get away");
            Assert.AreEqual("Got away!", Toast.Last);
        }

        [UnityTest]
        public IEnumerator TheCreature_FollowsTheTrainerAroundTheMap()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            var companion = WorldMapController.Current.Companion;
            Assert.IsNotNull(companion);
            var body = companion.GetComponentInChildren<SpriteRenderer>();
            Assert.IsTrue(body.enabled);
            Assert.AreEqual(session.Creature.Species.Color, body.color, "it looks like its form");
            Assert.LessOrEqual(Vector2.Distance(companion.transform.position, PlayerCharacter.Current.Position), companion.FollowDistance + 0.5f,
                "starts beside the trainer");

            PlayerCharacter.Current.PlaceAt(new Vector2(4f, 3f));
            yield return new WaitForSeconds(3f);

            Assert.LessOrEqual(Vector2.Distance(companion.transform.position, PlayerCharacter.Current.Position), companion.FollowDistance + 0.05f);
        }

        [UnityTest]
        public IEnumerator WithTheCreatureStillAnEgg_EnemiesLeaveTheTrainerAlone()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var session = GameSession.Instance;
            session.Creature.Stage = Creatures.LifeStage.Egg;
            var enemy = LetAnEnemyCatchTheTrainer();

            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(EnemyMode.Roam, enemy.Brain.Mode);
            Assert.AreEqual(SceneNames.World, SceneManager.GetActiveScene().name, "no fight");
            Assert.IsFalse(WorldMapController.Current.Companion.GetComponentInChildren<SpriteRenderer>().enabled, "the egg stayed home");
        }

        [UnityTest]
        public IEnumerator EndToEnd_OutToTheMeadow_LootAChest_WinAFight_LoseAFight_AndHome()
        {
            // Out through the yard's gate.
            SceneManager.LoadScene(SceneNames.Base);
            yield return WaitForBase();
            var session = GameSession.Instance;
            session.Creature.Stats.Set(Creatures.StatId.Loyalty, 80f);
            StepInto(UnityEngine.Object.FindObjectsByType<ExitZone>(FindObjectsSortMode.None).Single());
            yield return WaitForMap("Meadow");
            Assert.That(WorldMapController.Current.EnemyObjects.Count, Is.GreaterThanOrEqualTo(2), "Meadow has 2-3 enemies a day");

            // Loot a chest.
            var chest = WorldMapController.Current.ChestObjects[0].GetComponent<Chest>();
            PlayerCharacter.Current.PlaceAt(chest.Position + new Vector2(0.5f, 0f));
            Assert.IsTrue(PlayerCharacter.Current.GetComponent<PlayerInteractor>().TryInteract());
            Assert.IsTrue(chest.State.opened);

            // Get caught, and win.
            LetAnEnemyCatchTheTrainer();
            yield return WaitForArena();
            var first = session.PendingEncounter;
            OverworldEnemy.FreezeAll = true;
            var opponent = UnityEngine.Object.FindFirstObjectByType<Battle.ArenaDirector>().Enemy;
            opponent.TakeDamage(opponent.MaxHP * 10f);
            yield return WaitForMap("Meadow");

            Assert.AreEqual(first.returnPosition, PlayerCharacter.Current.Position);
            Assert.IsFalse(WorldMapController.Current.EnemyObjects.Any(e => e.GetComponent<OverworldEnemy>().State.id == first.enemyId));
            Assert.IsTrue(session.World.For("Meadow").Chest(chest.State.id).opened, "the chest is still open after the fight");

            // Get caught by another, and lose.
            int coins = session.Base.Coins;
            LetAnEnemyCatchTheTrainer();
            yield return WaitForArena();
            var second = session.PendingEncounter;
            Assert.AreNotEqual(first.enemyId, second.enemyId);
            var creature = UnityEngine.Object.FindFirstObjectByType<Battle.BattleCommander>().Creature;
            creature.TakeDamage(creature.MaxHP * 10f);
            yield return WaitForBase();

            Assert.AreEqual(SceneNames.Base, SceneManager.GetActiveScene().name);
            Assert.AreEqual(0, session.Base.Coins, $"lost all {coins} coins");
            Assert.AreEqual(30f, session.Creature.Stats.Get(Creatures.StatId.Loyalty), 1e-3f);
            Assert.IsTrue(session.Creature.IsInjured);
            Assert.IsTrue(session.Care.AtBase);

            // A night in the yard's bed mends the injury.
            session.Creature.Sleepiness = 60f;
            var bed = UnityEngine.Object.FindObjectsByType<Bed>(FindObjectsSortMode.None).Single();
            bed.Interact(PlayerCharacter.Current);
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().FindIndex(c => c.StartsWith("Sleep until refreshed")));
            Assert.IsFalse(session.Creature.IsInjured);
        }

        static int StockOf(GameSession session, string id) =>
            session.Base.Stock.Counts.TryGetValue(id, out int count) ? count : 0;

        [UnityTest]
        public IEnumerator Travelling_DrawsTheTargetMap_AtTheRightEdge()
        {
            SceneManager.LoadScene(SceneNames.World);
            yield return WaitForMap("Meadow");
            var thicket = GameSession.Instance.Content.Get<WorldMapDefinition>("Thicket");

            WorldTravel.GoTo(thicket, MapEdge.East);
            yield return WaitForMap("Thicket");

            var world = WorldMapController.Current;
            AssertDrawnFromState(world);
            var arrival = ExitZone.OnEdge(MapEdge.East, thicket.HalfExtents).arrival;
            Assert.AreEqual(arrival, world.Trainer.Position);
            Assert.IsTrue(world.Trainer.InputEnabled);
        }
    }
}
