using System;
using System.Collections.Generic;

namespace CreatureGame.Core
{
    /// <summary>
    /// The saved game (architecture-decisions.md §5). Plain data only: content is referenced by
    /// <see cref="GameDefinition.Id"/>, never by asset reference, and every save carries the
    /// version it was written with so old saves can be migrated.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>
        /// 2 added the home base. Saves from version 1 have no base section.
        /// 3 added coins, essence and crew rank; older saves load with the starting purse and rank 1.
        /// 4 added base upgrades; older saves load with none.
        /// 5 added an egg's parent stats and each plot's auto-plant crop; older saves load with neither.
        /// 6 added the overworld: the creature's Sleepiness (older saves load wide awake, at 0), the kind
        /// of sleep it's in, its wellness effects (none in older saves), whether it's injured (not, in older saves)
        /// and the world's maps.
        /// 7 added the training station's upgrades; older saves load with none.
        /// 8 added the companion (a crew flag) and renamed the Hauling job to Scavenging: crew on
        /// "hauling" in older saves load as scavengers.
        /// </summary>
        public const int CurrentVersion = 8;

        public int version = CurrentVersion;
        /// <summary>When the save was last written (round-trip "o" format, UTC). Null in older saves.</summary>
        public string savedAtUtc;
        public int day = 1;
        public float hour = 8f;
        public PlayerSave player = new();
        public CreatureSave creature = new();
        public BaseSave home = new();
        /// <summary>Today's chests, enemies and beds on each map. Empty in older saves: every map generates fresh.</summary>
        public Overworld.WorldState world = new();
    }

    [Serializable]
    public class BaseSave
    {
        public List<StockSave> stock = new();
        public List<StockSave> tray = new();
        public List<PlotSave> plots = new();
        public List<CrewSave> crew = new();
        public List<string> buildings = new();
        /// <summary>-1 when the save predates coins.</summary>
        public int coins = -1;
        public List<EssenceSave> essences = new();
        public int upgrades;
        public int trainingStation;
    }

    [Serializable]
    public class EssenceSave
    {
        public string speciesId;
        public int tier = 1;
        public int count;
    }

    [Serializable]
    public class StockSave
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class PlotSave
    {
        public string cropId;
        public float water;
        public float growth;
        /// <summary>What a gardener plants here when it's empty. Null for nothing.</summary>
        public string autoCropId;
    }

    [Serializable]
    public class CrewSave
    {
        public string name;
        public string speciesId;
        public string jobId;
        public float taming;
        public int daysUnfed;
        public int rank = 1;
        public float rankPoints;
        /// <summary>Out in the world with the trainer. At most one; false in older saves.</summary>
        public bool companion;
    }

    [Serializable]
    public class PlayerSave
    {
        public int level = 1;
        public int xp;
        public List<string> discoveredBranches = new();
    }

    [Serializable]
    public class CreatureSave
    {
        public string name;
        public string speciesId;
        public string stage;
        public int ageDays;
        public int dayOfStage;
        public int generation = 1;
        public int battlesFought;
        public float talent = 1f;

        public float fullness;
        public float fatigue;
        /// <summary>Older saves have 0: they load wide awake.</summary>
        public float sleepiness;
        public float hpFraction = 1f;
        public float protein, carbs, fat, fiber;

        public bool isAsleep;
        /// <summary>When the sleep ends, in total hours. 0 while awake; an old collapse sleep with 0 ends at once.</summary>
        public float sleepUntilHour;
        /// <summary>The <see cref="Creatures.BedOption"/> of the current sleep. Null in older saves (read as a nap).</summary>
        public string sleepKind;
        public bool injured;
        public bool feedbackPending;
        public int trainingsSinceRest;

        public List<StatSave> stats = new();
        /// <summary>An egg's parent's stats at death, for the hatchling to take after. Empty otherwise.</summary>
        public List<StatSave> parentStats = new();
        public List<MasterySave> mastery = new();
        public List<BuffSave> buffs = new();
        public List<WellnessSave> wellness = new();
        public List<string> knownCommands = new();
        public List<string> knownSkills = new();
        public List<string> equippedSkills = new();
    }

    [Serializable]
    public class StatSave
    {
        public string stat;
        public float value;
    }

    [Serializable]
    public class MasterySave
    {
        public string commandId;
        public float value;
    }

    [Serializable]
    public class WellnessSave
    {
        public string kind;
        public float expiresAtHour;
    }

    [Serializable]
    public class BuffSave
    {
        public string stat;
        public float amount;
        public float expiresAtHour;
        public string source;
    }
}
