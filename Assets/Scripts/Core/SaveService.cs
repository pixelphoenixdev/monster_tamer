using System;
using System.IO;
using CreatureGame.Battle;
using CreatureGame.Creatures;
using Newtonsoft.Json;
using UnityEngine;

namespace CreatureGame.Core
{
    /// <summary>
    /// Turns the run into JSON and back (architecture-decisions.md §5). Writing goes through a
    /// temporary file so a crash mid-save can't leave a half-written save behind.
    /// </summary>
    public static class SaveService
    {
        /// <summary>How many save slots the main menu offers.</summary>
        public const int SlotCount = 3;

        /// <summary>
        /// Tests that load real scenes point this at a temporary folder, so a session they start can
        /// neither read nor overwrite the player's saves. Null means the normal location.
        /// </summary>
        public static string DirectoryOverride { get; set; }

        static string SaveDirectory => DirectoryOverride ?? Application.persistentDataPath;

        public static string SlotFileName(int slot) => $"save-slot{slot}.json";

        /// <summary>Where a slot's save lives. Slot 1 is the file older builds always used.</summary>
        public static string SlotPath(int slot) => Path.Combine(SaveDirectory, SlotFileName(slot));

        public static string DefaultPath => SlotPath(1);

        public static SaveData Capture(GameClock clock, CreatureState creature, PlayerProgress player, Base.HomeBase home = null,
            Overworld.WorldState world = null)
        {
            var data = new SaveData
            {
                day = clock.Day,
                hour = clock.Hour,
                player = new PlayerSave { level = player.Level, xp = player.Xp },
                creature = new CreatureSave
                {
                    name = creature.Name,
                    speciesId = creature.Species != null ? creature.Species.Id : null,
                    stage = creature.Stage.ToString(),
                    ageDays = creature.AgeDays,
                    dayOfStage = creature.DayOfStage,
                    generation = creature.Generation,
                    battlesFought = creature.BattlesFought,
                    talent = creature.Talent,
                    fullness = creature.Fullness,
                    fatigue = creature.Fatigue,
                    sleepiness = creature.Sleepiness,
                    hpFraction = creature.HpFraction,
                    protein = creature.GetNutrient(Nutrient.Protein),
                    carbs = creature.GetNutrient(Nutrient.Carbs),
                    fat = creature.GetNutrient(Nutrient.Fat),
                    fiber = creature.GetNutrient(Nutrient.Fiber),
                    isAsleep = creature.IsAsleep,
                    sleepUntilHour = creature.SleepUntilHour,
                    sleepKind = creature.SleepKind.ToString(),
                    injured = creature.IsInjured,
                    feedbackPending = creature.FeedbackPending,
                    trainingsSinceRest = creature.TrainingsSinceRest,
                },
            };

            foreach (var id in player.DiscoveredBranchIds)
                data.player.discoveredBranches.Add(id);

            foreach (var stat in CreatureStats.All)
                data.creature.stats.Add(new StatSave { stat = stat.ToString(), value = creature.Stats.Get(stat) });
            if (creature.ParentStats != null)
                foreach (var stat in CreatureStats.All)
                    data.creature.parentStats.Add(new StatSave { stat = stat.ToString(), value = creature.ParentStats.Get(stat) });
            foreach (var mastery in creature.Stats.MasteryEntries)
                data.creature.mastery.Add(new MasterySave { commandId = mastery.CommandId, value = mastery.Value });
            foreach (var buff in creature.Buffs)
                data.creature.buffs.Add(new BuffSave { stat = buff.stat.ToString(), amount = buff.amount, expiresAtHour = buff.expiresAtHour, source = buff.source });
            foreach (var effect in creature.Wellness)
                data.creature.wellness.Add(new WellnessSave { kind = effect.kind.ToString(), expiresAtHour = effect.expiresAtHour });
            foreach (var command in creature.KnownCommands)
                data.creature.knownCommands.Add(command.Id);
            foreach (var skill in creature.KnownSkills)
                data.creature.knownSkills.Add(skill.Id);
            foreach (var skill in creature.EquippedSkills)
                data.creature.equippedSkills.Add(skill.Id);

            if (home != null)
                CaptureBase(data.home, home);
            // A deep copy, so the save doesn't change as play carries on.
            if (world != null)
                data.world = JsonConvert.DeserializeObject<Overworld.WorldState>(JsonConvert.SerializeObject(world));
            return data;
        }

        static void CaptureBase(BaseSave saved, Base.HomeBase home)
        {
            foreach (var entry in home.Stock.Counts)
                saved.stock.Add(new StockSave { id = entry.Key, count = entry.Value });
            foreach (var entry in home.Tray.Counts)
                saved.tray.Add(new StockSave { id = entry.Key, count = entry.Value });
            foreach (var plot in home.Plots)
                saved.plots.Add(new PlotSave
                {
                    cropId = plot.Crop != null ? plot.Crop.Id : null,
                    water = plot.Water,
                    growth = plot.Growth,
                    autoCropId = plot.AutoCrop != null ? plot.AutoCrop.Id : null,
                });
            foreach (var worker in home.Crew)
                saved.crew.Add(new CrewSave
                {
                    name = worker.Name,
                    speciesId = worker.Species != null ? worker.Species.Id : null,
                    jobId = worker.Job != null ? worker.Job.Id : null,
                    taming = worker.Taming,
                    daysUnfed = worker.DaysUnfed,
                    rank = worker.Rank,
                    rankPoints = worker.RankPoints,
                    companion = worker == home.Companion,
                });
            foreach (var building in home.Buildings)
                saved.buildings.Add(building.Id);
            saved.coins = home.Coins;
            saved.upgrades = home.Upgrades;
            saved.trainingStation = home.TrainingStationUpgrades;
            foreach (var essence in home.Essences)
                saved.essences.Add(new EssenceSave
                {
                    speciesId = essence.Species != null ? essence.Species.Id : null,
                    tier = essence.Tier,
                    count = essence.Count,
                });
        }

        public static void Restore(SaveData data, GameClock clock, CreatureState creature, PlayerProgress player, ContentRegistry content) =>
            Restore(data, clock, creature, player, null, content);

        public static void Restore(SaveData data, GameClock clock, CreatureState creature, PlayerProgress player, Base.HomeBase home, ContentRegistry content,
            Overworld.WorldState world = null)
        {
            data = Migrate(data);
            clock.SetTime(data.day, data.hour);
            player.Restore(data.player.level, data.player.xp, data.player.discoveredBranches);

            var saved = data.creature;
            creature.ClearForLoad();
            creature.SetName(saved.name);
            creature.SetSpeciesDirect(content.Get<CreatureSpeciesDefinition>(saved.speciesId));
            creature.Stage = Enum.TryParse(saved.stage, out LifeStage stage) ? stage : LifeStage.Juvenile;
            creature.AgeDays = saved.ageDays;
            creature.DayOfStage = saved.dayOfStage;
            creature.Generation = saved.generation;
            creature.BattlesFought = saved.battlesFought;
            creature.Talent = saved.talent;
            creature.Fullness = saved.fullness;
            creature.Fatigue = saved.fatigue;
            creature.Sleepiness = saved.sleepiness;
            creature.HpFraction = saved.hpFraction;
            creature.SetNutrients(saved.protein, saved.carbs, saved.fat, saved.fiber);
            creature.IsAsleep = saved.isAsleep;
            creature.SleepUntilHour = saved.sleepUntilHour;
            creature.SleepKind = Enum.TryParse(saved.sleepKind, out BedOption sleepKind) ? sleepKind : BedOption.Nap;
            creature.IsInjured = saved.injured;
            creature.FeedbackPending = saved.feedbackPending;
            creature.TrainingsSinceRest = saved.trainingsSinceRest;

            foreach (var stat in saved.stats)
                if (Enum.TryParse(stat.stat, out StatId id))
                    creature.Stats.Set(id, stat.value);
            if (saved.parentStats != null && saved.parentStats.Count > 0)
            {
                creature.ParentStats = new CreatureStats();
                foreach (var stat in saved.parentStats)
                    if (Enum.TryParse(stat.stat, out StatId id))
                        creature.ParentStats.Set(id, stat.value);
            }
            foreach (var mastery in saved.mastery)
                creature.Stats.SetMastery(mastery.commandId, mastery.value);
            foreach (var buff in saved.buffs)
                if (Enum.TryParse(buff.stat, out StatId id))
                    creature.AddBuff(new ActiveBuff { stat = id, amount = buff.amount, expiresAtHour = buff.expiresAtHour, source = buff.source });
            if (saved.wellness != null)
                foreach (var effect in saved.wellness)
                    if (Enum.TryParse(effect.kind, out WellnessKind kind))
                        creature.AddWellness(new WellnessEffect { kind = kind, expiresAtHour = effect.expiresAtHour });
            foreach (var id in saved.knownCommands)
                creature.Learn(content.Get<CommandDefinition>(id));
            foreach (var id in saved.knownSkills)
                creature.LearnSkill(content.Get<SkillDefinition>(id));
            foreach (var id in saved.equippedSkills)
                creature.EquipDirect(content.Get<SkillDefinition>(id));

            // A version 1 save has no base section; leave the new base as it was set up.
            if (home != null && data.home != null)
                RestoreBase(data.home, home, content);

            if (world != null)
            {
                world.maps.Clear();
                if (data.world != null)
                    world.maps.AddRange(data.world.maps);
            }
        }

        static void RestoreBase(BaseSave saved, Base.HomeBase home, ContentRegistry content)
        {
            home.ClearForLoad();
            foreach (var entry in saved.stock)
                home.Stock.Restore(entry.id, entry.count);
            if (saved.tray != null)
                foreach (var entry in saved.tray)
                    home.Tray.Restore(entry.id, entry.count);
            foreach (var plot in saved.plots)
                home.RestorePlot(content.Get<Base.CropDefinition>(plot.cropId), plot.water, plot.growth,
                    content.Get<Base.CropDefinition>(plot.autoCropId));
            foreach (var worker in saved.crew)
            {
                var restored = new Base.BaseCreature(worker.name, content.Get<CreatureSpeciesDefinition>(worker.speciesId), worker.taming)
                {
                    Job = content.Get<Base.JobDefinition>(worker.jobId),
                    DaysUnfed = worker.daysUnfed,
                    Rank = Math.Max(1, worker.rank),
                    RankPoints = worker.rankPoints,
                };
                home.RestoreCrew(restored);
                if (worker.companion)
                    home.RestoreCompanion(restored);
            }
            foreach (var id in saved.buildings)
                home.RestoreBuilding(content.Get<Base.BuildingDefinition>(id));
            home.RestoreCoins(saved.coins);
            home.RestoreUpgrades(saved.upgrades);
            home.RestoreTrainingStation(saved.trainingStation);
            if (saved.essences != null)
                foreach (var essence in saved.essences)
                    home.RestoreEssence(content.Get<CreatureSpeciesDefinition>(essence.speciesId), essence.tier, essence.count);
        }

        public static string ToJson(SaveData data) => JsonConvert.SerializeObject(data, Formatting.Indented);

        public static SaveData FromJson(string json) => Migrate(JsonConvert.DeserializeObject<SaveData>(json));

        /// <summary>Brings an older save up to the current version. One step per version bump.</summary>
        static SaveData Migrate(SaveData data)
        {
            if (data == null)
                return null;

            if (data.version < 2)
                data.home = null; // predates the home base, so there's nothing to restore

            // Hauling became Scavenging; its workers carry on under the new job.
            if (data.version < 8 && data.home != null)
                foreach (var worker in data.home.crew)
                    if (worker.jobId == "hauling")
                        worker.jobId = "scavenging";

            data.version = SaveData.CurrentVersion;
            return data;
        }

        public static void SaveToFile(SaveData data, string path = null)
        {
            path ??= DefaultPath;
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            data.savedAtUtc = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, ToJson(data));
            File.Copy(temporary, path, overwrite: true);
            File.Delete(temporary);
        }

        public static bool TryLoadFromFile(out SaveData data, string path = null)
        {
            path ??= DefaultPath;
            data = null;
            if (!File.Exists(path))
                return false;

            try
            {
                data = FromJson(File.ReadAllText(path));
                return data != null;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Could not read the save at {path}: {exception.Message}");
                return false;
            }
        }

        public static bool SaveExists(string path = null) => File.Exists(path ?? DefaultPath);
    }
}
