using System;
using System.Collections.Generic;

namespace CreatureGame.Creatures
{
    /// <summary>
    /// The trainer's own progress, which outlives every creature (GDD §9). Level feeds the
    /// Evolution Chart's detail and each egg's inherited talent.
    /// </summary>
    public class PlayerProgress
    {
        readonly HashSet<string> discovered = new();

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }

        /// <summary>Ids of evolution branches the player has seen happen.</summary>
        public IReadOnlyCollection<string> DiscoveredBranchIds => discovered;

        public event Action<int> LeveledUp;

        public void AddXp(int amount, int xpPerLevel)
        {
            if (amount <= 0)
                return;

            Xp += amount;
            while (Xp >= xpPerLevel)
            {
                Xp -= xpPerLevel;
                Level++;
                LeveledUp?.Invoke(Level);
            }
        }

        public bool HasDiscovered(EvolutionBranchDefinition branch) => branch != null && discovered.Contains(branch.Id);

        public void Discover(EvolutionBranchDefinition branch)
        {
            if (branch != null)
                discovered.Add(branch.Id);
        }

        internal void Restore(int level, int xp, IEnumerable<string> discoveredBranchIds)
        {
            Level = Math.Max(1, level);
            Xp = Math.Max(0, xp);
            discovered.Clear();
            if (discoveredBranchIds == null)
                return;
            foreach (var id in discoveredBranchIds)
                discovered.Add(id);
        }
    }
}
