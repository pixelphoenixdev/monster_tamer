using System;
using System.IO;
using CreatureGame.Core;
using CreatureGame.Creatures;
using NUnit.Framework;

namespace CreatureGame.Tests
{
    public class SaveSlotsTests
    {
        string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), $"creature-slots-test-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = directory;
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DirectoryOverride = null;
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }

        static SaveData Save(int day, string name = "Pip", int level = 2) => new()
        {
            day = day,
            hour = 9.5f,
            player = new PlayerSave { level = level },
            creature = new CreatureSave { name = name, speciesId = "riptide", stage = nameof(LifeStage.Adult), generation = 3 },
        };

        [Test]
        public void EachSlot_HasItsOwnFile_UnderTheSaveFolder()
        {
            Assert.AreEqual(Path.Combine(directory, "save-slot1.json"), SaveService.SlotPath(1));
            Assert.AreEqual(Path.Combine(directory, "save-slot3.json"), SaveService.SlotPath(3));
            Assert.AreEqual(SaveService.SlotPath(1), SaveService.DefaultPath, "slot 1 is the file older builds used");
        }

        [Test]
        public void ANewInstall_ListsThreeEmptySlots()
        {
            var slots = SaveSlots.List();

            Assert.AreEqual(SaveService.SlotCount, slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                Assert.AreEqual(i + 1, slots[i].slot);
                Assert.IsFalse(slots[i].used);
            }
            Assert.IsNull(SaveSlots.MostRecent(slots));
        }

        [Test]
        public void ASavedSlot_ListsWithItsSummary()
        {
            SaveService.SaveToFile(Save(day: 12), SaveService.SlotPath(2));

            var slot = SaveSlots.List()[1];

            Assert.IsTrue(slot.used);
            Assert.IsFalse(slot.unreadable);
            Assert.AreEqual("Pip", slot.creatureName);
            Assert.AreEqual("riptide", slot.form, "the id, when there's no registry to name it");
            Assert.AreEqual(3, slot.generation);
            Assert.AreEqual(12, slot.day);
            Assert.AreEqual(2, slot.trainerLevel);
            Assert.IsNotNull(slot.savedAtUtc);
            Assert.Less((DateTime.UtcNow - slot.savedAtUtc.Value).TotalMinutes, 1.0);
            Assert.IsFalse(SaveSlots.List()[0].used);
        }

        [Test]
        public void AnEgg_ShowsAsAnEgg()
        {
            var data = Save(1);
            data.creature.stage = nameof(LifeStage.Egg);

            Assert.AreEqual("Egg", SaveSlots.Describe(1, data).form);
        }

        [Test]
        public void Deleting_EmptiesTheSlot()
        {
            SaveService.SaveToFile(Save(5), SaveService.SlotPath(3));
            Assert.IsTrue(SaveSlots.List()[2].used);

            SaveSlots.Delete(3);

            Assert.IsFalse(SaveSlots.List()[2].used);
        }

        [Test]
        public void MostRecent_IsTheLastSaved()
        {
            var older = Save(1);
            var newer = Save(2);
            SaveService.SaveToFile(older, SaveService.SlotPath(1));
            SaveService.SaveToFile(newer, SaveService.SlotPath(3));
            // Make the times unambiguous rather than relying on the clock between two writes.
            older.savedAtUtc = "2026-01-01T00:00:00.0000000Z";
            newer.savedAtUtc = "2026-06-01T00:00:00.0000000Z";
            File.WriteAllText(SaveService.SlotPath(1), SaveService.ToJson(older));
            File.WriteAllText(SaveService.SlotPath(3), SaveService.ToJson(newer));

            Assert.AreEqual(3, SaveSlots.MostRecent(SaveSlots.List()).slot);
        }

        [Test]
        public void ASaveWithoutATimestamp_StillLists_AndCountsAsOldest()
        {
            File.WriteAllText(SaveService.SlotPath(1), "{\"version\":5,\"day\":4,\"creature\":{\"name\":\"Old\"}}");
            SaveService.SaveToFile(Save(9), SaveService.SlotPath(2));

            var slots = SaveSlots.List();

            Assert.IsTrue(slots[0].used);
            Assert.IsNull(slots[0].savedAtUtc);
            Assert.AreEqual(4, slots[0].day);
            Assert.AreEqual(2, SaveSlots.MostRecent(slots).slot);
        }

        [Test]
        public void AnUnreadableFile_ShowsAsUsedButUnreadable()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(SaveService.SlotPath(1), "not json {");

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Could not read the save"));
            var slot = SaveSlots.List()[0];

            Assert.IsTrue(slot.used);
            Assert.IsTrue(slot.unreadable);
            Assert.IsNull(SaveSlots.MostRecent(new[] { slot }));
        }
    }
}
