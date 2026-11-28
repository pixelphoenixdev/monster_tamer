using System;
using System.Collections.Generic;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Battle
{
    public enum Team
    {
        Player,
        Enemy,
    }

    /// <summary>One landed hit.</summary>
    public readonly struct HitInfo
    {
        /// <summary>Null for damage that doesn't come from a skill.</summary>
        public readonly Combatant Attacker;
        public readonly SkillDefinition Skill;
        public readonly float Damage;
        /// <summary>Element chart multiplier: above 1 is effective, below 1 resisted.</summary>
        public readonly float Effectiveness;

        public HitInfo(Combatant attacker, SkillDefinition skill, float damage, float effectiveness)
        {
            Attacker = attacker;
            Skill = skill;
            Damage = damage;
            Effectiveness = effectiveness;
        }
    }

    /// <summary>
    /// Anything that fights in the arena: holds HP and Stamina, moves, casts skills and takes
    /// damage. Decisions about what to do live in <see cref="CombatBrain"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Combatant : MonoBehaviour
    {
        public const int MaxEquippedSkills = 4;

        static readonly List<Combatant> active = new();

        [SerializeField] Team team;
        [SerializeField, Tooltip("Which species this is, for capturing. Optional for the player's creature.")]
        CreatureSpeciesDefinition species;
        [SerializeField] CreatureStats stats = new();

        [Header("Skills")]
        [SerializeField, Tooltip("Free fallback attack, always available outside the skill slots.")]
        SkillDefinition basicAttack;
        [SerializeField] List<SkillDefinition> equippedSkills = new();
        [SerializeField, Tooltip("Leave empty for Neutral.")] ElementDefinition affinity;
        [SerializeField] ElementChart elementChart;

        [Header("Tuning")]
        [SerializeField, Min(0f)] float baseMoveSpeed = 2f;
        [SerializeField, Min(0f)] float moveSpeedPerSpeedStat = 0.1f;
        [SerializeField, Min(1f), Tooltip("Skill power that deals exactly Attack damage before Defense.")]
        float powerReference = 60f;
        [SerializeField, Min(1f), Tooltip("Damage is multiplied by scale / (scale + Defense).")]
        float defenseScale = 100f;
        [SerializeField, Range(0f, 2f), Tooltip("Extra damage at 100 mastery of the skill being used.")]
        float masteryDamageBonus = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Damage taken while guarding, as a fraction.")]
        float guardDamageMultiplier = 0.3f;
        [SerializeField, Min(0f), Tooltip("How far past a skill's range the target can drift during the cast and still be hit.")]
        float rangeTolerance = 0.5f;
        [SerializeField, Min(0f)] float staminaRegenPerSecond = 5f;
        [SerializeField, Min(1f), Tooltip("Regen multiplier while standing still and not casting (idle or guarding).")]
        float restingRegenMultiplier = 2f;

        [Header("Visuals")]
        [SerializeField] SpriteRenderer body;
        [SerializeField] GameObject guardVisual;

        const float FlashSeconds = 0.07f;
        const float HitReactSeconds = 0.22f;
        const float KnockbackDistance = 0.25f;
        const float LungeSeconds = 0.12f;
        const float LungeDistance = 0.2f;
        static readonly Color HurtColor = new(1f, 0.25f, 0.2f);

        readonly Dictionary<SkillDefinition, float> skillReadyAt = new();
        Rigidbody2D rb;
        Vector2 moveDirection;
        SkillDefinition castingSkill;
        Combatant castTarget;
        float castEndsAt;
        float recoveryEndsAt;
        float staminaCap = 1f;
        float hitAt = float.NegativeInfinity;
        Vector2 knockbackDirection;
        float lungeUntil;
        Vector2 lungeDirection;
        Color bodyColor;
        Vector3 bodyScale;

        /// <summary>Every combatant currently in play, for things that need to find what they hit.</summary>
        public static IReadOnlyList<Combatant> Active => active;

        public event Action<Combatant, HitInfo> Damaged;
        public event Action<Combatant> Died;

        public Team Team => team;
        public CreatureSpeciesDefinition Species => species;
        public CreatureStats Stats => stats;
        public Vector2 Position => rb.position;
        public float MoveSpeed => baseMoveSpeed + stats.Get(StatId.Speed) * moveSpeedPerSpeedStat;

        public float CurrentHP { get; private set; }
        public float MaxHP => stats.Get(StatId.MaxHP);
        public float HpFraction => CurrentHP / MaxHP;
        public bool IsDead => CurrentHP <= 0f;
        public bool IsGuarding { get; set; }

        public float CurrentStamina { get; private set; }
        public float MaxStamina => stats.Get(StatId.Stamina) * staminaCap;
        public float StaminaFraction => MaxStamina > 0f ? CurrentStamina / MaxStamina : 0f;

        /// <summary>
        /// Fraction of the Stamina stat available this battle. Hook for Fatigue (GDD §5.6),
        /// which lowers starting Stamina once it exists.
        /// </summary>
        public float StaminaCapFraction
        {
            get => staminaCap;
            set
            {
                staminaCap = Mathf.Clamp01(value);
                CurrentStamina = Mathf.Min(CurrentStamina, MaxStamina);
            }
        }

        /// <summary>Multiplier on Stamina regen this battle, e.g. from having slept well. 1 by default.</summary>
        public float StaminaRegenMultiplier { get; set; } = 1f;

        public SkillDefinition BasicAttack => basicAttack;
        public IReadOnlyList<SkillDefinition> EquippedSkills => equippedSkills;
        public ElementDefinition Affinity { get => affinity; set => affinity = value; }
        public ElementChart ElementChart { get => elementChart; set => elementChart = value; }

        public bool IsCasting => castingSkill != null;
        public bool IsRecovering => !IsCasting && Time.time < recoveryEndsAt;
        /// <summary>Casting or recovering: can't move or start another skill.</summary>
        public bool IsBusy => IsCasting || IsRecovering;
        public SkillDefinition CastingSkill => castingSkill;

        /// <summary>Multiplier on cast and recovery times: 1 at 0 Speed, 0.5 at 50 Speed.</summary>
        public float ActionTimeScale => 50f / (50f + stats.Get(StatId.Speed));

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            CurrentHP = MaxHP;
            CurrentStamina = MaxStamina;
            if (body != null)
            {
                bodyColor = body.color;
                bodyScale = body.transform.localScale;
            }
        }

        void OnValidate()
        {
            if (equippedSkills.Count > MaxEquippedSkills)
                equippedSkills.RemoveRange(MaxEquippedSkills, equippedSkills.Count - MaxEquippedSkills);
        }

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        /// <summary>Sets which species this is, for creatures spawned out in the world.</summary>
        public void SetSpecies(CreatureSpeciesDefinition newSpecies) => species = newSpecies;

        /// <summary>Takes on a form's look, so an evolved creature is recognisable in battle.</summary>
        public void SetAppearance(Sprite sprite, Color color)
        {
            if (body == null)
                return;

            if (sprite != null)
                body.sprite = sprite;
            bodyColor = color;
        }

        public void SetLoadout(SkillDefinition basic, IEnumerable<SkillDefinition> skills)
        {
            basicAttack = basic;
            equippedSkills.Clear();
            foreach (var skill in skills)
                if (equippedSkills.Count < MaxEquippedSkills)
                    equippedSkills.Add(skill);
        }

        void Update()
        {
            // Stats can be changed live from the debug sliders.
            CurrentHP = Mathf.Min(CurrentHP, MaxHP);
            CurrentStamina = Mathf.Min(CurrentStamina, MaxStamina);

            if (!IsDead)
            {
                if (IsCasting && Time.time >= castEndsAt)
                    ResolveCast();

                bool resting = moveDirection == Vector2.zero && !IsCasting;
                float regen = staminaRegenPerSecond * StaminaRegenMultiplier * (resting ? restingRegenMultiplier : 1f);
                CurrentStamina = Mathf.Min(MaxStamina, CurrentStamina + regen * Time.deltaTime);
            }

            UpdateVisuals();
        }

        void FixedUpdate()
        {
            rb.linearVelocity = IsDead || IsBusy ? Vector2.zero : moveDirection * MoveSpeed;
        }

        /// <summary>Move in a direction until told otherwise. Ignored while casting or recovering.</summary>
        public void Move(Vector2 direction)
        {
            moveDirection = direction.sqrMagnitude > 1f ? direction.normalized : direction;
        }

        public void Stop() => moveDirection = Vector2.zero;

        public bool InRange(Combatant other, float range) =>
            Vector2.Distance(Position, other.Position) <= range;

        public float SkillCooldownRemaining(SkillDefinition skill) =>
            skillReadyAt.TryGetValue(skill, out float readyAt) ? Mathf.Max(0f, readyAt - Time.time) : 0f;

        /// <summary>Enough Stamina and off cooldown. Doesn't check range or whether the creature is busy.</summary>
        public bool CanUse(SkillDefinition skill) =>
            skill != null && CurrentStamina >= skill.StaminaCost && SkillCooldownRemaining(skill) <= 0f;

        /// <summary>Fills <paramref name="results"/> with the equipped skills that can be used right now.</summary>
        public void GetUsableSkills(List<SkillDefinition> results)
        {
            results.Clear();
            foreach (var skill in equippedSkills)
                if (CanUse(skill))
                    results.Add(skill);
        }

        /// <summary>Starts casting a skill at a target in range. Stamina and cooldown are paid up front.</summary>
        public bool TryUseSkill(SkillDefinition skill, Combatant target)
        {
            if (IsDead || IsBusy || target == null || target.IsDead || !CanUse(skill) || !InRange(target, skill.Range))
                return false;

            CurrentStamina -= skill.StaminaCost;
            skillReadyAt[skill] = Time.time + skill.Cooldown;
            castingSkill = skill;
            castTarget = target;
            castEndsAt = Time.time + skill.CastTime * ActionTimeScale;
            Stop();
            BattleFx.CastCharge(transform, BattleFx.ColorOf(skill), skill.CastTime * ActionTimeScale);

            if (skill.CastTime <= 0f)
                ResolveCast();
            return true;
        }

        void ResolveCast()
        {
            var skill = castingSkill;
            var target = castTarget;
            castingSkill = null;
            castTarget = null;
            recoveryEndsAt = Time.time + skill.Recovery * ActionTimeScale;

            // The target may have moved out of reach during the wind-up.
            if (target == null || target.IsDead || !InRange(target, skill.Range + rangeTolerance))
                return;

            lungeDirection = (target.Position - Position).normalized;
            lungeUntil = Time.time + LungeSeconds;

            if (skill.Power <= 0f)
                return;

            float effectiveness = elementChart != null ? elementChart.Multiplier(skill.Element, target.affinity) : 1f;
            bool sameElement = elementChart != null && skill.Element != null && skill.Element == affinity;

            // A well-practised skill lands harder (GDD §6.1).
            float mastery = 1f + masteryDamageBonus * stats.GetMastery(skill.Id) / CreatureStats.MasteryMax;

            float damage = stats.Get(StatId.Attack) * skill.Power / powerReference
                * defenseScale / (defenseScale + target.stats.Get(StatId.Defense))
                * effectiveness
                * mastery
                * (sameElement ? elementChart.SameElementBonus : 1f);

            var hit = new HitInfo(this, skill, damage, effectiveness);
            var color = BattleFx.ColorOf(skill);
            if (skill.Delivery == SkillDelivery.Projectile)
            {
                Projectile.Launch(Position + lungeDirection * 0.4f, target, hit, color, skill.ProjectileSpeed);
                return;
            }

            BattleFx.Strike(Position, target.Position, color);
            target.TakeHit(hit);
        }

        /// <param name="from">Where it came from, for the knockback; random when not given.</param>
        public void TakeDamage(float amount, Vector2? from = null) => TakeHit(new HitInfo(null, null, amount, 1f), from);

        public void TakeHit(HitInfo hit, Vector2? from = null)
        {
            if (IsDead)
                return;

            float damage = IsGuarding ? hit.Damage * guardDamageMultiplier : hit.Damage;
            CurrentHP = Mathf.Max(0f, CurrentHP - damage);
            hitAt = Time.time;
            knockbackDirection = from.HasValue ? (Position - from.Value).normalized
                : hit.Attacker != null && hit.Attacker != this ? (Position - hit.Attacker.Position).normalized
                : UnityEngine.Random.insideUnitCircle.normalized;
            BattleFx.Hit(Position - knockbackDirection * 0.2f, knockbackDirection, BattleFx.ColorOf(hit.Skill), hit.Effectiveness, IsGuarding);
            Damaged?.Invoke(this, new HitInfo(hit.Attacker, hit.Skill, damage, hit.Effectiveness));

            if (IsDead)
            {
                IsGuarding = false;
                castingSkill = null;
                castTarget = null;
                Stop();
                Died?.Invoke(this);
            }
        }

        /// <summary>Restores HP, up to max. Returns how much was actually restored. No use on the fallen.</summary>
        public float Heal(float amount)
        {
            if (IsDead || amount <= 0f)
                return 0f;

            float before = CurrentHP;
            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
            return CurrentHP - before;
        }

        /// <summary>Starts the fight hurt, e.g. carrying injuries from earlier battles.</summary>
        public void SetHpFraction(float fraction) => CurrentHP = Mathf.Max(1f, MaxHP * Mathf.Clamp01(fraction));

        public void RefillStamina() => CurrentStamina = MaxStamina;

        /// <summary>Restore full HP and Stamina, clear cooldowns and place the combatant at a position.</summary>
        public void Revive(Vector2 position)
        {
            CurrentHP = MaxHP;
            CurrentStamina = MaxStamina;
            IsGuarding = false;
            castingSkill = null;
            castTarget = null;
            recoveryEndsAt = 0f;
            skillReadyAt.Clear();
            Stop();
            rb.position = position;
            transform.position = position;
            rb.linearVelocity = Vector2.zero;
        }

        public Combatant FindNearestEnemy()
        {
            Combatant nearest = null;
            float best = float.MaxValue;
            foreach (var other in active)
            {
                if (other.team == team || other.IsDead)
                    continue;

                float distance = (other.Position - Position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = other;
                }
            }
            return nearest;
        }

        void UpdateVisuals()
        {
            if (guardVisual != null)
                guardVisual.SetActive(IsGuarding && !IsDead);

            if (body == null)
                return;

            // Hit reaction: a white flash, then a red tint, squash, knockback and shake that ease off.
            float sinceHit = Time.time - hitAt;
            float hurt = sinceHit < HitReactSeconds ? 1f - sinceHit / HitReactSeconds : 0f;

            if (IsDead)
                body.color = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            else if (sinceHit < FlashSeconds)
                body.color = Color.white;
            else
            {
                var color = IsCasting ? Color.Lerp(bodyColor, castingSkill.Element != null ? castingSkill.Element.Color : Color.white, 0.6f) : bodyColor;
                body.color = Color.Lerp(color, HurtColor, hurt * 0.7f);
            }

            // Swell while winding up so casts can be read (and punished) from a distance.
            var scale = IsCasting ? bodyScale * 1.2f : bodyScale;
            float squash = hurt * 0.18f;
            body.transform.localScale = new Vector3(scale.x * (1f + squash), scale.y * (1f - squash), scale.z);

            var offset = Time.time < lungeUntil ? lungeDirection * LungeDistance : Vector2.zero;
            if (hurt > 0f)
                offset += knockbackDirection * (KnockbackDistance * hurt) + UnityEngine.Random.insideUnitCircle * (0.05f * hurt);
            body.transform.localPosition = offset;
        }
    }
}
