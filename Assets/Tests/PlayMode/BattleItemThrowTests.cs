using System;
using System.Collections;
using System.IO;
using CreatureGame.Battle;
using CreatureGame.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    /// <summary>Throwing items in the real BattleArena scene, with the save pointed at a throwaway folder.</summary>
    public class BattleItemThrowTests
    {
        string saveDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.runInBackground = true;
            saveDirectory = Path.Combine(Path.GetTempPath(), $"creature-throw-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = saveDirectory;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (GameSession.Instance != null)
                UnityEngine.Object.Destroy(GameSession.Instance.gameObject);
            yield return null;
            SaveService.DirectoryOverride = SaveIsolation.Directory; // never null mid-run: see SaveIsolation
            if (Directory.Exists(saveDirectory))
                Directory.Delete(saveDirectory, recursive: true);
        }

        [UnityTest]
        public IEnumerator MissedThrow_ComesBackAfterTheFight()
        {
            yield return ThrowARockIntoTheSky();
            var (session, rock, before) = (GameSession.Instance, Rock(), stockBefore);

            UnityEngine.Object.FindFirstObjectByType<BattleSessionLink>().Leave(knockedOut: false);
            yield return null;

            Assert.AreEqual(before, session.Base.Stock.Count(rock), "picked up again on the way out");
        }

        [UnityTest]
        public IEnumerator MissedThrow_IsLostIfTheFightIsLost()
        {
            yield return ThrowARockIntoTheSky();
            var (session, rock, before) = (GameSession.Instance, Rock(), stockBefore);

            UnityEngine.Object.FindFirstObjectByType<BattleSessionLink>().Leave(knockedOut: true);
            yield return null;

            Assert.AreEqual(before - 1, session.Base.Stock.Count(rock), "left where it fell");
        }

        int stockBefore;

        static Base.BattleItemDefinition Rock()
        {
            foreach (var item in GameSession.Instance.BaseRules.battleItems)
                if (item.Effect == Base.BattleItemEffect.Damage)
                    return item;
            Assert.Fail("no damaging battle item configured");
            return null;
        }

        IEnumerator ThrowARockIntoTheSky()
        {
            SceneManager.LoadScene(SceneNames.BattleArena);
            BattleItemMenu menu = null;
            float until = Time.realtimeSinceStartup + 10f;
            while ((menu == null || menu.Trainer == null) && Time.realtimeSinceStartup < until)
            {
                yield return null;
                menu = UnityEngine.Object.FindFirstObjectByType<BattleItemMenu>();
            }
            Assert.IsNotNull(menu, "the arena has an item menu");
            foreach (var brain in UnityEngine.Object.FindObjectsByType<CombatBrain>(FindObjectsSortMode.None))
                brain.enabled = false;

            var session = GameSession.Instance;
            var rock = Rock();
            session.Base.Stock.Add(rock, 2);
            stockBefore = session.Base.Stock.Count(rock);

            Assert.IsTrue(menu.BeginAim(rock));
            Assert.IsNotNull(menu.ThrowAt(menu.Trainer.HandPosition + Vector2.up * 20f), "straight up, away from everyone");
            Assert.AreEqual(stockBefore - 1, session.Base.Stock.Count(rock), "out of the stores while it flies");

            until = Time.realtimeSinceStartup + 4f;
            while (!menu.Missed.ContainsKey(rock) && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.AreEqual(1, menu.Missed[rock], "it missed");
            Assert.AreEqual(stockBefore - 1, session.Base.Stock.Count(rock), "still gone during the fight");
        }
    }
}
