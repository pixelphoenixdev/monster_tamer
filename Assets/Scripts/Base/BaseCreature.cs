using System.Collections.Generic;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// A captured creature living at the base (GDD §7, §8). It arrives wary and works badly
    /// until it's been looked after for a while, and it is never the raised "hero" creature.
    /// </summary>
    public class BaseCreature
    {
        public const float MaxTaming = 100f;

        float taming;

        public BaseCreature(string name, CreatureSpeciesDefinition species, float taming = 20f)
        {
            Name = name;
            Species = species;
            Taming = taming;
        }

        public string Name { get; }
        public CreatureSpeciesDefinition Species { get; }

        JobDefinition job;

        /// <summary>Changing jobs starts the shift over.</summary>
        public JobDefinition Job
        {
            get => job;
            set
            {
                if (job == value)
                    return;
                job = value;
                ShiftProgress = 0f;
            }
        }

        /// <summary>Consecutive days it hasn't been fed.</summary>
        public int DaysUnfed { get; set; }

        /// <summary>0-1 through the current shift. Finishing one delivers the job's output.</summary>
        public float ShiftProgress { get; internal set; }

        float stamina = MaxTaming;
        float stress;

        /// <summary>0-100. Spent by working; at 0 the creature has to stop for a breather.</summary>
        public float Stamina
        {
            get => stamina;
            internal set => stamina = Mathf.Clamp(value, 0f, MaxTaming);
        }

        /// <summary>0-100. Builds while working; at 100 the creature downs tools.</summary>
        public float Stress
        {
            get => stress;
            internal set => stress = Mathf.Clamp(value, 0f, MaxTaming);
        }

        /// <summary>True while it's taking a breather instead of working.</summary>
        public bool OnBreak { get; internal set; }

        /// <summary>Work-speed multiplier from whatever it last ate. 1 is normal.</summary>
        public float SpeedBoost { get; internal set; } = 1f;

        /// <summary>When that boost runs out, in <see cref="Core.GameClock.TotalHours"/>.</summary>
        public float BoostEndsAtHour { get; internal set; }

        /// <summary>Worn out or wound up: it needs to stop.</summary>
        public bool NeedsBreak => stamina <= 0f || stress >= MaxTaming;

        /// <summary>A full night's rest puts it right.</summary>
        internal void RestForTheNight()
        {
            stamina = MaxTaming;
            stress = 0f;
            OnBreak = false;
        }

        /// <summary>What it handed over last, for the player to see its work land.</summary>
        public string LastDelivery { get; internal set; }

        /// <summary>Everything it has contributed over its working life, by name.</summary>
        public Dictionary<string, int> Contribution { get; } = new();

        /// <summary>True when it has a job but there's nothing to do (an empty farm, say).</summary>
        public bool Idle { get; internal set; }

        internal void RecordContribution(string what, int amount)
        {
            if (amount <= 0)
                return;
            Contribution.TryGetValue(what, out int existing);
            Contribution[what] = existing + amount;
        }

        /// <summary>1 and up, raised by feeding it essence. Higher ranks work faster and tire slower.</summary>
        public int Rank { get; internal set; } = 1;

        /// <summary>Points towards the next rank.</summary>
        public float RankPoints { get; internal set; }

        /// <summary>0-100: how settled it is, grown by feeding it day after day.</summary>
        public float Taming
        {
            get => taming;
            set => taming = Mathf.Clamp(value, 0f, MaxTaming);
        }

        /// <summary>How good it is at a job, 0-3 (GDD §8).</summary>
        public int SuitabilityFor(JobDefinition job)
        {
            if (job == null || Species == null)
                return 0;

            foreach (var suitability in Species.WorkSuitability)
                if (suitability.job == job)
                    return suitability.rank;
            return 0;
        }

        /// <summary>Half-hearted when newly caught, full strength once settled.</summary>
        public float Effort => 0.5f + 0.5f * (taming / MaxTaming);

        /// <summary>Work done in a day at its assigned job, in job units.</summary>
        public float OutputFor(JobDefinition job) => SuitabilityFor(job) * Effort;
    }
}
