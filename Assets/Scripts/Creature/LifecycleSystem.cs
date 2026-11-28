using System;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Creatures
{
    /// <summary>What a finished life amounted to, for the player and the next egg.</summary>
    public readonly struct LifeSummary
    {
        public readonly string Name;
        public readonly int Generation;
        public readonly int AgeDays;
        public readonly string FinalForm;
        public readonly float Bond;
        public readonly int BattlesFought;
        public readonly float InheritedTalent;

        public LifeSummary(string name, int generation, int ageDays, string finalForm, float bond, int battlesFought, float inheritedTalent)
        {
            Name = name;
            Generation = generation;
            AgeDays = ageDays;
            FinalForm = finalForm;
            Bond = bond;
            BattlesFought = battlesFought;
            InheritedTalent = inheritedTalent;
        }
    }

    /// <summary>
    /// Ages the creature a day at a time and runs its life-stage transitions (GDD §5.1-5.2):
    /// eggs hatch, juveniles and adults evolve down whichever branch their stats have earned,
    /// and elders die and leave an egg that carries a little of them forward (GDD §5.7).
    /// </summary>
    public class LifecycleSystem : IDisposable
    {
        readonly CreatureState creature;
        readonly GameClock clock;
        readonly LifecycleRules rules;
        readonly PlayerProgress player;

        public LifecycleSystem(CreatureState creature, GameClock clock, LifecycleRules rules, PlayerProgress player)
        {
            this.creature = creature;
            this.clock = clock;
            this.rules = rules;
            this.player = player;
            clock.DayStarted += OnDayStarted;
        }

        public void Dispose() => clock.DayStarted -= OnDayStarted;

        /// <summary>Plain-language events for the UI log.</summary>
        public event Action<string> Notice;
        public event Action<CreatureSpeciesDefinition, CreatureSpeciesDefinition> Evolved;
        public event Action<LifeSummary> Died;

        public int StageLength(LifeStage stage) => stage switch
        {
            LifeStage.Egg => rules.daysAsEgg,
            LifeStage.Juvenile => rules.daysAsJuvenile,
            LifeStage.Adult => rules.daysAsAdult,
            LifeStage.Elder => rules.daysAsElder,
            _ => int.MaxValue,
        };

        /// <summary>Days left before the next transition, so the player can see it coming (GDD §5.1).</summary>
        public int DaysLeftInStage => Mathf.Max(0, StageLength(creature.Stage) - creature.DayOfStage);

        void OnDayStarted(int day)
        {
            creature.AgeDays++;
            creature.DayOfStage++;
            if (creature.DayOfStage >= StageLength(creature.Stage))
                Advance();
        }

        /// <summary>Moves the creature to its next life stage right now.</summary>
        public void Advance()
        {
            switch (creature.Stage)
            {
                case LifeStage.Egg: Hatch(); break;
                case LifeStage.Juvenile: Evolve(LifeStage.Adult); break;
                case LifeStage.Adult: Evolve(LifeStage.Elder); break;
                case LifeStage.Elder: Die(); break;
            }
        }

        void Hatch()
        {
            creature.Stage = LifeStage.Juvenile;
            creature.DayOfStage = 0;
            var baseStats = rules.hatchlingSpecies.CreateStats();
            creature.Stats.CopyFrom(baseStats);

            // Inheritance shows up twice: a body that takes after its parent's, and a faster rate
            // of growth for the rest of its life (GDD §5.7).
            var inherited = InheritedStats(baseStats, creature.ParentStats, creature.Talent, rules.parentGrowthShare);
            creature.Stats.CopyFrom(inherited);
            creature.ParentStats = null;

            creature.SetSpecies(rules.hatchlingSpecies);
            foreach (var command in rules.hatchlingSpecies.StartingCommands)
                creature.Learn(command);

            string born = DescribeInheritance(baseStats, inherited);
            Notice?.Invoke($"The egg hatched! {creature.Name} is a {rules.hatchlingSpecies.DisplayName} (generation {creature.Generation}, talent x{creature.Talent:0.00}{born}).");
        }

        /// <summary>
        /// A hatchling's stats: the hatchling form's base, plus a share of whatever its parent built
        /// up above that base, stat by stat. A parent that trained Attack hard passes down more
        /// Attack than Defense. The share grows with talent, so a well-bonded line inherits more.
        /// Behavioural stats and mastery aren't inherited; they're the new creature's to earn.
        /// </summary>
        public static CreatureStats InheritedStats(CreatureStats baseStats, CreatureStats parent, float talent, float growthShare)
        {
            var stats = baseStats.Clone();
            if (parent == null)
                return stats;

            float share = Mathf.Clamp01(growthShare * talent);
            foreach (var stat in CreatureStats.All)
            {
                if (CreatureStats.IsBehavioral(stat))
                    continue;

                float growth = Mathf.Max(0f, parent.Get(stat) - baseStats.Get(stat));
                stats.Set(stat, baseStats.Get(stat) + growth * share);
            }
            return stats;
        }

        static string DescribeInheritance(CreatureStats baseStats, CreatureStats inherited)
        {
            var gains = new System.Collections.Generic.List<string>();
            foreach (var stat in CreatureStats.All)
            {
                float gain = inherited.Get(stat) - baseStats.Get(stat);
                if (!CreatureStats.IsBehavioral(stat) && gain >= 0.5f)
                    gains.Add($"{stat} +{gain:0}");
            }
            return gains.Count > 0 ? $", taking after its parent: {string.Join(", ", gains)}" : "";
        }

        void Evolve(LifeStage nextStage)
        {
            var from = creature.Species;
            var branch = from != null ? from.ChooseBranch(creature.Stats) : null;

            creature.Stage = nextStage;
            creature.DayOfStage = 0;

            if (branch == null)
            {
                Notice?.Invoke($"{creature.Name} grew older, but stayed as it was.");
                return;
            }

            creature.SetSpecies(branch.Result);

            // Evolving is a real jump in strength: every combat stat grows by a share of what it is
            // now, then the new form adds its own bonus. Behavioural stats are its character, not its body.
            foreach (var stat in CreatureStats.All)
                if (!CreatureStats.IsBehavioral(stat))
                    creature.Stats.Set(stat, creature.Stats.Get(stat) * rules.evolutionStatMultiplier);
            foreach (var change in branch.Result.EvolutionBonus)
                creature.Stats.Add(change.stat, change.amount);

            player.Discover(branch);
            player.AddXp(rules.xpPerEvolution, rules.xpPerLevel);

            Evolved?.Invoke(from, branch.Result);
            string boost = rules.evolutionStatMultiplier > 1f ? $" Its combat stats rose by {rules.evolutionStatMultiplier - 1f:P0}." : "";
            Notice?.Invoke($"{creature.Name} evolved into {branch.Result.DisplayName}!{boost}");
        }

        void Die()
        {
            float bond = (creature.Stats.Get(StatId.Obedience) + creature.Stats.Get(StatId.Loyalty)) / 2f;
            float talent = Mathf.Min(rules.talentMax,
                rules.talentBase + rules.talentFromBond * bond / 100f + rules.talentPerPlayerLevel * (player.Level - 1));

            var summary = new LifeSummary(creature.Name, creature.Generation, creature.AgeDays,
                creature.Species != null ? creature.Species.DisplayName : "unknown", bond, creature.BattlesFought, talent);

            player.AddXp(rules.xpPerGeneration, rules.xpPerLevel);
            creature.ResetAsEgg(talent);

            Died?.Invoke(summary);
            Notice?.Invoke($"{summary.Name} died of old age at {summary.AgeDays} days, a {summary.FinalForm}. It left an egg (talent x{talent:0.00}).");
        }
    }
}
