using System.Collections.Generic;
using CreatureGame.Creatures;

namespace CreatureGame.Care
{
    /// <summary>The raised creature's four care meters, each seen the "good" way round (full = good).</summary>
    public enum CareMeter
    {
        /// <summary>Fullness as it is.</summary>
        Fullness,
        /// <summary>The opposite of Fatigue.</summary>
        Energy,
        /// <summary>The opposite of Sleepiness.</summary>
        Rest,
        /// <summary>The opposite of Stress.</summary>
        Calm,
    }

    /// <summary>One care condition the creature has right now, e.g. Rest tier 1 "Rested".</summary>
    public readonly struct CareCondition
    {
        public readonly CareMeter Meter;
        /// <summary>−1 for the debuff, 1 or 2 for the buffs.</summary>
        public readonly int Tier;
        public readonly string Name;

        public CareCondition(CareMeter meter, int tier, string name)
        {
            Meter = meter;
            Tier = tier;
            Name = name;
        }

        public bool IsDebuff => Tier < 0;
    }

    /// <summary>
    /// Buffs and debuffs from how well the creature is looked after. Each care meter, read as a
    /// "good" value from 0 to 1, gives a debuff when it runs low, and one or two tiers of buff when
    /// it's kept high. Each tier moves two stats by a few points in battle. Like the other conditions,
    /// they apply to the battle copy of the stats, never the creature's own.
    /// </summary>
    public static class CareConditions
    {
        public static readonly CareMeter[] All = { CareMeter.Fullness, CareMeter.Energy, CareMeter.Rest, CareMeter.Calm };

        /// <summary>0-1, where 1 is as good as it gets (full, full of energy, rested, calm).</summary>
        public static float GoodValue(CreatureState creature, CareMeter meter) => meter switch
        {
            CareMeter.Fullness => creature.Fullness / CreatureState.MeterMax,
            CareMeter.Energy => 1f - creature.Fatigue / CreatureState.MeterMax,
            CareMeter.Rest => 1f - creature.Sleepiness / CreatureState.MeterMax,
            _ => 1f - creature.Stats.Get(StatId.Stress) / CreatureStats.BehavioralMax,
        };

        /// <summary>−1 below the debuff line, 2 from the top tier's line, 1 from the first tier's, otherwise 0.</summary>
        public static int Tier(float goodValue, CareRules rules) =>
            goodValue < rules.careDebuffBelow ? -1
            : goodValue >= rules.careTier2At ? 2
            : goodValue >= rules.careTier1At ? 1
            : 0;

        /// <summary>The condition's name, or null for tier 0 (nothing to show).</summary>
        public static string Name(CareMeter meter, int tier) => (meter, tier) switch
        {
            (CareMeter.Fullness, -1) => "Hungry",
            (CareMeter.Fullness, 1) => "Well-fed",
            (CareMeter.Fullness, 2) => "Hearty",
            (CareMeter.Energy, -1) => "Worn Out",
            (CareMeter.Energy, 1) => "Energetic",
            (CareMeter.Energy, 2) => "Tireless",
            (CareMeter.Rest, -1) => "Drowsy",
            (CareMeter.Rest, 1) => "Rested",
            (CareMeter.Rest, 2) => "Fully Rested",
            (CareMeter.Calm, -1) => "Stressed",
            (CareMeter.Calm, 1) => "Calm",
            (CareMeter.Calm, 2) => "Serene",
            _ => null,
        };

        /// <summary>The two stats a meter's conditions move.</summary>
        public static StatId[] Stats(CareMeter meter) => meter switch
        {
            CareMeter.Fullness => new[] { StatId.Attack, StatId.MaxHP },
            CareMeter.Energy => new[] { StatId.Stamina, StatId.Speed },
            CareMeter.Rest => new[] { StatId.Defense, StatId.Stamina },
            _ => new[] { StatId.Obedience, StatId.Discipline },
        };

        /// <summary>Every condition the creature has right now, in meter order.</summary>
        public static List<CareCondition> Active(CreatureState creature, CareRules rules)
        {
            var active = new List<CareCondition>();
            foreach (var meter in All)
            {
                int tier = Tier(GoodValue(creature, meter), rules);
                if (tier != 0)
                    active.Add(new CareCondition(meter, tier, Name(meter, tier)));
            }
            return active;
        }

        /// <summary>
        /// Adds each condition to a battle copy of the stats, in place: the debuff takes one tier's
        /// worth off, and the buffs add a tier's worth per tier (so tier 2 adds twice as much).
        /// A tier is a share of a combat stat (<see cref="CareRules.careTierPercent"/>), so a full
        /// belly helps a young creature and a grown one alike rather than doubling the young one's
        /// Attack; on the 0-100 bond stats it's flat points.
        /// </summary>
        public static void Apply(CreatureStats stats, CreatureState creature, CareRules rules)
        {
            // Shares are of the stats as they came in, so two meters on one stat simply add up.
            var before = stats.Clone();
            foreach (var condition in Active(creature, rules))
                foreach (var stat in Stats(condition.Meter))
                    stats.Add(stat, condition.Tier * Step(stat, before, rules));
        }

        /// <summary>One tier's worth on a stat: a share of a combat stat, flat points on a bond stat.</summary>
        public static float Step(StatId stat, CreatureStats stats, CareRules rules) =>
            CreatureStats.IsBehavioral(stat) ? rules.careTierPoints : stats.Get(stat) * rules.careTierPercent;
    }
}
