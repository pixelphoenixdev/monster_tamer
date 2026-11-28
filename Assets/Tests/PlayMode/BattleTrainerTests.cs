using System.Collections;
using CreatureGame.Battle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    public class BattleTrainerTests
    {
        GameObject cameraObject;
        BattleTrainer trainer;
        Camera camera;

        [SetUp]
        public void SetUp()
        {
            Application.runInBackground = true;
            cameraObject = new GameObject("TestCamera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            trainer = BattleTrainer.Create();
        }

        [TearDown]
        public void TearDown()
        {
            if (trainer != null)
                Object.DestroyImmediate(trainer.gameObject);
            Object.DestroyImmediate(cameraObject);
        }

        Vector2 Position => trainer.transform.position;

        [UnityTest]
        public IEnumerator StartsAtTheLeftEdge_AndCantStepIntoTheArena()
        {
            yield return null;
            Vector2 start = Position;
            Assert.Less(start.x, -5f, "at the left edge");
            Assert.AreEqual(0f, start.y, 1e-3f, "half way up");

            trainer.Walk(Vector2.right, 1f);
            yield return null;
            Assert.AreEqual(start.x, Position.x, 1e-3f, "sideways is blocked part way up a side");
        }

        [UnityTest]
        public IEnumerator WalksUpTheSide_ThenAlongTheTop()
        {
            yield return null;
            Vector2 start = Position;

            for (int i = 0; i < 10; i++)
                trainer.Walk(Vector2.up, 0.5f);
            yield return null;
            Vector2 corner = Position;
            Assert.AreEqual(start.x, corner.x, 1e-3f);
            Assert.Greater(corner.y, 4f, "reached the top");
            Assert.Less(corner.y, camera.orthographicSize, "still on screen");

            trainer.Walk(Vector2.right, 0.5f);
            yield return null;
            Assert.Greater(Position.x, corner.x + 1f, "walks along the top");
            Assert.AreEqual(corner.y, Position.y, 1e-3f);

            trainer.Walk(new Vector2(1f, -1f), 0.5f);
            yield return null;
            Assert.AreEqual(corner.y, Position.y, 1e-3f, "a diagonal doesn't cut into the arena");
        }

        [UnityTest]
        public IEnumerator FromTheBottom_ItCanReachTheOtherSide_AndThrowsTowardTheArena()
        {
            yield return null;
            for (int i = 0; i < 10; i++)
                trainer.Walk(Vector2.down, 0.5f);
            for (int i = 0; i < 20; i++)
                trainer.Walk(Vector2.right, 0.5f);
            yield return null;

            Assert.Greater(Position.x, 5f, "at the right edge");
            Assert.Less(trainer.HandPosition.x, Position.x, "hand on the arena side");
        }
    }
}
