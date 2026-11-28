using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>
    /// Single source of truth for a creature's combat stats, behavioral stats and per-command
    /// mastery. Compliance, nutrition, evolution and work suitability all read from here, so
    /// stat math should go through this API rather than living in each system.
    /// </summary>
    /// <remarks>
    /// Edits made in the Inspector bypass <see cref="StatChanged"/>. Systems should read stats
    /// when they need them instead of caching values from the event.
    /// </remarks>
    [Serializable]
    public class CreatureStats
    {
        public const float CombatMax = 999f;
        public const float BehavioralMax = 100f;
        public const float MasteryMax = 100f;

        public static readonly IReadOnlyList<StatId> All = (StatId[])Enum.GetValues(typeof(StatId));

        [Header("Combat")]
        [SerializeField, Range(1f, CombatMax)] float maxHP = 50f;
        [SerializeField, Range(0f, CombatMax)] float stamina = 100f;
        [SerializeField, Range(0f, CombatMax)] float attack = 10f;
        [SerializeField, Range(0f, CombatMax)] float defense = 10f;
        [SerializeField, Range(0f, CombatMax)] float speed = 10f;

        [Header("Behavioral")]
        [SerializeField, Range(0f, BehavioralMax)] float obedience = 50f;
        [SerializeField, Range(0f, BehavioralMax)] float discipline = 50f;
        [SerializeField, Range(0f, BehavioralMax)] float intelligence = 50f;
        [SerializeField, Range(0f, BehavioralMax)] float loyalty = 50f;
        [SerializeField, Range(0f, BehavioralMax)] float stress;

        [Header("Command Mastery")]
        [SerializeField] List<CommandMastery> mastery = new();

        /// <summary>Raised with (stat, oldValue, newValue) whenever a stat changes through this API.</summary>
        public event Action<StatId, float, float> StatChanged;

        /// <summary>Raised with (commandId, oldValue, newValue) whenever a mastery value changes.</summary>
        public event Action<string, float, float> MasteryChanged;

        public IReadOnlyList<CommandMastery> MasteryEntries => mastery;

        public static bool IsBehavioral(StatId id) => id >= StatId.Obedience;
        public static float GetMin(StatId id) => id == StatId.MaxHP ? 1f : 0f;
        public static float GetMax(StatId id) => IsBehavioral(id) ? BehavioralMax : CombatMax;

        public float Get(StatId id) => Field(id);

        public void Set(StatId id, float value)
        {
            ref float field = ref Field(id);
            float old = field;
            float clamped = Mathf.Clamp(value, GetMin(id), GetMax(id));
            if (old == clamped)
                return;

            field = clamped;
            StatChanged?.Invoke(id, old, clamped);
        }

        public void Add(StatId id, float delta) => Set(id, Get(id) + delta);

        /// <summary>Mastery of a command, 0 if the creature has never used it.</summary>
        public float GetMastery(string commandId)
        {
            var entry = FindMastery(commandId);
            return entry != null ? entry.Value : 0f;
        }

        public void SetMastery(string commandId, float value)
        {
            if (string.IsNullOrEmpty(commandId))
                throw new ArgumentException("Command id is required.", nameof(commandId));

            var entry = FindMastery(commandId);
            if (entry == null)
            {
                entry = new CommandMastery(commandId, 0f);
                mastery.Add(entry);
            }

            float old = entry.Value;
            float clamped = Mathf.Clamp(value, 0f, MasteryMax);
            if (old == clamped)
                return;

            entry.Value = clamped;
            MasteryChanged?.Invoke(commandId, old, clamped);
        }

        public void AddMastery(string commandId, float delta) =>
            SetMastery(commandId, GetMastery(commandId) + delta);

        /// <summary>Overwrites every stat and mastery value with <paramref name="other"/>'s.</summary>
        public void CopyFrom(CreatureStats other)
        {
            foreach (var id in All)
                Set(id, other.Get(id));

            mastery.Clear();
            foreach (var entry in other.mastery)
                mastery.Add(new CommandMastery(entry.CommandId, entry.Value));
        }

        public CreatureStats Clone()
        {
            var copy = new CreatureStats();
            copy.CopyFrom(this);
            return copy;
        }

        CommandMastery FindMastery(string commandId)
        {
            foreach (var entry in mastery)
                if (entry.CommandId == commandId)
                    return entry;
            return null;
        }

        ref float Field(StatId id)
        {
            switch (id)
            {
                case StatId.MaxHP: return ref maxHP;
                case StatId.Stamina: return ref stamina;
                case StatId.Attack: return ref attack;
                case StatId.Defense: return ref defense;
                case StatId.Speed: return ref speed;
                case StatId.Obedience: return ref obedience;
                case StatId.Discipline: return ref discipline;
                case StatId.Intelligence: return ref intelligence;
                case StatId.Loyalty: return ref loyalty;
                case StatId.Stress: return ref stress;
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }
    }

    [Serializable]
    public class CommandMastery
    {
        [SerializeField] string commandId;
        [SerializeField, Range(0f, CreatureStats.MasteryMax)] float value;

        public CommandMastery(string commandId, float value)
        {
            this.commandId = commandId;
            this.value = value;
        }

        public string CommandId => commandId;

        public float Value
        {
            get => value;
            internal set => this.value = value;
        }
    }
}
