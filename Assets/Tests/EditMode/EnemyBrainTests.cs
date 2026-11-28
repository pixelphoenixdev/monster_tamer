using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;

namespace CreatureGame.Tests
{
    public class EnemyBrainTests
    {
        static readonly Rect Bounds = new(-10f, -6f, 20f, 12f);

        static EnemyBrain Brain(Vector2 at) => new(at, Bounds, new System.Random(7));

        [Test]
        public void WithTheTrainerFarAway_ItRoamsNearHome_InsideTheBounds()
        {
            var brain = Brain(new Vector2(8f, 4f));
            var farAway = new Vector2(-9f, -5f);

            for (int i = 0; i < 600; i++)
            {
                brain.Tick(0.05f, farAway);
                Assert.AreEqual(EnemyMode.Roam, brain.Mode);
                Assert.LessOrEqual(Vector2.Distance(brain.Position, new Vector2(8f, 4f)), brain.RoamRadius + 1e-3f);
                Assert.AreEqual(brain.Position, PlayerCharacter.Clamp(brain.Position, Bounds), "inside the bounds (edges included)");
            }
        }

        [Test]
        public void WithNoTrainerToChase_ItJustRoams()
        {
            var brain = Brain(Vector2.zero);
            for (int i = 0; i < 100; i++)
                brain.Tick(0.05f, null);

            Assert.AreEqual(EnemyMode.Roam, brain.Mode);
            Assert.IsFalse(brain.Touching);
        }

        [Test]
        public void WhenTheTrainerComesClose_ItCharges_FasterThanItRoams()
        {
            var brain = Brain(Vector2.zero);
            var trainer = new Vector2(brain.AggroRadius - 0.5f, 0f);

            brain.Tick(0.1f, trainer);

            Assert.AreEqual(EnemyMode.Charge, brain.Mode);
            Assert.AreEqual(brain.ChargeSpeed * 0.1f, brain.Position.x, 1e-4f, "straight at the trainer");
            Assert.Greater(brain.ChargeSpeed, 4f, "faster than the trainer walks");
        }

        [Test]
        public void JustOutsideAggroRange_ItDoesNotNotice()
        {
            var brain = Brain(Vector2.zero);

            brain.Tick(0.01f, new Vector2(brain.AggroRadius + 0.5f, 0f));

            Assert.AreEqual(EnemyMode.Roam, brain.Mode);
        }

        [Test]
        public void ItCatchesAStandingTrainer_AndReportsTheTouch()
        {
            var brain = Brain(Vector2.zero);
            var trainer = new Vector2(3f, 0f);

            int ticks = 0;
            while (!brain.Touching && ticks++ < 100)
                brain.Tick(0.05f, trainer);

            Assert.IsTrue(brain.Touching);
            Assert.Less(ticks, 20, "3 units at 4.6/s is well under a second");
        }

        [Test]
        public void IfTheTrainerGetsWellAway_ItGivesUp()
        {
            var brain = Brain(Vector2.zero);
            brain.Tick(0.05f, new Vector2(2f, 0f));
            Assert.AreEqual(EnemyMode.Charge, brain.Mode);

            brain.Tick(0.05f, new Vector2(-brain.LeashRadius - 1f, 0f));

            Assert.AreEqual(EnemyMode.Roam, brain.Mode);
        }

        [Test]
        public void BetweenAggroAndLeash_ItKeepsChasing()
        {
            var brain = Brain(Vector2.zero);
            brain.Tick(0.05f, new Vector2(2f, 0f));

            brain.Tick(0.05f, new Vector2(brain.AggroRadius + 1f, 0f));

            Assert.AreEqual(EnemyMode.Charge, brain.Mode);
        }
    }
}
