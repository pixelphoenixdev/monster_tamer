using System;
using System.Collections;
using System.IO;
using System.Linq;
using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Overworld;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    public class TrainingStationTests
    {
        string saveDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.runInBackground = true;
            saveDirectory = Path.Combine(Path.GetTempPath(), $"creature-station-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = saveDirectory;
            SessionStart.Take();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ChoicePrompt.Cancel();
            SessionStart.Take();
            yield return SessionSlotTests.EndSession();
            SaveService.DirectoryOverride = SaveIsolation.Directory; // never null mid-run: see SaveIsolation
            if (Directory.Exists(saveDirectory))
                Directory.Delete(saveDirectory, recursive: true);
        }

        [UnityTest]
        public IEnumerator TheTrainingStation_OffersTrainUpgradeAndLeave()
        {
            SessionStart.NewGame(1);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            var station = UnityEngine.Object.FindFirstObjectByType<TrainingStation>();
            Assert.IsNotNull(station, "the yard has a training station");
            var home = GameSession.Instance.Base;
            foreach (var entry in home.TrainingStationUpgradeCost())
                home.Stock.Add(entry.item, entry.amount);

            station.Interact(PlayerCharacter.Current);
            var choices = ChoicePrompt.Choices.ToList();
            Assert.AreEqual(3, choices.Count);
            Assert.AreEqual(TrainingStation.TrainOption, choices[0]);
            StringAssert.StartsWith("Upgrade", choices[1]);
            Assert.AreEqual(TrainingStation.LeaveOption, choices[2]);

            ChoicePrompt.Choose(1);
            Assert.AreEqual(2, home.TrainingStationLevel, "upgraded with the materials in stock");
            Assert.IsTrue(ChoicePrompt.IsOpen, "back on the station's menu");
            StringAssert.Contains("needs base level 2", ChoicePrompt.Choices[1], "one upgrade per base level");

            ChoicePrompt.Choose(0);
            Assert.IsTrue(TrainingStation.IsMenuOpen, "Train opens the drills");
            yield return null; // draws the window
            station.CloseTraining();
            Assert.IsFalse(TrainingStation.IsMenuOpen);
            Assert.IsTrue(PlayerCharacter.Current.InputEnabled, "the trainer can walk again");

            station.Interact(PlayerCharacter.Current);
            ChoicePrompt.Choose(ChoicePrompt.Choices.ToList().IndexOf(TrainingStation.LeaveOption));
            Assert.IsFalse(ChoicePrompt.IsOpen, "Leave closes the menu");
        }

        [UnityTest]
        public IEnumerator TheFarm_IsTendedAtThePatchInTheYard()
        {
            SessionStart.NewGame(1);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            var farm = UnityEngine.Object.FindFirstObjectByType<FarmStation>();
            Assert.IsNotNull(farm, "the yard has a farm to use");
            Assert.IsTrue(farm.CanInteract);

            farm.Interact(PlayerCharacter.Current);
            Assert.IsTrue(FarmStation.IsMenuOpen, "using it opens the plots");
            Assert.IsFalse(PlayerCharacter.Current.InputEnabled, "the trainer stands still meanwhile");
            Assert.IsFalse(UnityEngine.Object.FindFirstObjectByType<TrainingStation>().CanInteract, "one window at a time");
            yield return null; // draws the window

            farm.CloseFarm();
            Assert.IsFalse(FarmStation.IsMenuOpen);
            Assert.IsTrue(PlayerCharacter.Current.InputEnabled, "the trainer can walk again");
        }

        [UnityTest]
        public IEnumerator Crafting_IsDoneAtTheWorkbenchInTheYard()
        {
            SessionStart.NewGame(1);
            yield return SessionSlotTests.LoadWithNewSession(SceneNames.Base);
            var bench = UnityEngine.Object.FindFirstObjectByType<Workbench>();
            Assert.IsNotNull(bench, "the yard has a workbench");
            Assert.IsTrue(bench.CanInteract);

            // Walk up to it (the yard's bounds still apply) and press interact, as a player would.
            var trainer = PlayerCharacter.Current;
            trainer.PlaceAt(bench.Position + Vector2.down);
            Assert.LessOrEqual(Vector2.Distance(trainer.Position, bench.Position), bench.Range, "the trainer can get within reach of it");
            Assert.AreSame(bench, Interactable.NearestTo(trainer.Position), "it's what the interact key would use");
            Assert.IsTrue(trainer.GetComponent<PlayerInteractor>().TryInteract());
            Assert.IsTrue(Workbench.IsMenuOpen, "using it opens the recipes");
            Assert.IsFalse(PlayerCharacter.Current.InputEnabled, "the trainer stands still meanwhile");
            yield return null; // draws the window

            bench.CloseWorkbench();
            Assert.IsFalse(Workbench.IsMenuOpen);
            Assert.IsTrue(PlayerCharacter.Current.InputEnabled, "the trainer can walk again");
        }
    }
}
