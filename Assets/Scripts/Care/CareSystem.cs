using System;
using System.Collections.Generic;
using CreatureGame.Battle;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Care
{
    public readonly struct CareResult
    {
        public readonly bool Success;
        public readonly string Message;

        CareResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }

        public static CareResult Ok(string message) => new(true, message);
        public static CareResult Fail(string message) => new(false, message);
    }

    /// <summary>
    /// The rules of the daily care loop (GDD §5.4-5.6): feeding, training, care actions, sleep,
    /// teaching commands, and what happens to the creature as time passes. Every action that
    /// takes time advances the <see cref="GameClock"/>, and the clock drives the passive changes.
    /// </summary>
    public class CareSystem : IDisposable
    {
        readonly CreatureState creature;
        readonly GameClock clock;
        readonly CareRules rules;
        bool starving;
        /// <summary>True only inside <see cref="Sleep"/>'s own clock advance, which wakes the creature itself.</summary>
        bool sleepingThrough;

        /// <summary>Things that happen on their own (hunger, getting sleepy, buffs wearing off), for the UI log.</summary>
        public event Action<string> Notice;

        readonly Base.Inventory pantry;

        /// <param name="pantry">Where food comes from. Null means unlimited food, for tests.</param>
        public CareSystem(CreatureState creature, GameClock clock, CareRules rules, Base.Inventory pantry = null)
        {
            this.creature = creature;
            this.clock = clock;
            this.rules = rules;
            this.pantry = pantry;
            clock.Advanced += PassTime;
            clock.DayStarted += OnNewDay;
        }

        public void Dispose()
        {
            clock.Advanced -= PassTime;
            clock.DayStarted -= OnNewDay;
        }

        public CreatureState Creature => creature;
        public CareRules Rules => rules;

        /// <summary>True while the creature is at home. Away, being awake wears it out instead.</summary>
        public bool AtBase { get; set; } = true;

        /// <summary>Extra multiplier on training gains, from base upgrades. Null means none.</summary>
        public Func<float> TrainingEfficiency { get; set; }

        /// <summary>
        /// The stats a creature of this line starts from. Drilling a combat stat above this (times
        /// talent, so an inherited head start isn't held against it) gives less and less. Null
        /// means no falloff.
        /// </summary>
        public CreatureStats TrainingReference { get; set; }

        public bool IsNight => clock.Hour >= rules.bedtimeHour || clock.Hour < rules.wakeHour;

        /// <summary>Share of the Stamina stat available in battle, lowered by Fatigue (GDD §5.6).</summary>
        public float StaminaCapFraction => 1f - creature.Fatigue / CreatureState.MeterMax * rules.fatigueStaminaPenalty;

        /// <summary>
        /// Sleepiness has reached the point where the creature needs a bed. It no longer drops off
        /// by itself; the player has to put it down, and until then it fights below its best.
        /// </summary>
        public bool IsSleepy => creature.Sleepiness >= rules.sleepyThreshold;

        /// <summary>The combined wellness boost (Refreshed, Early Riser) on one thing right now; 1 when none.</summary>
        public float WellnessMultiplier(WellnessStat stat) => Wellness.Multiplier(creature, clock.TotalHours, stat, rules);

        /// <summary>
        /// The stats the creature takes into a fight: food buffs added, then its condition
        /// (Sleepy, Injured, waking well) applied. The creature's own stats are left alone.
        /// </summary>
        public CreatureStats BuildBattleStats()
        {
            var stats = creature.BuildEffectiveStats();
            CreatureConditions.Apply(stats, IsSleepy, creature.IsInjured,
                WellnessMultiplier(WellnessStat.MaxHP), WellnessMultiplier(WellnessStat.MaxStamina), rules);
            // Care conditions last, on top of whatever the multipliers did.
            CareConditions.Apply(stats, creature, rules);
            return stats;
        }

        /// <summary>Multiplier on training gains: drops as Fatigue builds.</summary>
        public float TrainingMultiplier =>
            Mathf.Lerp(1f, rules.sleepyTrainingMultiplier, Mathf.InverseLerp(rules.sleepyFatigue, rules.collapseFatigue, creature.Fatigue));

        string Name => creature.Name;

        // --- Actions -----------------------------------------------------------------------

        public CareResult Feed(FoodItemDefinition food)
        {
            if (!CanBeCaredFor(out var blocked))
                return blocked;
            if (creature.Fullness >= rules.fullThreshold)
                return CareResult.Fail($"{Name} is too full to eat.");
            if (pantry != null && !pantry.TryConsume(food))
                return CareResult.Fail($"No {food.DisplayName} left. Grow or forage more.");

            creature.Fullness += food.Fullness;
            foreach (var nutrient in food.Nutrients)
                creature.AddNutrient(nutrient.nutrient, nutrient.amount);
            Apply(food.StatChanges);

            if (food.HasBuff)
            {
                var buff = food.TemporaryBuff;
                creature.AddBuff(new ActiveBuff
                {
                    stat = buff.stat,
                    amount = buff.amount,
                    expiresAtHour = clock.TotalHours + food.TimeCostHours + buff.durationHours,
                    source = food.DisplayName,
                });
            }

            clock.AdvanceHours(food.TimeCostHours);
            return CareResult.Ok($"{Name} ate {food.DisplayName}.");
        }

        /// <summary>
        /// True when the creature has banked enough of the drill's nutrient for its full gain. A
        /// drill that burns no nutrient always gets its full gain.
        /// </summary>
        public bool HasFullFuel(TrainingDrillDefinition drill) =>
            drill.Nutrient == Nutrient.None || creature.GetNutrient(drill.Nutrient) >= drill.NutrientUse;

        public CareResult Train(TrainingDrillDefinition drill)
        {
            if (!CanBeCaredFor(out var blocked))
                return blocked;

            // Banked nutrient powers the session; with none, the drill still works but weakly.
            float fuel = 1f, used = 0f;
            if (drill.Nutrient != Nutrient.None)
            {
                used = Mathf.Min(creature.GetNutrient(drill.Nutrient), drill.NutrientUse);
                fuel = drill.NutrientUse > 0f ? used / drill.NutrientUse : 0f;
                creature.AddNutrient(drill.Nutrient, -used);
            }

            // Inherited talent is why a later generation grows faster (GDD §5.7), base upgrades
            // make every session count for a little more, and so does having slept well.
            float multiplier = TrainingMultiplier * creature.Talent * (TrainingEfficiency?.Invoke() ?? 1f)
                * WellnessMultiplier(WellnessStat.Training) * Falloff(drill.Stat);
            float gain = (drill.BaseGain + drill.ReserveBonusGain * fuel) * multiplier;
            creature.Stats.Add(drill.Stat, gain);

            // Training tires, it doesn't stress; but a creature already stressed resents it.
            creature.TrainingsSinceRest++;
            if (creature.Stats.Get(StatId.Stress) >= rules.highStress)
            {
                creature.Stats.Add(StatId.Obedience, -rules.stressedTrainingBondLoss);
                creature.Stats.Add(StatId.Loyalty, -rules.stressedTrainingBondLoss);
            }

            // Drilling is discipline in itself, whatever the creature thinks of it.
            creature.Stats.Add(StatId.Discipline, rules.disciplinePerDrill);

            creature.Fatigue += drill.FatigueChange;
            creature.Fullness += drill.FullnessChange;
            Apply(drill.SideEffects);
            clock.AdvanceHours(drill.TimeCostHours);

            string message = $"{drill.DisplayName}: {drill.Stat} +{gain:0.0}";
            if (drill.Nutrient != Nutrient.None)
                message += $" ({used:0} {drill.Nutrient} burned)";
            if (TrainingMultiplier < 1f)
                message += ", sluggish from fatigue";
            return CareResult.Ok(message);
        }

        /// <summary>
        /// 1 up to the line's starting value of a combat stat, then shrinking as the stat climbs
        /// past it: each drill adds a little less than the last, so growth slows instead of
        /// running away (at falloff 1.5, double the start gives 40% of the gain).
        /// </summary>
        public float Falloff(StatId stat)
        {
            if (TrainingReference == null || CreatureStats.IsBehavioral(stat) || rules.trainingFalloff <= 0f)
                return 1f;
            float reference = TrainingReference.Get(stat) * creature.Talent;
            if (reference <= 0f)
                return 1f;
            float above = Mathf.Max(0f, creature.Stats.Get(stat) / reference - 1f);
            return 1f / (1f + rules.trainingFalloff * above);
        }

        public CareResult Perform(CareActionDefinition action)
        {
            if (!CanBeCaredFor(out var blocked))
                return blocked;
            if (action.RequiresBattleFeedback)
            {
                if (!creature.FeedbackPending)
                    return CareResult.Fail($"Nothing to {action.DisplayName.ToLowerInvariant()} right now. That comes after a battle.");
                creature.FeedbackPending = false;
            }

            Apply(action.StatChanges);
            creature.Fatigue += action.FatigueChange;
            creature.Fullness += action.FullnessChange;
            creature.HpFraction += action.HpRestore;
            if (action.CountsAsRest)
                creature.TrainingsSinceRest = 0;

            clock.AdvanceHours(action.TimeCostHours);
            return CareResult.Ok($"{action.DisplayName} with {Name}.");
        }

        /// <summary>
        /// What a bed offers right now, in menu order. A nap is always there. A night's sleep is
        /// there any time between bedtime and the small hours, however sleepy the creature is.
        /// Sleeping it all off is for a creature sleepy or worn out enough to be worth it. Empty
        /// when it can't sleep at all.
        /// </summary>
        public List<BedOption> BedOptions()
        {
            var options = new List<BedOption>();
            if (!CanBeCaredFor(out _))
                return options;

            if (IsBeforeTheSmallHours)
                options.Add(BedOption.UntilMorning);
            if (NeedsARefreshingSleep && HoursOf(BedOption.UntilRefreshed) > 0f)
                options.Add(BedOption.UntilRefreshed);
            options.Add(BedOption.Nap);
            return options;
        }

        /// <summary>Sleepy enough, or tired out enough, that sleeping it all off is worth offering.</summary>
        bool NeedsARefreshingSleep =>
            creature.Sleepiness >= rules.refreshedSleepMinimum || creature.Fatigue >= rules.sleepyFatigue;

        /// <summary>From bedtime until <see cref="CareRules.lastMorningSleepHour"/>: late enough for a night's sleep, not too late.</summary>
        bool IsBeforeTheSmallHours => clock.Hour >= rules.bedtimeHour || clock.Hour < rules.lastMorningSleepHour;

        /// <summary>How long a sleep of this kind would last if it started now.</summary>
        public float HoursOf(BedOption option) => option switch
        {
            BedOption.UntilMorning => HoursUntil(rules.wakeHour),
            BedOption.UntilRefreshed => Mathf.Max(
                HoursToClear(creature.Sleepiness, rules.sleepinessRecoveryPerHourAsleep),
                HoursToClear(creature.Fatigue, rules.fatigueRecoveryPerHourAsleep * WellnessMultiplier(WellnessStat.FatigueRegen))),
            _ => rules.napHours,
        };

        static float HoursToClear(float meter, float perHour) => meter > 0f && perHour > 0f ? meter / perHour : 0f;

        float HoursUntil(float hour)
        {
            float hours = hour - clock.Hour;
            return hours <= 0f ? hours + GameClock.HoursPerDay : hours;
        }

        /// <summary>
        /// Puts the creature to bed in one of the ways <see cref="BedOptions"/> offers. The end
        /// time and the kind of sleep go on the creature before any time passes, so a reload
        /// mid-sleep still wakes it at the right moment, in the right way.
        /// </summary>
        public CareResult Sleep(BedOption option)
        {
            if (creature.IsAsleep)
                return CareResult.Fail($"{Name} is already asleep.");
            if (!BedOptions().Contains(option))
                return CareResult.Fail(option switch
                {
                    BedOption.UntilMorning => $"{Name} isn't ready for a night's sleep right now.",
                    BedOption.UntilRefreshed => $"{Name} isn't sleepy enough to sleep it all off.",
                    _ => $"{Name} can't sleep right now.",
                });

            float hours = HoursOf(option);
            creature.IsAsleep = true;
            creature.SleepKind = option;
            creature.SleepUntilHour = clock.TotalHours + hours;
            // Slept through in one go, so the wake-up is ours to report, not PassTime's.
            WellnessKind? woke;
            sleepingThrough = true;
            try
            {
                clock.AdvanceHours(hours);
            }
            finally
            {
                sleepingThrough = false;
                // Whatever else happens overnight, the creature gets up in the morning.
                woke = WakeUp();
            }

            creature.TrainingsSinceRest = 0;
            string message = option switch
            {
                BedOption.UntilMorning => $"{Name} slept until morning.",
                BedOption.UntilRefreshed => $"{Name} slept until refreshed.",
                _ => $"{Name} took a nap.",
            };
            if (woke != null)
                message += $" It woke up {Wellness.DisplayName(woke.Value)}.";
            return CareResult.Ok(message);
        }

        /// <summary>
        /// Ends the current sleep. Sleeping well is felt for a few hours: sleeping it all off
        /// leaves the creature Refreshed, and a night's sleep that cleared every bit of
        /// Sleepiness by dawn makes it an Early Riser.
        /// </summary>
        /// <returns>The wellness effect it woke with, if any.</returns>
        WellnessKind? WakeUp()
        {
            if (!creature.IsAsleep)
                return null;

            // A proper sleep mends an injury; a nap isn't enough.
            if (creature.SleepKind != BedOption.Nap)
                creature.IsInjured = false;

            WellnessKind? granted = null;
            switch (creature.SleepKind)
            {
                case BedOption.UntilRefreshed:
                    // Sleeping it off means all of it: don't leave a sliver behind to float-point error.
                    creature.Sleepiness = 0f;
                    granted = WellnessKind.Refreshed;
                    break;
                case BedOption.UntilMorning when creature.Sleepiness <= 0f:
                    granted = WellnessKind.EarlyRiser;
                    break;
            }

            creature.IsAsleep = false;
            creature.SleepUntilHour = 0f;
            if (granted != null)
                creature.AddWellness(new WellnessEffect { kind = granted.Value, expiresAtHour = clock.TotalHours + rules.wellnessHours });
            return granted;
        }

        /// <summary>
        /// A sleep ends at its set time. Worked out from the creature's saved state alone, so no
        /// sleep can outlast a reload. A sleep with no set time can only come from an old save
        /// (the fatigue collapse is gone), and it ends at once.
        /// </summary>
        bool SleepIsOver => creature.SleepUntilHour <= 0f || clock.TotalHours >= creature.SleepUntilHour - 0.001f;

        /// <summary>Lets time pass. Works while the creature sleeps.</summary>
        public CareResult Wait(float hours)
        {
            clock.AdvanceHours(hours);
            return CareResult.Ok($"Waited {hours:0.#} hour(s).");
        }

        /// <summary>
        /// Practising one skill until it comes naturally (GDD §6.1). Mastery makes the creature
        /// both likelier to reach for that skill and better at landing it, and the shared work
        /// earns a little obedience.
        /// </summary>
        public CareResult PracticeSkill(SkillDefinition skill)
        {
            if (!CanBeCaredFor(out var blocked))
                return blocked;
            if (skill == null)
                return CareResult.Fail("No skill to practise.");

            float before = creature.Stats.GetMastery(skill.Id);
            creature.Stats.AddMastery(skill.Id, rules.masteryPerPractice);
            creature.Stats.Add(StatId.Obedience, rules.obediencePerPractice);
            creature.Stats.Add(StatId.Stress, rules.skillPracticeStress);
            creature.Fatigue += rules.skillPracticeFatigue;
            creature.TrainingsSinceRest++;
            clock.AdvanceHours(rules.skillPracticeHours);

            float now = creature.Stats.GetMastery(skill.Id);
            return CareResult.Ok($"Practised {skill.DisplayName}: mastery {before:0} → {now:0}.");
        }

        public bool CanTeach(CommandDefinition command, out string reason)
        {
            reason = null;
            if (creature.Knows(command))
                reason = "already known";
            else if (command.Prerequisite != null && !creature.Knows(command.Prerequisite))
                reason = $"needs {command.Prerequisite.DisplayName} first";
            else if (creature.Stats.Get(StatId.Intelligence) < command.IntelligenceRequired)
                reason = $"needs Intelligence {command.IntelligenceRequired:0}";
            return reason == null;
        }

        /// <summary>A command drill (GDD §6.5): learns the command at 0 Mastery.</summary>
        public CareResult Teach(CommandDefinition command)
        {
            if (!CanBeCaredFor(out var blocked))
                return blocked;
            if (!CanTeach(command, out string reason))
                return CareResult.Fail($"Can't teach {command.DisplayName}: {reason}.");

            creature.Learn(command);
            creature.Stats.Add(StatId.Stress, rules.teachStress);
            clock.AdvanceHours(rules.teachHours);
            return CareResult.Ok($"{Name} learned {command.DisplayName}!");
        }

        /// <summary>Carries a fight's results back into the creature and opens the praise/correct window.</summary>
        /// <param name="chargeTime">False when the trip's time is already being charged elsewhere, as on an expedition.</param>
        /// <param name="obedienceChange">Net Obedience change from praise and scolding in the fight.</param>
        public void ApplyBattleResult(CreatureStats battleStats, float hpFraction, bool knockedOut, bool chargeTime = true,
            float obedienceChange = 0f)
        {
            foreach (var mastery in battleStats.MasteryEntries)
                creature.Stats.SetMastery(mastery.CommandId, mastery.Value);

            // Carried home as a change rather than a copy, so a food buff in the fight isn't baked in.
            if (obedienceChange != 0f)
                creature.Stats.Add(StatId.Obedience, obedienceChange);

            creature.HpFraction = knockedOut ? rules.knockoutHpFraction : hpFraction;
            creature.Fatigue += rules.battleFatigue;
            if (knockedOut)
                creature.Stats.Add(StatId.Stress, rules.knockoutStress);

            creature.FeedbackPending = true;
            creature.TrainingsSinceRest++;
            if (chargeTime)
                clock.AdvanceHours(rules.battleHours);
        }

        // --- Passive changes ---------------------------------------------------------------

        void PassTime(float hours)
        {
            bool wasSleepy = IsSleepy;
            float fatigueRegen = WellnessMultiplier(WellnessStat.FatigueRegen);
            if (creature.IsAsleep)
            {
                creature.Sleepiness -= rules.sleepinessRecoveryPerHourAsleep * hours;
                creature.Fatigue -= rules.fatigueRecoveryPerHourAsleep * fatigueRegen * hours;
                creature.Fullness -= rules.fullnessDrainPerHourAsleep * hours;
                creature.Stats.Add(StatId.Stress, -rules.stressRecoveryPerHourAsleep * hours);
                creature.HpFraction += rules.hpRecoveryPerHourAsleep * WellnessMultiplier(WellnessStat.HpRegen) * hours;
            }
            else
            {
                // Every waking hour counts towards bedtime, restful or not.
                creature.Sleepiness += rules.sleepinessPerHourAwake * hours;
                creature.Fullness -= rules.fullnessDrainPerHourAwake * hours;
                if (AtBase)
                {
                    // Pottering about at home: it winds down, and only activities tire it out.
                    creature.Fatigue -= rules.fatigueRecoveryPerHourAtBase * fatigueRegen * hours;
                    creature.Stats.Add(StatId.Stress, -rules.stressRecoveryPerHourAtBase * hours);
                }
                else
                {
                    creature.Fatigue += rules.fatiguePerHourAwake * hours;
                }
            }

            if (creature.Fullness <= 0f)
            {
                creature.Stats.Add(StatId.Stress, rules.starvingStressPerHour * hours);
                if (!starving)
                    Notice?.Invoke($"{Name} is starving!");
                starving = true;
            }
            else
            {
                starving = false;
            }

            foreach (var buff in creature.RemoveExpiredBuffs(clock.TotalHours))
                Notice?.Invoke($"{buff.source}'s {buff.stat} boost wore off.");
            foreach (var effect in creature.RemoveExpiredWellness(clock.TotalHours))
                Notice?.Invoke($"{Name} is no longer {Wellness.DisplayName(effect.kind)}.");

            // It no longer drops off by itself: it gets Sleepy and waits for the player to put it to bed.
            if (!wasSleepy && IsSleepy && !creature.IsAsleep)
                Notice?.Invoke($"{Name} is getting sleepy. Find a bed.");

            // Normally Sleep() reports its own ending; this is a sleep resumed after a reload.
            if (creature.IsAsleep && SleepIsOver && !sleepingThrough)
            {
                var woke = WakeUp();
                if (woke != null)
                    Notice?.Invoke($"{Name} woke up {Wellness.DisplayName(woke.Value)}.");
            }
        }

        void OnNewDay(int day)
        {
            if (creature.Stats.Get(StatId.Stress) < rules.highStress)
                return;

            creature.Stats.Add(StatId.Obedience, -rules.stressedDayBondLoss);
            creature.Stats.Add(StatId.Loyalty, -rules.stressedDayBondLoss);
            Notice?.Invoke($"{Name} woke up stressed and withdrawn.");
        }

        void Apply(IReadOnlyList<StatChange> changes)
        {
            foreach (var change in changes)
                creature.Stats.Add(change.stat, change.amount);
        }

        /// <summary>An egg can't be cared for, and neither can a sleeping creature.</summary>
        bool CanBeCaredFor(out CareResult blocked)
        {
            blocked = creature.Stage switch
            {
                LifeStage.Egg => CareResult.Fail("The egg hasn't hatched yet. All it needs is time."),
                LifeStage.Dead => CareResult.Fail($"{Name} is gone."),
                _ when creature.IsAsleep => CareResult.Fail($"{Name} is asleep."),
                _ => default,
            };
            return blocked.Message == null;
        }
    }
}
