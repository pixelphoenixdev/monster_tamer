using CreatureGame.Creatures;

namespace CreatureGame.Battle
{
    /// <summary>Turns an arena fighter into a wild creature of some species, at some strength.</summary>
    public static class WildCreature
    {
        /// <summary>
        /// How much tougher the wild is because your creature has grown: rises with its age in
        /// days (<see cref="LifecycleRules.wildStrengthPerDay"/>). 1 with no session.
        /// </summary>
        public static float AgeScale(Core.GameSession session) =>
            session != null && session.LifecycleRules != null && session.Creature != null
                ? session.LifecycleRules.WildStrengthFor(session.Creature.AgeDays)
                : 1f;

        /// <summary>
        /// Gives the fighter the species' look, element and skills, with its combat stats scaled by
        /// <paramref name="strength"/>. Its bond stats are left as the species has them.
        /// </summary>
        public static void Dress(Combatant creature, CreatureSpeciesDefinition species, float strength)
        {
            var stats = species.CreateStats();
            foreach (var stat in CreatureStats.All)
                if (!CreatureStats.IsBehavioral(stat))
                    stats.Set(stat, stats.Get(stat) * strength);
            creature.Stats.CopyFrom(stats);

            creature.SetSpecies(species);
            creature.SetAppearance(species.Sprite, species.Color);
            if (species.Affinity != null)
                creature.Affinity = species.Affinity;
            if (species.SkillPool.Count > 0)
                creature.SetLoadout(creature.BasicAttack, species.SkillPool);
            creature.name = species.DisplayName;
        }
    }
}
