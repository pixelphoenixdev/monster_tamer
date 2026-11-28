using System.Collections.Generic;
using CreatureGame.Creatures;

namespace CreatureGame.Base
{
    /// <summary>
    /// A creature's work skills, by kind of work rather than by job asset: the same ranks that
    /// decide how well it works a base job decide what it can gather out in the world.
    /// </summary>
    public static class WorkSkills
    {
        /// <summary>The kinds of work that also count out in the world, in display order.</summary>
        public static readonly WorkKind[] FieldSkills = { WorkKind.Lumbering, WorkKind.Mining, WorkKind.Scavenging, WorkKind.Foraging };

        /// <summary>This species' rank (0-3) at a kind of work: its best job of that kind.</summary>
        public static int RankFor(CreatureSpeciesDefinition species, WorkKind kind)
        {
            int best = 0;
            if (species == null)
                return best;
            foreach (var suitability in species.WorkSuitability)
                if (suitability.job != null && suitability.job.Kind == kind && suitability.rank > best)
                    best = suitability.rank;
            return best;
        }

        public static string Name(WorkKind kind) => kind.ToString();

        /// <summary>"Lumbering ★★, Mining ★" for every work skill it has, or "none".</summary>
        public static string Describe(CreatureSpeciesDefinition species)
        {
            var parts = new List<string>();
            if (species != null)
                foreach (WorkKind kind in System.Enum.GetValues(typeof(WorkKind)))
                {
                    int rank = RankFor(species, kind);
                    if (rank > 0)
                        parts.Add($"{Name(kind)} {new string('★', rank)}");
                }
            return parts.Count > 0 ? string.Join(", ", parts) : "none";
        }
    }
}
