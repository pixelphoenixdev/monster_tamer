using System.Collections;
using System.Collections.Generic;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    public class OverworldTests
    {
        readonly List<Object> spawned = new();

        [SetUp]
        public void SetUp() => Application.runInBackground = true; // the editor throttles unfocused play mode

        [TearDown]
        public void TearDown()
        {
            ChoicePrompt.Cancel();
            care?.Dispose();
            care = null;
            foreach (var obj in spawned)
                if (obj != null)
                    Object.DestroyImmediate(obj);
            spawned.Clear();
        }

        PlayerCharacter Trainer(Vector2 at, Vector2 halfExtents)
        {
            var go = new GameObject("Trainer");
            spawned.Add(go);
            var trainer = go.AddComponent<PlayerCharacter>();
            trainer.InputEnabled = false; // driven by the test, not the keyboard
            trainer.SetBounds(Vector2.zero, halfExtents);
            trainer.PlaceAt(at);
            return trainer;
        }

        // --- The trainer -------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Trainer_WalksAtItsSpeed()
        {
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            yield return null;

            trainer.Move(Vector2.right, 0.5f);

            Assert.AreEqual(trainer.MoveSpeed * 0.5f, trainer.Position.x, 1e-4f);
            Assert.AreEqual(0f, trainer.Position.y, 1e-4f);
            Assert.AreEqual(Vector2.right, trainer.Facing);
            Assert.AreSame(trainer, PlayerCharacter.Current);
        }

        [UnityTest]
        public IEnumerator Trainer_IsNoFasterDiagonally()
        {
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            yield return null;

            trainer.Move(new Vector2(1f, 1f), 1f);

            Assert.AreEqual(trainer.MoveSpeed, trainer.Position.magnitude, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Trainer_StaysInsideTheBounds()
        {
            var trainer = Trainer(Vector2.zero, new Vector2(2f, 1f));
            yield return null;

            trainer.Move(Vector2.right, 10f);
            Assert.AreEqual(2f, trainer.Position.x, 1e-4f);
            trainer.Move(Vector2.down, 10f);
            Assert.AreEqual(-1f, trainer.Position.y, 1e-4f);

            trainer.PlaceAt(new Vector2(-50f, 50f));
            Assert.AreEqual(new Vector2(-2f, 1f), trainer.Position);
        }

        // --- Interacting and the bed ------------------------------------------------------

        CareRules rules;
        GameClock clock;
        CreatureState creature;
        CareSystem care;

        void MakeCare(float hour, float sleepiness)
        {
            rules = ScriptableObject.CreateInstance<CareRules>();
            spawned.Add(rules);
            clock = new GameClock(1200f, day: 1, hour: hour);
            creature = CreatureState.Create(null, "Pip");
            creature.Sleepiness = sleepiness;
            care = new CareSystem(creature, clock, rules);
        }

        Bed MakeBed(Vector2 at)
        {
            var go = new GameObject("Bed");
            spawned.Add(go);
            go.transform.position = at;
            var bed = go.AddComponent<Bed>();
            bed.Care = care;
            return bed;
        }

        [UnityTest]
        public IEnumerator Interacting_UsesTheBedInReach_AndNothingOutOfReach()
        {
            MakeCare(hour: 12f, sleepiness: 10f);
            MakeBed(new Vector2(3f, 0f));
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            var interactor = trainer.gameObject.AddComponent<PlayerInteractor>();
            yield return null;

            Assert.IsFalse(interactor.TryInteract(), "3 units away is out of reach");
            Assert.IsFalse(ChoicePrompt.IsOpen);

            trainer.PlaceAt(new Vector2(2f, 0f));
            Assert.IsTrue(interactor.TryInteract());
            Assert.IsTrue(ChoicePrompt.IsOpen);
            Assert.IsFalse(trainer.InputEnabled, "the trainer holds still while the menu is open");
        }

        [UnityTest]
        public IEnumerator BedMenu_ForASleepyCreatureAt22_OffersEverything()
        {
            MakeCare(hour: 22f, sleepiness: 80f);
            var bed = MakeBed(Vector2.zero);
            yield return null;

            bed.Interact(null);

            CollectionAssert.AreEqual(new[]
            {
                Bed.LabelFor(BedOption.UntilMorning, care),
                Bed.LabelFor(BedOption.UntilRefreshed, care),
                Bed.LabelFor(BedOption.Nap, care),
                ChoicePrompt.CancelLabel,
            }, ChoicePrompt.Choices);
        }

        [UnityTest]
        public IEnumerator BedMenu_ForARestedCreatureAtNoon_OffersANapOnly()
        {
            MakeCare(hour: 12f, sleepiness: 10f);
            var bed = MakeBed(Vector2.zero);
            yield return null;

            bed.Interact(null);

            CollectionAssert.AreEqual(new[] { Bed.LabelFor(BedOption.Nap, care), ChoicePrompt.CancelLabel }, ChoicePrompt.Choices);
        }

        [UnityTest]
        public IEnumerator BedMenu_SleepUntilMorning_WakesAtFive()
        {
            MakeCare(hour: 22f, sleepiness: 80f);
            MakeBed(Vector2.zero).Interact(null);
            yield return null;

            ChoicePrompt.Choose(0);

            Assert.IsFalse(ChoicePrompt.IsOpen);
            Assert.AreEqual(2, clock.Day);
            Assert.AreEqual(5f, clock.Hour, 1e-3f);
            StringAssert.Contains("slept until morning", Toast.Last);
        }

        [UnityTest]
        public IEnumerator BedMenu_SleepUntilRefreshed_ClearsSleepiness()
        {
            MakeCare(hour: 22f, sleepiness: 80f);
            MakeBed(Vector2.zero).Interact(null);
            yield return null;

            ChoicePrompt.Choose(1);

            Assert.AreEqual(0f, creature.Sleepiness);
            Assert.IsTrue(creature.HasWellness(WellnessKind.Refreshed));
        }

        [UnityTest]
        public IEnumerator BedMenu_Nap_TakesTwoHours()
        {
            MakeCare(hour: 12f, sleepiness: 10f);
            MakeBed(Vector2.zero).Interact(null);
            yield return null;

            ChoicePrompt.Choose(0);

            Assert.AreEqual(12f + rules.napHours, clock.Hour, 1e-3f);
        }

        [UnityTest]
        public IEnumerator BedMenu_Cancel_ChangesNothing()
        {
            MakeCare(hour: 22f, sleepiness: 80f);
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            MakeBed(Vector2.zero).Interact(trainer);
            yield return null;

            ChoicePrompt.Choose(ChoicePrompt.Choices.Count - 1);

            Assert.IsFalse(ChoicePrompt.IsOpen);
            Assert.AreEqual(22f, clock.Hour, 1e-3f);
            Assert.AreEqual(80f, creature.Sleepiness, 1e-3f);
            Assert.IsFalse(creature.IsAsleep);
            Assert.IsTrue(trainer.InputEnabled, "free to walk again");
        }

        // --- Roaming enemies --------------------------------------------------------------

        [UnityTest]
        public IEnumerator AnEnemy_ChargesANearbyTrainer_AndTouchesThem()
        {
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            trainer.InputEnabled = true; // the enemy only chases a trainer who's free to move
            var go = new GameObject("Enemy");
            spawned.Add(go);
            var enemy = go.AddComponent<OverworldEnemy>();
            var state = new EnemyState { id = "e1", Position = new Vector2(2.5f, 0f) };
            enemy.Setup(state, new Rect(-10f, -10f, 20f, 20f), new System.Random(1));
            OverworldEnemy touched = null;
            enemy.Touched += e => touched = e;

            yield return null;
            yield return null;
            Assert.AreEqual(EnemyMode.Charge, enemy.Brain.Mode);
            Assert.Less(Vector2.Distance(go.transform.position, Vector2.zero), 2.5f, "closing in");

            yield return new WaitForSeconds(1f);
            Assert.AreSame(enemy, touched);
            Assert.AreEqual((Vector2)go.transform.position, state.Position, "its position is kept in the world state");
        }

        [UnityTest]
        public IEnumerator AnEnemy_IgnoresTheTrainer_DuringItsGracePeriod()
        {
            var trainer = Trainer(Vector2.zero, new Vector2(10f, 10f));
            trainer.InputEnabled = true;
            var go = new GameObject("Enemy");
            spawned.Add(go);
            var enemy = go.AddComponent<OverworldEnemy>();
            enemy.Setup(new EnemyState { id = "e1", Position = new Vector2(2f, 0f) }, new Rect(-10f, -10f, 20f, 20f), new System.Random(1));
            enemy.IgnoreTrainerUntil = Time.unscaledTime + 5f;

            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(EnemyMode.Roam, enemy.Brain.Mode);
        }

        // --- The camera --------------------------------------------------------------------

        [Test]
        public void Camera_FollowsTheTrainer_ButNotPastTheEdge()
        {
            var area = new Rect(-20f, -10f, 40f, 20f); // bigger than a 6-high, 16:9 view
            float size = 6f, aspect = 16f / 9f;

            Assert.AreEqual(new Vector2(3f, -2f), CameraFollow.Frame(new Vector2(3f, -2f), area, size, aspect));

            var atCorner = CameraFollow.Frame(new Vector2(19f, 9f), area, size, aspect);
            Assert.AreEqual(20f - size * aspect, atCorner.x, 1e-4f);
            Assert.AreEqual(10f - size, atCorner.y, 1e-4f);
        }

        [Test]
        public void Camera_CentresAnAreaSmallerThanTheView()
        {
            var small = new Rect(-8f, -5f, 16f, 10f); // the base yard fits inside a 6-high, 16:9 view

            Assert.AreEqual(Vector2.zero, CameraFollow.Frame(new Vector2(7f, 4f), small, 6f, 16f / 9f));
        }
    }
}
