using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// What the trainer's party can do out in the world: the best work skill between the raised
    /// creature and the companion crew member. A creature that's still an egg, gone, or asleep
    /// can't lend a hand.
    /// </summary>
    public static class PartySkills
    {
        /// <summary>The party's best rank (0-3) at a kind of work, and who has it. Rank 0 and null when nobody can.</summary>
        public static (int rank, string who) Best(CreatureState main, BaseCreature companion, WorkKind kind)
        {
            int rank = 0;
            string who = null;

            if (main != null && main.Stage != LifeStage.Egg && main.IsAlive && !main.IsAsleep)
            {
                int mine = WorkSkills.RankFor(main.Species, kind);
                if (mine > 0)
                    (rank, who) = (mine, main.Name);
            }

            if (companion != null)
            {
                int theirs = WorkSkills.RankFor(companion.Species, kind);
                if (theirs > rank)
                    (rank, who) = (theirs, companion.Name);
            }
            return (rank, who);
        }

        public static (int rank, string who) Best(GameSession session, WorkKind kind) =>
            session == null ? (0, null) : Best(session.Creature, session.Base.Companion, kind);
    }
}
