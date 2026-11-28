using System;
using System.Collections;
using System.IO;
using System.Linq;
using CreatureGame.Core;
using CreatureGame.Menus;
using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    public class MainMenuTests
    {
        string saveDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.runInBackground = true;
            saveDirectory = Path.Combine(Path.GetTempPath(), $"creature-menu-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = saveDirectory;
            SessionStart.Take();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ChoicePrompt.Cancel();
            OverworldEnemy.FreezeAll = false;
            SessionStart.Take();
            yield return SessionSlotTests.EndSession();
            SaveService.DirectoryOverride = SaveIsolation.Directory; // never null mid-run: see SaveIsolation
            if (Directory.Exists(saveDirectory))
                Directory.Delete(saveDirectory, recursive: true);
        }

        /// <summary>Loads the main menu and waits for it to list the slots.</summary>
        public static IEnumerator OpenMenu(float timeout = 10f)
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return WaitForMenu(timeout);
        }

        public static IEnumerator WaitForMenu(float timeout = 10f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name == SceneNames.MainMenu && UnityEngine.Object.FindFirstObjectByType<MainMenu>() != null)
                {
                    yield return null; // let Start run
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail("The main menu never loaded");
        }

        static MainMenu Menu => UnityEngine.Object.FindFirstObjectByType<MainMenu>();

        /// <summary>Waits for the base with a session other than <paramref name="previous"/>.</summary>
        static IEnumerator WaitForNewSessionInBase(GameSession previous, float timeout = 10f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name == SceneNames.Base && GameSession.Instance != null && GameSession.Instance != previous)
                {
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail("The base never loaded with a new session");
        }

        /// <summary>A game saved in a slot at a given day, made the way the menu makes one.</summary>
        static IEnumerator MakeSavedGame(int slot, int day)
        {
            SessionStart.NewGame(slot);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            GameSession.Instance.Clock.SetTime(day, 10f);
            GameSession.Instance.Save();
            yield return SessionSlotTests.EndSession();
        }

        [UnityTest]
        public IEnumerator TheMenu_ListsEachSlot()
        {
            yield return MakeSavedGame(slot: 2, day: 6);
            yield return OpenMenu();

            var slots = Menu.Slots;
            Assert.AreEqual(3, slots.Count);
            Assert.IsFalse(slots[0].used);
            Assert.IsTrue(slots[1].used);
            Assert.AreEqual(6, slots[1].day);
            Assert.IsFalse(string.IsNullOrEmpty(slots[1].form));
            Assert.IsFalse(slots[2].used);
            Assert.IsNull(GameSession.Instance, "no game runs behind the menu");
            StringAssert.Contains("Day 6", MainMenu.Describe(slots[1]));
        }

        [UnityTest]
        public IEnumerator StartingANewGame_FromTheMenu_OpensTheBaseInThatSlot()
        {
            yield return OpenMenu();

            Menu.StartNew(3);
            yield return WaitForNewSessionInBase(null);

            Assert.AreEqual(3, GameSession.Instance.Slot);
            Assert.AreEqual(1, GameSession.Instance.Clock.Day);
            Assert.IsTrue(File.Exists(SaveService.SlotPath(3)));
        }

        [UnityTest]
        public IEnumerator Continuing_FromTheMenu_LoadsThatGame()
        {
            yield return MakeSavedGame(slot: 1, day: 5);
            yield return OpenMenu();

            Menu.Continue(1);
            yield return WaitForNewSessionInBase(null);

            Assert.AreEqual(1, GameSession.Instance.Slot);
            Assert.AreEqual(5, GameSession.Instance.Clock.Day);
        }

        // --- The pause menu ---------------------------------------------------------------

        [UnityTest]
        public IEnumerator ThePauseMenu_StopsTheClock_AndResumeRestartsIt()
        {
            SessionStart.NewGame(1);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            var pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();
            Assert.IsNotNull(pause, "the base has a pause menu");
            var clock = GameSession.Instance.Clock;

            pause.Open();
            Assert.IsTrue(PauseMenu.IsOpen);
            Assert.IsTrue(clock.IsPaused);
            float hour = clock.Hour;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hour, clock.Hour, "no time passes while paused");

            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.Resume));
            Assert.IsFalse(PauseMenu.IsOpen);
            Assert.IsFalse(clock.IsPaused);
        }

        [UnityTest]
        public IEnumerator ThePauseMenu_Pages_StayPaused_AndGoBackToTheMenu()
        {
            SessionStart.NewGame(1);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            var pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();
            var clock = GameSession.Instance.Clock;

            pause.Open();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.Character));
            Assert.AreEqual(StatusPages.Page.Character, PauseMenu.OpenPage);
            Assert.IsTrue(PauseMenu.IsOpen);
            Assert.IsTrue(clock.IsPaused, "a page keeps the game paused");
            yield return null; // draws the page

            pause.BackToMenu();
            Assert.AreEqual(StatusPages.Page.None, PauseMenu.OpenPage);
            Assert.IsTrue(ChoicePrompt.IsOpen, "back lands on the pause menu");

            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.Creature));
            Assert.AreEqual(StatusPages.Page.Creature, PauseMenu.OpenPage);
            yield return null;

            pause.BackToMenu();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.CarePage));
            Assert.AreEqual(StatusPages.Page.Care, PauseMenu.OpenPage);
            yield return null;

            pause.BackToMenu();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.Teach));
            Assert.AreEqual(StatusPages.Page.Teach, PauseMenu.OpenPage);
            yield return null;

            pause.BackToMenu();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.Resume));
            Assert.IsFalse(PauseMenu.IsOpen);
            Assert.IsFalse(clock.IsPaused);
        }

        [UnityTest]
        public IEnumerator ThePauseMenu_CanSave()
        {
            SessionStart.NewGame(2);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            GameSession.Instance.Clock.SetTime(8, 9f);

            UnityEngine.Object.FindFirstObjectByType<PauseMenu>().Open();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.SaveGame));

            Assert.IsTrue(SaveService.TryLoadFromFile(out var data, SaveService.SlotPath(2)));
            Assert.AreEqual(8, data.day);
            Assert.AreEqual("Saved to slot 2.", Toast.Last);
        }

        [UnityTest]
        public IEnumerator SaveAndReturnToMainMenu_SavesEndsTheGame_AndShowsTheMenu()
        {
            OverworldEnemy.FreezeAll = true;
            SessionStart.NewGame(3);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.World);
            GameSession.Instance.Clock.SetTime(11, 15f);
            var pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();
            Assert.IsNotNull(pause, "the world has a pause menu too");

            pause.Open();
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(PauseMenu.ToMainMenu));
            yield return WaitForMenu();

            Assert.IsNull(GameSession.Instance, "the game ended");
            Assert.AreEqual(11, Menu.Slots[2].day, "and was saved first");
        }

        [UnityTest]
        public IEnumerator Deleting_FromTheMenu_EmptiesTheSlot()
        {
            yield return MakeSavedGame(slot: 2, day: 3);
            yield return OpenMenu();
            Assert.IsTrue(Menu.Slots[1].used);

            Menu.Delete(2);

            Assert.IsFalse(Menu.Slots[1].used);
            Assert.IsFalse(File.Exists(SaveService.SlotPath(2)));
        }
    }
}
