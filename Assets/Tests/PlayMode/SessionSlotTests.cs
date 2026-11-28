using System;
using System.Collections;
using System.IO;
using CreatureGame.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    /// <summary>Starting and continuing games in save slots, with the saves in a throwaway folder.</summary>
    public class SessionSlotTests
    {
        string saveDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.runInBackground = true;
            saveDirectory = Path.Combine(Path.GetTempPath(), $"creature-slot-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = saveDirectory;
            SessionStart.Take(); // nothing left over from another test
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SessionStart.Take();
            yield return EndSession();
            SaveService.DirectoryOverride = SaveIsolation.Directory; // never null mid-run: see SaveIsolation
            if (Directory.Exists(saveDirectory))
                Directory.Delete(saveDirectory, recursive: true);
        }

        public static IEnumerator EndSession()
        {
            if (GameSession.Instance != null)
                UnityEngine.Object.Destroy(GameSession.Instance.gameObject);
            yield return null;
        }

        /// <summary>Loads a scene and waits for a brand-new session to be up in it.</summary>
        public static IEnumerator LoadWithNewSession(string scene, float timeout = 10f)
        {
            var previous = GameSession.Instance;
            SceneManager.LoadScene(scene);
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name == scene && GameSession.Instance != null && GameSession.Instance != previous)
                {
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail($"No new session in {scene}");
        }

        [UnityTest]
        public IEnumerator ANewGame_StartsFreshInItsSlot_AndClaimsIt()
        {
            SessionStart.NewGame(2);
            yield return LoadWithNewSession(SceneNames.Base);

            var session = GameSession.Instance;
            Assert.AreEqual(2, session.Slot);
            Assert.AreEqual(1, session.Clock.Day, "a fresh game");
            Assert.IsTrue(File.Exists(SaveService.SlotPath(2)), "the slot is claimed at once");
            Assert.IsFalse(File.Exists(SaveService.SlotPath(1)));
            Assert.IsFalse(SessionStart.HasRequest, "the request was used up");
        }

        [UnityTest]
        public IEnumerator Continuing_LoadsThatSlotsGame()
        {
            SessionStart.NewGame(2);
            yield return LoadWithNewSession(SceneNames.Base);
            GameSession.Instance.Clock.SetTime(7, 13f);
            GameSession.Instance.Save();
            yield return EndSession();

            SessionStart.Continue(2);
            yield return LoadWithNewSession(SceneNames.Base);

            Assert.AreEqual(2, GameSession.Instance.Slot);
            Assert.AreEqual(7, GameSession.Instance.Clock.Day);
        }

        [UnityTest]
        public IEnumerator ANewGame_OverAnOldSlot_StartsFresh()
        {
            SessionStart.NewGame(3);
            yield return LoadWithNewSession(SceneNames.Base);
            GameSession.Instance.Clock.SetTime(9, 10f);
            GameSession.Instance.Save();
            yield return EndSession();

            SessionStart.NewGame(3);
            yield return LoadWithNewSession(SceneNames.Base);

            Assert.AreEqual(1, GameSession.Instance.Clock.Day);
            Assert.IsTrue(SaveService.TryLoadFromFile(out var data, SaveService.SlotPath(3)));
            Assert.AreEqual(1, data.day, "the old game in the slot was replaced");
        }

        [UnityTest]
        public IEnumerator WithNoRequest_ItIsSlotOne_LoadedIfThere()
        {
            SessionStart.NewGame(1);
            yield return LoadWithNewSession(SceneNames.Base);
            GameSession.Instance.Clock.SetTime(4, 8f);
            GameSession.Instance.Save();
            yield return EndSession();

            yield return LoadWithNewSession(SceneNames.Base); // as when playing the scene from the editor

            Assert.AreEqual(1, GameSession.Instance.Slot);
            Assert.AreEqual(4, GameSession.Instance.Clock.Day);
        }
    }
}
