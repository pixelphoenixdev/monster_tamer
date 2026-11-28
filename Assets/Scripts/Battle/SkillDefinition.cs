using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Battle
{
    public enum SkillDelivery
    {
        /// <summary>Lands the moment the cast finishes.</summary>
        Strike,
        /// <summary>Fires a shot that lands when it reaches the target.</summary>
        Projectile,
    }

    /// <summary>
    /// A specific attack a creature can perform, modelled on Pokémon moves (GDD §6.1).
    /// Power, speed and cost should trade off: nothing should be strong, fast and cheap.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Skill", fileName = "Skill")]
    public class SkillDefinition : GameDefinition
    {
        [SerializeField, TextArea]
        string description;

        [SerializeField, Tooltip("Leave empty for Neutral.")]
        ElementDefinition element;

        [SerializeField, Min(0f), Tooltip("Base damage. The basic attack is 20. 0 = non-damaging.")]
        float power = 40f;

        [SerializeField, Min(0f)]
        float staminaCost = 10f;

        [SerializeField, Min(0f), Tooltip("Wind-up seconds before it lands, at 0 Speed. Faster creatures cast sooner.")]
        float castTime = 0.5f;

        [SerializeField, Min(0f), Tooltip("Seconds after it lands before the creature can act again, at 0 Speed.")]
        float recovery = 0.6f;

        [SerializeField, Min(0.1f), Tooltip("Centre-to-centre reach. About 1.3 is melee.")]
        float range = 1.4f;

        [SerializeField, Min(0f), Tooltip("Seconds before this skill can be used again.")]
        float cooldown = 2f;

        [SerializeField, Tooltip("Strike lands as the cast ends; Projectile flies to the target first.")]
        SkillDelivery delivery = SkillDelivery.Strike;

        [SerializeField, Min(0.5f), Tooltip("Projectile flight speed in units per second.")]
        float projectileSpeed = 9f;

        public string Description => description;
        public SkillDelivery Delivery => delivery;
        public float ProjectileSpeed => projectileSpeed;
        public ElementDefinition Element => element;
        public float Power => power;
        public float StaminaCost => staminaCost;
        public float CastTime => castTime;
        public float Recovery => recovery;
        public float Range => range;
        public float Cooldown => cooldown;

        internal void Init(ElementDefinition element, float power, float staminaCost, float castTime, float recovery, float range, float cooldown)
        {
            this.element = element;
            this.power = power;
            this.staminaCost = staminaCost;
            this.castTime = castTime;
            this.recovery = recovery;
            this.range = range;
            this.cooldown = cooldown;
        }

        internal void InitDelivery(SkillDelivery delivery, float projectileSpeed)
        {
            this.delivery = delivery;
            this.projectileSpeed = projectileSpeed;
        }
    }
}
