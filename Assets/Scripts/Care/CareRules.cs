using UnityEngine;

namespace CreatureGame.Care
{
    /// <summary>
    /// Every tunable number for the daily care loop (GDD §5.4-5.6), in one asset.
    /// First-draft values, meant to be tuned in play.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Care Rules", fileName = "CareRules")]
    public class CareRules : ScriptableObject
    {
        [Header("Day")]
        [Range(0f, 23f), Tooltip("A night's sleep ends at this hour.")]
        public float wakeHour = 5f;
        [Range(0f, 23f), Tooltip("Night starts here: from this hour the creature can sleep until morning.")]
        public float bedtimeHour = 19f;
        [Range(0f, 23f), Tooltip("Past this small-hours time it's too late to 'sleep until morning'; nap or sleep until refreshed instead.")]
        public float lastMorningSleepHour = 2f;
        [Min(0.5f)] public float napHours = 2f;
        [Range(0f, 100f), Tooltip("'Sleep until refreshed' is offered from this Sleepiness up (or once Fatigue reaches sleepyFatigue).")]
        public float refreshedSleepMinimum = 50f;

        [Header("Sleepiness")]
        [Min(0f), Tooltip("Sleepiness built per hour awake, whatever the creature is doing. From a 05:00 wake it reaches Sleepy in the evening.")]
        public float sleepinessPerHourAwake = 4.5f;
        [Min(0f), Tooltip("Sleepiness shed per hour asleep. A night from bedtime to 05:00 should clear a full day's worth.")]
        public float sleepinessRecoveryPerHourAsleep = 12.5f;
        [Range(0f, 100f), Tooltip("At or above this Sleepiness the creature is Sleepy.")]
        public float sleepyThreshold = 70f;

        [Header("Conditions in battle")]
        [Range(0f, 1f), Tooltip("Sleepy: share of Attack, Defense and Stamina lost in battle.")]
        public float sleepyPenalty = 0.25f;
        [Range(0f, 1f), Tooltip("Injured: share of every combat stat lost in battle, until a proper sleep heals it.")]
        public float injuredPenalty = 0.3f;
        [Min(0f), Tooltip("Loyalty lost when the creature is beaten out in the world (it also comes home injured, and the trainer's purse is lost).")]
        public float worldLossLoyalty = 50f;

        [Header("Care conditions (Fullness, Energy, Rest, Calm, read full = good)")]
        [Range(0f, 1f), Tooltip("Below this share of a care meter, the creature gets that meter's debuff.")]
        public float careDebuffBelow = 0.2f;
        [Range(0f, 1f), Tooltip("From this share, the first tier of the meter's buff.")]
        public float careTier1At = 0.7f;
        [Range(0f, 1f), Tooltip("From this share, the second tier of the meter's buff.")]
        public float careTier2At = 0.9f;
        [Min(0f), Tooltip("Points per tier on a bond stat (Obedience, Discipline) in battle. The debuff takes one tier's worth off.")]
        public float careTierPoints = 5f;
        [Range(0f, 1f), Tooltip("Share per tier of a combat stat (Attack, MaxHP, Defense, Stamina, Speed) in battle. The debuff takes one tier's worth off.")]
        public float careTierPercent = 0.1f;

        [Header("Waking well (wellness effects)")]
        [Min(0f), Tooltip("How long Refreshed and Early Riser last, in game hours.")]
        public float wellnessHours = 4f;
        [Range(0f, 1f), Tooltip("Refreshed: boost to max Stamina, Stamina regen, HP regen and training.")]
        public float refreshedBoost = 0.05f;
        [Range(0f, 1f), Tooltip("Early Riser: boost to training.")]
        public float earlyRiserTrainingBoost = 0.1f;
        [Range(0f, 1f), Tooltip("Early Riser: boost to Stamina, HP and Fatigue regen.")]
        public float earlyRiserRegenBoost = 0.2f;
        [Range(0f, 1f), Tooltip("Early Riser: boost to max HP and max Stamina.")]
        public float earlyRiserMaxBoost = 0.1f;

        [Header("Fullness")]
        [Min(0f)] public float fullnessDrainPerHourAwake = 5f;
        [Min(0f)] public float fullnessDrainPerHourAsleep = 2f;
        [Range(0f, 100f), Tooltip("At or above this Fullness the creature refuses food.")]
        public float fullThreshold = 80f;
        [Min(0f), Tooltip("Stress gained per hour at 0 Fullness.")]
        public float starvingStressPerHour = 2f;

        [Header("Fatigue")]
        [Min(0f), Tooltip("Fatigue built per hour awake away from home, e.g. out on an expedition.")]
        public float fatiguePerHourAwake = 4f;
        [Min(0f), Tooltip("Fatigue shed per hour awake at the base. Only activities tire it out at home.")]
        public float fatigueRecoveryPerHourAtBase = 2f;
        [Min(0f)] public float fatigueRecoveryPerHourAsleep = 14f;
        [Range(0f, 100f), Tooltip("Above this Fatigue training gains start dropping.")]
        public float sleepyFatigue = 60f;
        [Range(0f, 1f), Tooltip("Training gain multiplier at maximum Fatigue.")]
        public float sleepyTrainingMultiplier = 0.5f;
        [Range(0f, 100f), Tooltip("At this Fatigue training gains bottom out at the sleepy multiplier. (It no longer makes the creature collapse asleep.)")]
        public float collapseFatigue = 100f;
        [Range(0f, 1f), Tooltip("Share of max Stamina lost in battle at 100 Fatigue.")]
        public float fatigueStaminaPenalty = 0.6f;

        [Header("Stress")]
        [Min(0f), Tooltip("Stress shed per hour of sleep. A full night should undo a hard day.")]
        public float stressRecoveryPerHourAsleep = 5f;
        [Min(0f), Tooltip("Stress shed per hour awake at the base, winding down at home.")]
        public float stressRecoveryPerHourAtBase = 1f;
        [Range(0f, 100f)] public float highStress = 60f;
        [Min(0f), Tooltip("Obedience and Loyalty lost when training while highly stressed. Kept small: stress should nag, not undo a week of work.")]
        public float stressedTrainingBondLoss = 1f;
        [Min(0f), Tooltip("Obedience and Loyalty lost each new day that starts highly stressed.")]
        public float stressedDayBondLoss = 1f;

        [Header("Health")]
        [Min(0f), Tooltip("HP fraction recovered per hour asleep.")]
        public float hpRecoveryPerHourAsleep = 0.06f;

        [Header("Battle")]
        [Min(0f)] public float battleHours = 1f;
        [Min(0f)] public float battleFatigue = 15f;
        [Min(0f)] public float knockoutStress = 10f;
        [Range(0.01f, 1f)] public float knockoutHpFraction = 0.1f;

        [Header("Teaching commands")]
        [Min(0f)] public float teachHours = 2f;
        [Min(0f), Tooltip("Teaching is mentally taxing: it stresses the creature but doesn't tire it.")]
        public float teachStress = 5f;

        [Header("What drilling does to the creature")]
        [Min(0f), Tooltip("Discipline gained per training session: drilling makes a creature more disciplined.")]
        public float disciplinePerDrill = 1.5f;
        [Min(0f), Tooltip("How fast drill gains shrink as a combat stat rises past the line's starting value: gain / (1 + this × how far past, as a fraction). 0 = no falloff.")]
        public float trainingFalloff = 1.5f;

        [Header("Practising a skill (GDD §6.1)")]
        [Min(0f)] public float skillPracticeHours = 1.5f;
        [Min(0f)] public float skillPracticeFatigue = 10f;
        [Min(0f)] public float skillPracticeStress = 3f;
        [Min(0f), Tooltip("Mastery gained per practice session.")]
        public float masteryPerPractice = 8f;
        [Min(0f), Tooltip("Obedience gained per practice session: working together builds trust.")]
        public float obediencePerPractice = 2.5f;
    }
}
