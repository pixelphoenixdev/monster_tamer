using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CreatureGame.Creatures;

namespace CreatureGame.Core
{
    /// <summary>What the main menu shows about one save slot.</summary>
    public class SlotSummary
    {
        public int slot;
        /// <summary>False for an empty slot; the other fields are then unset.</summary>
        public bool used;
        /// <summary>A file is there but couldn't be read.</summary>
        public bool unreadable;
        public string creatureName;
        /// <summary>The creature's current form, or "Egg".</summary>
        public string form;
        public int generation;
        public int day;
        public float hour;
        public int trainerLevel;
        /// <summary>Null for saves from before timestamps were recorded.</summary>
        public DateTime? savedAtUtc;
    }

    /// <summary>The save slots as a whole: what's in each, which was played last, and clearing one out.</summary>
    public static class SaveSlots
    {
        /// <summary>Summarises a loaded save. <paramref name="content"/>, if given, turns the form's id into its name.</summary>
        public static SlotSummary Describe(int slot, SaveData data, ContentRegistry content = null)
        {
            var creature = data.creature ?? new CreatureSave();
            bool egg = creature.stage == nameof(LifeStage.Egg);
            var species = content != null ? content.Get<CreatureSpeciesDefinition>(creature.speciesId) : null;
            return new SlotSummary
            {
                slot = slot,
                used = true,
                creatureName = creature.name,
                form = egg ? "Egg" : species != null ? species.DisplayName : creature.speciesId,
                generation = creature.generation,
                day = data.day,
                hour = data.hour,
                trainerLevel = data.player != null ? data.player.level : 1,
                savedAtUtc = ParseTime(data.savedAtUtc),
            };
        }

        /// <summary>Every slot, in order, empty or not.</summary>
        public static List<SlotSummary> List(ContentRegistry content = null)
        {
            var slots = new List<SlotSummary>();
            for (int slot = 1; slot <= SaveService.SlotCount; slot++)
            {
                string path = SaveService.SlotPath(slot);
                if (!File.Exists(path))
                    slots.Add(new SlotSummary { slot = slot });
                else if (SaveService.TryLoadFromFile(out var data, path))
                    slots.Add(Describe(slot, data, content));
                else
                    slots.Add(new SlotSummary { slot = slot, used = true, unreadable = true });
            }
            return slots;
        }

        public static void Delete(int slot)
        {
            string path = SaveService.SlotPath(slot);
            if (File.Exists(path))
                File.Delete(path);
        }

        /// <summary>The readable slot saved most recently (untimed saves count as oldest), or null if none.</summary>
        public static SlotSummary MostRecent(IEnumerable<SlotSummary> slots)
        {
            SlotSummary best = null;
            foreach (var candidate in slots)
            {
                if (!candidate.used || candidate.unreadable)
                    continue;
                if (best == null || (candidate.savedAtUtc ?? DateTime.MinValue) > (best.savedAtUtc ?? DateTime.MinValue))
                    best = candidate;
            }
            return best;
        }

        static DateTime? ParseTime(string text) =>
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time.ToUniversalTime() : null;
    }
}
