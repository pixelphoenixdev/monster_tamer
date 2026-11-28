using System;
using System.Collections.Generic;
using CreatureGame.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    /// <summary>The outcome of one command or guaranteed move.</summary>
    public readonly struct CommandResult
    {
        /// <summary>The command issued. Null for a guaranteed move.</summary>
        public readonly CommandDefinition Command;
        /// <summary>The command the creature actually carried out: the issued one, the one it rebelled into, or null if ignored.</summary>
        public readonly CommandDefinition Performed;
        /// <summary>How the creature interpreted what it performed. Empty for tactical or ignored commands.</summary>
        public readonly SkillChoice Choice;
        public readonly float Chance;
        public readonly float Roll;
        public readonly CommandOutcome Outcome;
        public readonly bool Guaranteed;
        public readonly float Time;

        public bool Obeyed => Outcome == CommandOutcome.Obeyed;
        public bool Rebelled => Outcome == CommandOutcome.Rebelled;

        public CommandResult(CommandDefinition command, CommandDefinition performed, SkillChoice choice, float chance, float roll,
            CommandOutcome outcome, bool guaranteed, float time)
        {
            Command = command;
            Performed = performed;
            Choice = choice;
            Chance = chance;
            Roll = roll;
            Outcome = outcome;
            Guaranteed = guaranteed;
            Time = time;
        }
    }

    /// <summary>
    /// The player's side of battle: reads hotkeys, applies cooldowns, rolls compliance and hands
    /// obeyed commands to the creature's <see cref="CombatBrain"/> to interpret. A creature that
    /// disobeys may rebel and do a different command. Praising or scolding right after it obeys or
    /// rebels is the only way a fight changes Obedience.
    /// </summary>
    public class BattleCommander : MonoBehaviour
    {
        [Serializable]
        public class CommandBinding
        {
            public CommandDefinition command;
            public Key key;
        }

        [SerializeField] Combatant creature;
        [SerializeField] CombatBrain brain;
        [SerializeField] List<CommandBinding> bindings = new();

        [Header("Guaranteed Move")]
        [SerializeField, Tooltip("Hold with a skill slot key to spend a full Command Meter on that exact skill.")]
        Key guaranteedModifier = Key.LeftShift;

        [SerializeField, Tooltip("Keys for equipped skill slots 1-4 while the modifier is held.")]
        List<Key> skillSlotKeys = new() { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

        [SerializeField, Min(0f), Tooltip("Seconds the creature has to reach the target and start a guaranteed skill.")]
        float guaranteedOrderDuration = 4f;

        [Header("Tuning")]
        [SerializeField, Min(0f), Tooltip("Seconds all commands are blocked after any command.")]
        float globalLockoutSeconds = 0.5f;

        [SerializeField, Min(0f)]
        float masteryGainOnObey = 1f;

        [SerializeField] ComplianceSettings compliance = new();
        [SerializeField] CommandMeter meter = new();

        [Header("Action points")]
        [SerializeField] ActionPoints actionPoints = new();
        [SerializeField, Tooltip("Cheer!: the trainer cheers the creature on, so its action bar refills faster for a while.")]
        Key cheerKey = Key.C;

        [Header("Praise / Scold")]
        [SerializeField] Key praiseKey = Key.Q;
        [SerializeField] Key scoldKey = Key.E;
        [SerializeField] FeedbackSettings feedback = new();

        readonly CommandCooldowns cooldowns = new();
        readonly List<CommandDefinition> rebelOptions = new();
        HashSet<CommandDefinition> available;

        // The last obey or rebel still open to praise or a scolding. Ignored commands don't replace it.
        CommandOutcome judgeableOutcome;
        float judgeableAt;
        bool hasJudgeable;

        public event Action<CommandResult> CommandResolved;
        /// <summary>The trainer cheered: the action bar refills faster for a while.</summary>
        public event Action Cheered;
        /// <summary>Feedback given and the Obedience it changed (0 if it had no effect).</summary>
        public event Action<Feedback, float> FeedbackGiven;

        public Combatant Creature => creature;
        public CombatBrain Brain => brain;
        public IReadOnlyList<CommandBinding> Bindings => bindings;
        public IReadOnlyList<Key> SkillSlotKeys => skillSlotKeys;
        public Key GuaranteedModifier => guaranteedModifier;
        public CommandMeter Meter => meter;
        public Key PraiseKey => praiseKey;
        public Key ScoldKey => scoldKey;
        public Key CheerKey => cheerKey;
        public ActionPoints ActionPoints => actionPoints;

        /// <summary>The bar holds enough for this command (its cost, and at least one point).</summary>
        public bool CanAfford(CommandDefinition command) => actionPoints.CanAfford(command);
        public bool CanCheer => creature != null && !creature.IsDead && actionPoints.CanCheer(Time.time);

        /// <summary>Net Obedience change from praise and scolding since this commander was set up, to carry home.</summary>
        public float ObedienceChange { get; private set; }

        /// <summary>True while the last obey or rebellion can still be praised or scolded.</summary>
        public bool CanJudge => hasJudgeable && !creature.IsDead && Time.time - judgeableAt <= feedback.windowSeconds;

        /// <summary>What praise or a scolding would be judging right now. Only meaningful while <see cref="CanJudge"/>.</summary>
        public CommandOutcome JudgeableOutcome => judgeableOutcome;

        /// <summary>Share (1 to 0) of the praise/scold window still left. 0 when nothing can be judged.</summary>
        public float JudgeWindowLeft => CanJudge && feedback.windowSeconds > 0f
            ? 1f - (Time.time - judgeableAt) / feedback.windowSeconds
            : 0f;

        void Awake()
        {
            // Every battle gets the player-facing hotbar and obey marks; no scene needs one set up.
            if (!TryGetComponent<BattleHud>(out _))
                gameObject.AddComponent<BattleHud>();

            // The creature the player commands only attacks when told to.
            if (brain == null && creature != null)
                brain = creature.GetComponent<CombatBrain>();
            if (brain != null)
                brain.WaitsForOrders = true;
        }

        void Update()
        {
            if (creature != null && !creature.IsDead)
                actionPoints.Tick(Time.deltaTime, Time.time);

            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard[cheerKey].wasPressedThisFrame)
                TryCheer();
            if (keyboard[praiseKey].wasPressedThisFrame)
                Give(Feedback.Praise);
            if (keyboard[scoldKey].wasPressedThisFrame)
                Give(Feedback.Scold);

            // With the modifier held, number keys name skill slots instead of commands.
            if (keyboard[guaranteedModifier].isPressed)
            {
                for (int i = 0; i < skillSlotKeys.Count; i++)
                    if (keyboard[skillSlotKeys[i]].wasPressedThisFrame)
                        TryGuaranteedSkill(i);
                return;
            }

            foreach (var binding in bindings)
                if (binding.command != null && binding.key != Key.None && keyboard[binding.key].wasPressedThisFrame)
                    TryIssue(binding.command);
        }

        /// <summary>Binds a command to no key (still one it can rebel into), for tests.</summary>
        internal void BindWithoutKey(CommandDefinition command) => bindings.Add(new CommandBinding { command = command, key = Key.None });

        /// <summary>Limit commands to those the creature knows. Null allows every bound command.</summary>
        public void SetAvailableCommands(IEnumerable<CommandDefinition> commands) =>
            available = commands == null ? null : new HashSet<CommandDefinition>(commands);

        public bool IsAvailable(CommandDefinition command) => available == null || command.AlwaysKnown || available.Contains(command);

        /// <summary>Point the commander at a different creature, e.g. one spawned at runtime.</summary>
        public void SetCreature(Combatant newCreature)
        {
            if (brain != null)
                brain.WaitsForOrders = false;
            creature = newCreature;
            brain = newCreature.GetComponent<CombatBrain>();
            if (brain != null)
                brain.WaitsForOrders = true;
        }

        /// <summary>Current chance (0-1) that the creature would obey this command.</summary>
        public float ChanceFor(CommandDefinition command) =>
            ComplianceCalculator.Chance(ComplianceCalculator.InputFor(creature.Stats, command, creature.HpFraction), compliance);

        public float CooldownRemaining(CommandDefinition command) => cooldowns.Remaining(command.Id, Time.time);

        /// <summary>
        /// Issues a command. Returns false if it could not be issued (on cooldown, not enough action
        /// points, or creature down); otherwise the outcome is reported through <see cref="CommandResolved"/>.
        /// Obeying spends the command's action points, rebelling half of them, ignoring none.
        /// </summary>
        public bool TryIssue(CommandDefinition command)
        {
            cooldowns.GlobalLockout = globalLockoutSeconds;
            if (creature.IsDead || !IsAvailable(command) || !CanAfford(command) || !cooldowns.IsReady(command.Id, Time.time))
                return false;

            cooldowns.Trigger(command.Id, command.CooldownSeconds, Time.time);
            meter.RegisterCommand();

            float chance = ChanceFor(command);
            float roll = UnityEngine.Random.value;
            bool obeyed = roll < chance;

            SkillChoice choice = default;
            CommandDefinition performed = null;
            var outcome = CommandOutcome.Ignored;
            if (obeyed)
            {
                performed = command;
                outcome = CommandOutcome.Obeyed;
                choice = brain.Obey(command);
                creature.Stats.AddMastery(command.Id, masteryGainOnObey);
            }
            else if (TryPickRebellion(command, out var other))
            {
                performed = other;
                outcome = CommandOutcome.Rebelled;
                choice = brain.Obey(other);
            }

            // A held order (Guard) lasts until the next command. Even one that's ignored releases
            // it, so the creature goes back to its own priorities rather than guarding forever.
            if (outcome == CommandOutcome.Ignored && brain.OrderIsHeld)
                brain.ClearOrder();

            actionPoints.Spend(ActionPoints.CostFor(command, outcome));

            if (outcome != CommandOutcome.Ignored)
            {
                judgeableOutcome = outcome;
                judgeableAt = Time.time;
                hasJudgeable = true;
            }

            CommandResolved?.Invoke(new CommandResult(command, performed, choice, chance, roll, outcome, false, Time.time));
            return true;
        }

        /// <summary>Rolls whether a disobeying creature rebels, and if so picks another command it knows.</summary>
        bool TryPickRebellion(CommandDefinition issued, out CommandDefinition other)
        {
            other = null;
            var stats = creature.Stats;
            float chance = ComplianceCalculator.RebelChance(stats.Get(StatId.Obedience), stats.Get(StatId.Loyalty), compliance);
            if (UnityEngine.Random.value >= chance)
                return false;

            rebelOptions.Clear();
            foreach (var binding in bindings)
                if (binding.command != null && binding.command != issued && IsAvailable(binding.command) && !rebelOptions.Contains(binding.command))
                    rebelOptions.Add(binding.command);

            if (rebelOptions.Count == 0)
                return false;

            other = rebelOptions[UnityEngine.Random.Range(0, rebelOptions.Count)];
            return true;
        }

        /// <summary>
        /// Cheer!: the trainer cheers the creature on. Costs action points and makes the bar refill
        /// faster for a few seconds. It's the trainer's doing, so there's no roll to obey.
        /// </summary>
        public bool TryCheer()
        {
            if (creature == null || creature.IsDead || !actionPoints.TryCheer(Time.time))
                return false;
            Cheered?.Invoke();
            return true;
        }

        /// <summary>
        /// Praise or scold the creature. Only counts within the feedback window of it obeying or
        /// rebelling, and only once per outcome. Returns the Obedience change.
        /// </summary>
        public float Give(Feedback kind)
        {
            float change = 0f;
            if (hasJudgeable && !creature.IsDead)
            {
                float delta = ComplianceCalculator.FeedbackChange(judgeableOutcome, kind, Time.time - judgeableAt, feedback);
                if (delta != 0f)
                {
                    hasJudgeable = false;
                    float before = creature.Stats.Get(StatId.Obedience);
                    creature.Stats.Add(StatId.Obedience, delta);
                    change = creature.Stats.Get(StatId.Obedience) - before;
                    ObedienceChange += change;
                }
            }

            FeedbackGiven?.Invoke(kind, change);
            return change;
        }

        /// <summary>
        /// Spends a full Command Meter to make the creature use one exact equipped skill, skipping
        /// both the compliance roll and interpretation (GDD §6.8). The meter is kept if the skill
        /// can't be used right now.
        /// </summary>
        public bool TryGuaranteedSkill(int slot)
        {
            cooldowns.GlobalLockout = globalLockoutSeconds;
            var skills = creature.EquippedSkills;
            if (creature.IsDead || !meter.IsFull || slot < 0 || slot >= skills.Count)
                return false;

            var skill = skills[slot];
            if (!creature.CanUse(skill) || !cooldowns.IsGlobalReady(Time.time))
                return false;

            meter.TrySpend();
            cooldowns.TriggerGlobal(Time.time);
            brain.ForceSkill(skill, guaranteedOrderDuration);

            CommandResolved?.Invoke(new CommandResult(null, null, new SkillChoice(skill, skill, 1), 1f, 0f, CommandOutcome.Obeyed, true, Time.time));
            return true;
        }

        public void ResetBattleState()
        {
            cooldowns.Clear();
            meter.Reset();
            actionPoints.Reset();
            hasJudgeable = false;
        }
    }
}
