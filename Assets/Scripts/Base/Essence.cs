using CreatureGame.Battle;
using CreatureGame.Creatures;

namespace CreatureGame.Base
{
    /// <summary>
    /// What a released crew member leaves behind. Fed to another crew member it fills their rank
    /// bar: the higher the tier the more it fills, and it goes further in a creature of the same
    /// element, and further still in one of the very same kind.
    /// </summary>
    public class EssenceStack
    {
        public EssenceStack(CreatureSpeciesDefinition species, int tier, int count)
        {
            Species = species;
            Tier = tier < 1 ? 1 : tier;
            Count = count;
        }

        /// <summary>The creature it came from.</summary>
        public CreatureSpeciesDefinition Species { get; }

        /// <summary>1 and up: the rank of the creature that was released.</summary>
        public int Tier { get; }

        /// <summary>Its element, the source creature's affinity. Null is neutral.</summary>
        public ElementDefinition Element => Species != null ? Species.Affinity : null;

        public int Count { get; internal set; }

        public bool Matches(CreatureSpeciesDefinition species, int tier) => Species == species && Tier == tier;

        public string DisplayName
        {
            get
            {
                string source = Species != null ? Species.DisplayName : "Unknown";
                string element = Element != null ? Element.DisplayName : "Neutral";
                return $"{source} essence (tier {Tier}, {element})";
            }
        }
    }
}
