using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Battle
{
    public enum CommandKind
    {
        /// <summary>Resolved into a skill by the creature (GDD §6.4).</summary>
        Attack,
        /// <summary>An instruction that uses no skill.</summary>
        Tactical,
    }

    /// <summary>What makes a skill the best match for an attack command.</summary>
    public enum SkillCriterion
    {
        /// <summary>Whatever the creature itself prefers.</summary>
        Preference,
        FastestCast,
        HighestPower,
        LowestCost,
    }

    public enum TacticalAction
    {
        Guard,
        Retreat,
        /// <summary>Come!: run back to the trainer and wait in front of them.</summary>
        Come,
    }

    /// <summary>An instruction the player can call out in battle (GDD §6.3).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Command", fileName = "Command")]
    public class CommandDefinition : GameDefinition
    {
        [SerializeField, TextArea]
        string description;

        [SerializeField]
        CommandKind kind;

        [SerializeField, Tooltip("Attack commands: what makes a skill the best match.")]
        SkillCriterion criterion;

        [SerializeField, Tooltip("Tactical commands: what the creature does.")]
        TacticalAction tactic;

        [SerializeField, Range(0f, 1f), Tooltip("0 = trivial (Attack), 1 = most complex. Feeds the compliance roll.")]
        float complexity = 0.2f;

        [SerializeField, Min(0f), Tooltip("Seconds before this command can be issued again.")]
        float cooldownSeconds = 1f;

        [SerializeField, Min(0f), Tooltip("Attack: seconds allowed to reach the target and start the skill. Tactical: how long the order lasts.")]
        float orderDuration = 2f;

        [SerializeField, Tooltip("Tactical: the order never runs out; it holds until the player issues another command.")]
        bool holdUntilNextCommand;

        [SerializeField, Min(0f), Tooltip("Action points it costs when obeyed (half when the creature rebels, none when it ignores it). The bar needs at least 1 point for any command.")]
        float actionCost = 1f;

        [SerializeField]
        Sprite icon;

        [Header("Learning (GDD §6.5)")]
        [SerializeField, Tooltip("Every creature knows this one from the start; it's never taught.")]
        bool alwaysKnown;

        [SerializeField, Range(0f, 100f), Tooltip("Intelligence the creature needs before this command can be taught.")]
        float intelligenceRequired;

        [SerializeField, Tooltip("Command the creature must already know. Optional.")]
        CommandDefinition prerequisite;

        public string Description => description;
        public float IntelligenceRequired => intelligenceRequired;
        public CommandDefinition Prerequisite => prerequisite;
        public CommandKind Kind => kind;
        public SkillCriterion Criterion => criterion;
        public TacticalAction Tactic => tactic;
        public float Complexity => complexity;
        public float CooldownSeconds => cooldownSeconds;
        public float OrderDuration => orderDuration;
        public bool HoldUntilNextCommand => kind == CommandKind.Tactical && holdUntilNextCommand;
        public Sprite Icon => icon;
        public float ActionCost => actionCost;
        public bool AlwaysKnown => alwaysKnown;

        internal void SetActionCost(float cost) => actionCost = Mathf.Max(0f, cost);

        internal void Init(CommandKind kind, SkillCriterion criterion, TacticalAction tactic, float complexity, float cooldownSeconds, float orderDuration,
            bool holdUntilNextCommand = false)
        {
            this.holdUntilNextCommand = holdUntilNextCommand;
            this.kind = kind;
            this.criterion = criterion;
            this.tactic = tactic;
            this.complexity = complexity;
            this.cooldownSeconds = cooldownSeconds;
            this.orderDuration = orderDuration;
        }

        internal void SetLearning(float intelligenceRequired, CommandDefinition prerequisite)
        {
            this.intelligenceRequired = intelligenceRequired;
            this.prerequisite = prerequisite;
        }
    }
}
