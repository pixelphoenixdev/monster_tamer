using System.Collections.Generic;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Decides what a combatant does each frame. It follows an obeyed order while one is active,
    /// otherwise its own priorities: flee when hurt, fight the nearest enemy, idle. The player's
    /// creature (<see cref="WaitsForOrders"/>) never attacks on its own, only when commanded. Between attacks
    /// it circles its target at a distance, for longer the less Stamina it has left, and only
    /// closes in when it means to strike.
    /// Attack commands are interpreted into a skill here (GDD §6.4); an ignored command simply
    /// leaves the creature on its own priorities (GDD §6.9), while a rebellious creature is handed
    /// a different command through <see cref="Obey"/>.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class CombatBrain : MonoBehaviour
    {
        [Header("Own priorities")]
        [SerializeField, Range(0f, 1f), Tooltip("Flee on its own when HP falls to this fraction. 0 = never flee.")]
        float fleeHpFraction = 0.25f;

        [SerializeField, Min(0f), Tooltip("How strongly fleeing steers back toward the arena centre.")]
        float fleeCenterPull = 0.6f;

        [SerializeField, Min(0f), Tooltip("How strongly fleeing slides sideways along walls instead of pinning itself.")]
        float fleeWallSlide = 1.5f;

        [SerializeField, Tooltip("Half the arena's width and height, centred on the origin.")]
        Vector2 arenaHalfExtents = new(7.5f, 4.5f);

        [SerializeField, Range(0f, 1f), Tooltip("Chance to reach for an equipped skill instead of the basic attack when acting on its own.")]
        float ownSkillChance = 0.35f;

        [SerializeField, Range(0f, 1f), Tooltip("Below this Stamina fraction it sticks to cheap options.")]
        float lowStaminaFraction = 0.4f;

        [SerializeField, Min(0.001f), Tooltip("Randomness of its own skill picks.")]
        float ownChoiceTemperature = 0.8f;

        [Header("Circling between attacks")]
        [SerializeField, Min(0f), Tooltip("Distance kept from the target while circling.")]
        float circleDistance = 3f;

        [SerializeField, Min(0f), Tooltip("Seconds spent circling after an attack with full Stamina.")]
        float circleSecondsFull = 0.8f;

        [SerializeField, Min(0f), Tooltip("Seconds spent circling after an attack with no Stamina left: a tired creature hangs back longer.")]
        float circleSecondsEmpty = 4f;

        [SerializeField, Range(0f, 1f), Tooltip("Random spread on the circling time, as a fraction either way.")]
        float circleJitter = 0.3f;

        [SerializeField, Min(0f), Tooltip("How hard circling corrects its distance. Kept below 1 so an attacker can still close in on a circling creature.")]
        float circleDistancePull = 0.6f;

        [Header("Come!")]
        [SerializeField, Min(0f), Tooltip("How far in front of the trainer (towards the arena) it stops.")]
        float comeFrontDistance = 1.2f;

        [SerializeField, Min(0.05f), Tooltip("Close enough to the spot in front of the trainer to count as there.")]
        float comeArriveDistance = 0.3f;

        [Header("Interpreting commands")]
        [SerializeField] InterpretationSettings interpretation = new();

        readonly List<SkillDefinition> candidates = new();
        Combatant self;
        bool hasOrder;
        CommandDefinition orderCommand;
        SkillDefinition orderSkill;
        float orderEndsAt;
        SkillDefinition plannedSkill;
        float circleUntil;
        float orbitSign = 1f;
        bool circleAfterAction;

        /// <summary>True while it's keeping its distance between attacks.</summary>
        public bool IsCircling => Time.time < circleUntil;

        /// <summary>
        /// The player's creature: it never attacks of its own accord, only when an attack command
        /// (or a rebellion) tells it to. Left alone it keeps its distance and waits. It still runs
        /// when badly hurt. Set by <see cref="BattleCommander"/> on the creature it commands.
        /// </summary>
        public bool WaitsForOrders { get; set; }

        /// <summary>What the brain is doing right now, for the debug overlay.</summary>
        public string Activity { get; private set; } = "Idle";

        public bool HasOrder => hasOrder && Time.time < orderEndsAt;
        /// <summary>The command being followed. Null for a guaranteed skill.</summary>
        public CommandDefinition CurrentOrder => HasOrder ? orderCommand : null;
        /// <summary>The skill an attack order or guaranteed move will use.</summary>
        public SkillDefinition OrderSkill => HasOrder ? orderSkill : null;
        public float OrderTimeRemaining => HasOrder ? orderEndsAt - Time.time : 0f;
        /// <summary>The current order never runs out, e.g. Guard: it holds until the next command.</summary>
        public bool OrderIsHeld => HasOrder && orderCommand != null && orderCommand.HoldUntilNextCommand;
        public InterpretationSettings Interpretation => interpretation;

        void Awake() => self = GetComponent<Combatant>();

        /// <summary>Follow a command the creature has agreed to. Attack commands are interpreted into a skill.</summary>
        public SkillChoice Obey(CommandDefinition command)
        {
            var choice = command.Kind == CommandKind.Attack ? Interpret(command) : default;
            SetOrder(command, choice.Chosen, command.HoldUntilNextCommand ? float.PositiveInfinity : command.OrderDuration);
            return choice;
        }

        /// <summary>Use exactly this skill, with no interpretation (Guaranteed Move, GDD §6.8).</summary>
        public void ForceSkill(SkillDefinition skill, float duration) => SetOrder(null, skill, duration);

        public void ClearOrder()
        {
            hasOrder = false;
            plannedSkill = null;
            circleUntil = 0f;
            circleAfterAction = false;
        }

        /// <summary>0-1: how precisely the creature interprets this command right now.</summary>
        public float PrecisionFor(CommandDefinition command) =>
            SkillSelector.Precision(self.Stats.Get(StatId.Intelligence), self.Stats.GetMastery(command.Id), interpretation);

        void SetOrder(CommandDefinition command, SkillDefinition skill, float duration)
        {
            hasOrder = true;
            orderCommand = command;
            orderSkill = skill;
            orderEndsAt = Time.time + duration;
        }

        SkillChoice Interpret(CommandDefinition command)
        {
            self.GetUsableSkills(candidates);
            if (candidates.Count == 0)
                return SkillChoice.Fallback(self.BasicAttack);

            var criterion = command.Criterion == SkillCriterion.Preference ? OwnPreference() : command.Criterion;
            var best = SkillSelector.Best(candidates, criterion);
            float temperature = SkillSelector.Temperature(PrecisionFor(command), interpretation);
            var chosen = SkillSelector.Choose(candidates, criterion, temperature, Random.value, MasteryOf, interpretation.masteryPull);
            return new SkillChoice(chosen, best, candidates.Count);
        }

        /// <summary>How well practised a skill is, 0-100 (GDD §6.1).</summary>
        float MasteryOf(SkillDefinition skill) => self.Stats.GetMastery(skill.Id);

        SkillCriterion OwnPreference() =>
            self.StaminaFraction < lowStaminaFraction ? SkillCriterion.LowestCost : SkillCriterion.HighestPower;

        void Update()
        {
            self.IsGuarding = false;

            if (self.IsDead)
            {
                ClearOrder();
                Activity = "Down";
                return;
            }

            if (self.IsCasting)
            {
                Activity = $"Casting {self.CastingSkill.DisplayName}";
                return;
            }

            // Once an attack has played out, back off and circle before the next one.
            if (circleAfterAction && !self.IsRecovering)
            {
                circleAfterAction = false;
                StartCircling();
            }

            var target = self.FindNearestEnemy();
            if (HasOrder)
            {
                FollowOrder(target);
            }
            else
            {
                hasOrder = false;
                ActOnOwn(target);
            }
        }

        void FollowOrder(Combatant target)
        {
            if (orderCommand != null && orderCommand.Kind == CommandKind.Tactical)
            {
                switch (orderCommand.Tactic)
                {
                    case TacticalAction.Guard:
                        self.Stop();
                        self.IsGuarding = !self.IsBusy;
                        Activity = "Guarding (ordered)";
                        break;

                    case TacticalAction.Retreat:
                        if (target == null) Idle();
                        else Flee(target, "Retreating (ordered)");
                        break;

                    case TacticalAction.Come:
                        ComeToTrainer();
                        break;
                }
                return;
            }

            // Attack command or guaranteed skill: one skill use, then back to its own priorities.
            if (target == null)
            {
                Idle();
                return;
            }

            var skill = self.CanUse(orderSkill) ? orderSkill : self.BasicAttack;
            if (UseSkillOn(target, skill, " (ordered)"))
            {
                hasOrder = false;
                circleAfterAction = true;
            }
        }

        void ActOnOwn(Combatant target)
        {
            if (target == null)
            {
                plannedSkill = null;
                Idle();
                return;
            }

            if (self.HpFraction <= fleeHpFraction)
            {
                Flee(target, "Fleeing");
                return;
            }

            // Between attacks it keeps its distance, and only closes in when it means to strike.
            if (IsCircling)
            {
                Circle(target);
                return;
            }

            // The player's creature doesn't strike on its own: it keeps its distance until told to.
            if (WaitsForOrders)
            {
                plannedSkill = null;
                Circle(target);
                Activity = "Waiting for orders";
                return;
            }

            if (plannedSkill == null || !self.CanUse(plannedSkill))
                plannedSkill = PlanOwnSkill();
            if (UseSkillOn(target, plannedSkill, ""))
            {
                plannedSkill = null;
                circleAfterAction = true;
            }
        }

        /// <summary>
        /// Backs off to circle after an attack: briefly with plenty of Stamina, for longer as it
        /// runs low, so a tired creature hangs back to get its breath.
        /// </summary>
        void StartCircling()
        {
            float seconds = CircleSecondsFor(self.StaminaFraction) * (1f + Random.Range(-circleJitter, circleJitter));
            circleUntil = Time.time + seconds;
            orbitSign = Random.value < 0.5f ? -1f : 1f;
        }

        /// <summary>Seconds it circles between attacks with this much Stamina left (0-1), before the random spread.</summary>
        public float CircleSecondsFor(float staminaFraction) =>
            Mathf.Lerp(circleSecondsEmpty, circleSecondsFull, Mathf.Clamp01(staminaFraction));

        /// <summary>Moves around the target at about <see cref="circleDistance"/>, staying off the walls.</summary>
        void Circle(Combatant target)
        {
            Vector2 offset = self.Position - target.Position;
            float distance = offset.magnitude;
            Vector2 outward = distance > 1e-3f ? offset / distance : Random.insideUnitCircle.normalized;
            Vector2 tangent = new Vector2(-outward.y, outward.x) * orbitSign;

            // Near a wall, turn the orbit round rather than grinding into it.
            Vector2 normalizedPosition = self.Position / arenaHalfExtents;
            Vector2 towardCenter = -normalizedPosition;
            float edge = Mathf.Max(Mathf.Abs(normalizedPosition.x), Mathf.Abs(normalizedPosition.y));
            if (edge > 0.85f && Vector2.Dot(tangent, towardCenter) < 0f)
            {
                orbitSign = -orbitSign;
                tangent = -tangent;
            }

            float radial = Mathf.Clamp((circleDistance - distance) / Mathf.Max(circleDistance, 0.1f), -1f, 1f) * circleDistancePull;
            float centerPull = Mathf.InverseLerp(0.6f, 1f, edge);
            self.Move((tangent + outward * radial + towardCenter * centerPull).normalized);
            Activity = "Circling";
        }

        SkillDefinition PlanOwnSkill()
        {
            self.GetUsableSkills(candidates);
            bool wantsSkill = candidates.Count > 0
                && self.StaminaFraction >= lowStaminaFraction
                && Random.value < ownSkillChance;

            return wantsSkill
                ? SkillSelector.Choose(candidates, SkillCriterion.HighestPower, ownChoiceTemperature, Random.value, MasteryOf, interpretation.masteryPull)
                : self.BasicAttack;
        }

        /// <summary>Closes in until the skill reaches, then casts it. True once the cast has started.</summary>
        bool UseSkillOn(Combatant target, SkillDefinition skill, string suffix)
        {
            if (skill == null)
            {
                Idle();
                return false;
            }

            if (!self.InRange(target, skill.Range))
            {
                self.Move(target.Position - self.Position);
                Activity = $"Closing in for {skill.DisplayName}{suffix}";
                return false;
            }

            self.Stop();
            if (self.TryUseSkill(skill, target))
            {
                Activity = $"Casting {skill.DisplayName}{suffix}";
                return true;
            }

            Activity = self.IsRecovering ? "Recovering" : $"Waiting to use {skill.DisplayName}{suffix}";
            return false;
        }

        void Flee(Combatant threat, string label)
        {
            Vector2 away = (self.Position - threat.Position).normalized;
            Vector2 normalizedPosition = self.Position / arenaHalfExtents;
            Vector2 towardCenter = -normalizedPosition;

            // Near a wall, running straight away just pins the creature, so circle around instead.
            Vector2 tangent = new(-away.y, away.x);
            if (Vector2.Dot(tangent, towardCenter) < 0f)
                tangent = -tangent;
            float edge = Mathf.Max(Mathf.Abs(normalizedPosition.x), Mathf.Abs(normalizedPosition.y));
            float slide = Mathf.InverseLerp(0.6f, 1f, edge) * fleeWallSlide;

            self.Move((away + towardCenter * fleeCenterPull + tangent * slide).normalized);
            Activity = label;
        }

        /// <summary>
        /// The spot just in front of the trainer, on the arena side, kept inside the arena. False
        /// when there's no trainer in this battle.
        /// </summary>
        public bool TryGetComeSpot(out Vector2 spot)
        {
            spot = default;
            var trainer = BattleTrainer.Current;
            if (trainer == null)
                return false;

            Vector2 trainerPosition = trainer.transform.position;
            // The trainer walks the screen's border, so "in front" is towards the middle of the screen.
            Vector2 inward = -trainer.TrackOffset;
            if (inward.sqrMagnitude < 1e-6f || float.IsInfinity(inward.x))
                inward = -trainerPosition;
            inward = inward.sqrMagnitude > 1e-6f ? inward.normalized : Vector2.right;

            spot = trainerPosition + inward * comeFrontDistance;
            Vector2 limit = arenaHalfExtents * 0.95f;
            spot = new Vector2(Mathf.Clamp(spot.x, -limit.x, limit.x), Mathf.Clamp(spot.y, -limit.y, limit.y));
            return true;
        }

        /// <summary>Come!: run to the trainer and wait in front of them until the order runs out.</summary>
        void ComeToTrainer()
        {
            if (!TryGetComeSpot(out Vector2 spot))
            {
                Idle();
                return;
            }

            Vector2 toSpot = spot - self.Position;
            if (toSpot.magnitude > comeArriveDistance)
            {
                self.Move(toSpot.normalized);
                Activity = "Coming back (ordered)";
            }
            else
            {
                self.Stop();
                Activity = "By the trainer (ordered)";
            }
        }

        void Idle()
        {
            self.Stop();
            Activity = "Idle";
        }
    }
}
