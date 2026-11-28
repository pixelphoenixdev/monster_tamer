using System;
using System.Collections.Generic;
using CreatureGame.Battle;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>A temporary stat bonus from food, lasting a number of game hours.</summary>
    [Serializable]
    public class ActiveBuff
    {
        public StatId stat;
        public float amount;
        /// <summary>In <see cref="Core.GameClock.TotalHours"/>.</summary>
        public float expiresAtHour;
        public string source;
    }

    /// <summary>
    /// Everything about the raised creature that outlives a scene: stats, care meters, banked
    /// nutrients, food buffs and known commands. It is plain data. The rules that change it
    /// live in <see cref="Care.CareSystem"/>, and it is the natural unit for save data later.
    /// </summary>
    [Serializable]
    public class CreatureState
    {
        public const float MeterMax = 100f;

        [SerializeField] string name;
        [SerializeField] CreatureSpeciesDefinition species;
        [SerializeField] CreatureStats stats = new();

        [SerializeField, Range(0f, MeterMax)] float fullness = 60f;
        [SerializeField, Range(0f, MeterMax)] float fatigue;
        [SerializeField, Range(0f, MeterMax)] float sleepiness;
        [SerializeField, Range(0f, 1f)] float hpFraction = 1f;

        [SerializeField, Range(0f, MeterMax)] float protein;
        [SerializeField, Range(0f, MeterMax)] float carbs;
        [SerializeField, Range(0f, MeterMax)] float fat;
        [SerializeField, Range(0f, MeterMax)] float fiber;

        [SerializeField] List<ActiveBuff> buffs = new();
        [SerializeField] List<WellnessEffect> wellness = new();
        [SerializeField] List<CommandDefinition> knownCommands = new();
        [SerializeField] List<SkillDefinition> knownSkills = new();
        [SerializeField] List<SkillDefinition> equippedSkills = new();

        [SerializeField] bool isAsleep;
        [SerializeField] float sleepUntilHour;
        [SerializeField] BedOption sleepKind;
        [SerializeField] bool injured;
        [SerializeField] bool feedbackPending;
        [SerializeField] int trainingsSinceRest;

        [Header("Life (GDD §5.1)")]
        [SerializeField] LifeStage stage = LifeStage.Juvenile;
        [SerializeField] int ageDays;
        [SerializeField] int dayOfStage;
        [SerializeField] int generation = 1;
        [SerializeField] int battlesFought;
        [SerializeField, Tooltip("Inherited growth rate: multiplies training gains (GDD §5.7).")]
        float talent = 1f;

        public string Name => name;
        public CreatureSpeciesDefinition Species => species;
        public CreatureStats Stats => stats;

        /// <summary>0-100. A creature at or above the full threshold can't eat.</summary>
        public float Fullness { get => fullness; set => fullness = Mathf.Clamp(value, 0f, MeterMax); }

        /// <summary>0-100. Builds while awake, cleared by sleep.</summary>
        public float Fatigue { get => fatigue; set => fatigue = Mathf.Clamp(value, 0f, MeterMax); }

        /// <summary>
        /// 0-100. The need to sleep, apart from Fatigue: it builds with every waking hour whatever the
        /// creature does, and only sleep brings it down. High enough, and the creature is Sleepy.
        /// </summary>
        public float Sleepiness { get => sleepiness; set => sleepiness = Mathf.Clamp(value, 0f, MeterMax); }

        /// <summary>0-1, carried between battles; restored by nursing and sleep.</summary>
        public float HpFraction { get => hpFraction; set => hpFraction = Mathf.Clamp01(value); }

        public bool IsAsleep { get => isAsleep; set => isAsleep = value; }

        /// <summary>
        /// When a sleep ends, in <see cref="Core.GameClock.TotalHours"/>: morning for a night in
        /// bed, the end of a nap. 0 while awake (a sleep with 0 ends at once).
        /// Kept on the creature and saved, so a sleep always ends even across a reload.
        /// </summary>
        public float SleepUntilHour { get => sleepUntilHour; set => sleepUntilHour = Mathf.Max(0f, value); }

        /// <summary>Hurt badly enough to fight below its best until a proper sleep (not a nap) heals it.</summary>
        public bool IsInjured { get => injured; set => injured = value; }

        /// <summary>What kind of sleep the current one is, for what waking up brings. Meaningless while awake.</summary>
        public BedOption SleepKind { get => sleepKind; set => sleepKind = value; }

        /// <summary>True after a battle until the player praises or corrects the creature.</summary>
        public bool FeedbackPending { get => feedbackPending; set => feedbackPending = value; }

        /// <summary>Exertions (training, battles) since the last rest, for overtraining stress.</summary>
        public int TrainingsSinceRest { get => trainingsSinceRest; set => trainingsSinceRest = Mathf.Max(0, value); }

        public IReadOnlyList<ActiveBuff> Buffs => buffs;
        public IReadOnlyList<WellnessEffect> Wellness => wellness;
        public IReadOnlyList<CommandDefinition> KnownCommands => knownCommands;
        public IReadOnlyList<SkillDefinition> KnownSkills => knownSkills;
        public IReadOnlyList<SkillDefinition> EquippedSkills => equippedSkills;

        public LifeStage Stage { get => stage; set => stage = value; }
        /// <summary>Whole days lived, including as an egg.</summary>
        public int AgeDays { get => ageDays; set => ageDays = Mathf.Max(0, value); }
        public int DayOfStage { get => dayOfStage; set => dayOfStage = Mathf.Max(0, value); }
        public int Generation { get => generation; set => generation = Mathf.Max(1, value); }
        public int BattlesFought { get => battlesFought; set => battlesFought = Mathf.Max(0, value); }

        /// <summary>Inherited growth rate, multiplying training gains.</summary>
        public float Talent { get => talent; set => talent = Mathf.Max(0.1f, value); }

        /// <summary>
        /// The previous generation's stats as they were when it died, carried by the egg so the
        /// hatchling can take after its parent stat by stat. Null for a first generation.
        /// </summary>
        public CreatureStats ParentStats { get; set; }

        public bool IsAlive => stage != LifeStage.Dead;

        public static CreatureState Create(CreatureSpeciesDefinition species, string name)
        {
            var state = new CreatureState
            {
                name = name,
                stats = species != null ? species.CreateStats() : new CreatureStats(),
                stage = species != null ? species.LifeStage : LifeStage.Juvenile,
            };

            state.SetSpecies(species);
            if (species != null)
                foreach (var command in species.StartingCommands)
                    state.Learn(command);
            return state;
        }

        /// <summary>
        /// Becomes a form: learns its skill pool and equips what fits (GDD §6.1). Stat bonuses
        /// for evolving are applied by the lifecycle, not here.
        /// </summary>
        public void SetSpecies(CreatureSpeciesDefinition newSpecies)
        {
            species = newSpecies;
            if (newSpecies == null)
                return;

            foreach (var skill in newSpecies.SkillPool)
            {
                if (!knownSkills.Contains(skill))
                    knownSkills.Add(skill);
                if (!equippedSkills.Contains(skill) && equippedSkills.Count < Battle.Combatant.MaxEquippedSkills)
                    equippedSkills.Add(skill);
            }
        }

        public bool IsEquipped(SkillDefinition skill) => equippedSkills.Contains(skill);

        /// <summary>Equips or unequips a known skill. Returns false when all slots are taken.</summary>
        public bool ToggleEquipped(SkillDefinition skill)
        {
            if (equippedSkills.Remove(skill))
                return true;
            if (!knownSkills.Contains(skill) || equippedSkills.Count >= Battle.Combatant.MaxEquippedSkills)
                return false;

            equippedSkills.Add(skill);
            return true;
        }

        /// <summary>
        /// Becomes the egg the previous creature left behind: a clean slate apart from the name,
        /// the generation count, the inherited growth rate and a record of the parent's stats (GDD §5.7).
        /// </summary>
        public void ResetAsEgg(float inheritedTalent)
        {
            ParentStats = stats.Clone();
            stats = new CreatureStats();
            species = null;
            stage = LifeStage.Egg;
            generation++;
            talent = Mathf.Max(0.1f, inheritedTalent);

            ageDays = 0;
            dayOfStage = 0;
            battlesFought = 0;
            buffs.Clear();
            wellness.Clear();
            knownCommands.Clear();
            knownSkills.Clear();
            equippedSkills.Clear();

            fullness = 60f;
            fatigue = 0f;
            sleepiness = 0f;
            hpFraction = 1f;
            protein = carbs = fat = fiber = 0f;
            isAsleep = false;
            sleepUntilHour = 0f;
            sleepKind = BedOption.Nap;
            injured = false;
            feedbackPending = false;
            trainingsSinceRest = 0;
        }

        public void LearnSkill(SkillDefinition skill)
        {
            if (skill != null && !knownSkills.Contains(skill))
                knownSkills.Add(skill);
        }

        /// <summary>Empties everything a save restores exactly, so loading can't leave stale entries.</summary>
        internal void ClearForLoad()
        {
            ParentStats = null;
            buffs.Clear();
            wellness.Clear();
            knownCommands.Clear();
            knownSkills.Clear();
            equippedSkills.Clear();
        }

        internal void SetName(string value) => name = value;

        /// <summary>Sets the form without learning its pool, for loading a save.</summary>
        internal void SetSpeciesDirect(CreatureSpeciesDefinition value) => species = value;

        internal void EquipDirect(SkillDefinition skill)
        {
            if (skill != null && !equippedSkills.Contains(skill))
                equippedSkills.Add(skill);
        }

        internal void SetNutrients(float protein, float carbs, float fat, float fiber)
        {
            this.protein = Mathf.Clamp(protein, 0f, MeterMax);
            this.carbs = Mathf.Clamp(carbs, 0f, MeterMax);
            this.fat = Mathf.Clamp(fat, 0f, MeterMax);
            this.fiber = Mathf.Clamp(fiber, 0f, MeterMax);
        }

        public float GetNutrient(Nutrient nutrient) => nutrient switch
        {
            Nutrient.Protein => protein,
            Nutrient.Carbs => carbs,
            Nutrient.Fat => fat,
            Nutrient.Fiber => fiber,
            _ => 0f,
        };

        public void AddNutrient(Nutrient nutrient, float amount)
        {
            float value = Mathf.Clamp(GetNutrient(nutrient) + amount, 0f, MeterMax);
            switch (nutrient)
            {
                case Nutrient.Protein: protein = value; break;
                case Nutrient.Carbs: carbs = value; break;
                case Nutrient.Fat: fat = value; break;
                case Nutrient.Fiber: fiber = value; break;
            }
        }

        /// <summary>Adds a buff, replacing any existing buff on the same stat (food buffs don't stack).</summary>
        public void AddBuff(ActiveBuff buff)
        {
            buffs.RemoveAll(b => b.stat == buff.stat);
            buffs.Add(buff);
        }

        /// <summary>Removes buffs that have run out and returns them.</summary>
        public List<ActiveBuff> RemoveExpiredBuffs(float nowHours)
        {
            var expired = buffs.FindAll(b => nowHours >= b.expiresAtHour);
            buffs.RemoveAll(b => nowHours >= b.expiresAtHour);
            return expired;
        }

        /// <summary>Adds a wellness effect, replacing one of the same kind (a fresh one restarts the clock).</summary>
        public void AddWellness(WellnessEffect effect)
        {
            wellness.RemoveAll(w => w.kind == effect.kind);
            wellness.Add(effect);
        }

        public bool HasWellness(WellnessKind kind) => wellness.Exists(w => w.kind == kind);

        /// <summary>Removes wellness effects that have run out and returns them.</summary>
        public List<WellnessEffect> RemoveExpiredWellness(float nowHours)
        {
            var expired = wellness.FindAll(w => nowHours >= w.expiresAtHour);
            wellness.RemoveAll(w => nowHours >= w.expiresAtHour);
            return expired;
        }

        public float BuffTotal(StatId stat)
        {
            float total = 0f;
            foreach (var buff in buffs)
                if (buff.stat == stat)
                    total += buff.amount;
            return total;
        }

        /// <summary>A copy of the stats with food buffs applied, for use in battle.</summary>
        public CreatureStats BuildEffectiveStats()
        {
            var effective = stats.Clone();
            foreach (var buff in buffs)
                effective.Add(buff.stat, buff.amount);
            return effective;
        }

        public bool Knows(CommandDefinition command) => knownCommands.Contains(command);

        public void Learn(CommandDefinition command)
        {
            if (command != null && !knownCommands.Contains(command))
                knownCommands.Add(command);
        }
    }
}
