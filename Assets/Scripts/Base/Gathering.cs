using System.Collections.Generic;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// What a forager, scavenger, lumberjack or miner brings back from one shift. A skilled gatherer brings more, and
    /// better: it makes one pick per level of skill, can reach finer things the more skilled it is,
    /// leans towards the finest it can reach, and brings more of each.
    /// </summary>
    public static class Gathering
    {
        public const int MaxSkill = 3;

        /// <param name="pool">Everything that could turn up, each with its gather tier (0 = never).</param>
        /// <param name="skill">The gatherer's skill at the job (its work suitability rank), 1-3.</param>
        /// <returns>What was found, one entry per kind of thing, with how many.</returns>
        public static List<(GameDefinition goods, int amount)> Roll(IReadOnlyList<(GameDefinition goods, int tier)> pool, int skill, System.Random rng)
        {
            var found = new List<(GameDefinition goods, int amount)>();
            skill = Mathf.Clamp(skill, 0, MaxSkill);
            if (skill == 0)
                return found;

            var reachable = new List<(GameDefinition goods, int tier)>();
            foreach (var entry in pool)
                if (entry.goods != null && entry.tier >= 1 && entry.tier <= skill)
                    reachable.Add(entry);
            if (reachable.Count == 0)
                return found;

            for (int pick = 0; pick < skill; pick++)
            {
                var goods = Pick(reachable, skill, rng);
                int amount = rng.Next(skill, skill + 2); // 1-2, 2-3 or 3-4
                int index = found.FindIndex(f => f.goods == goods);
                if (index >= 0)
                    found[index] = (goods, found[index].amount + amount);
                else
                    found.Add((goods, amount));
            }
            return found;
        }

        /// <summary>How strongly a gatherer of this skill leans towards things of this tier: tier^(skill − 1).</summary>
        public static float Weight(int tier, int skill) => Mathf.Pow(tier, skill - 1);

        static GameDefinition Pick(List<(GameDefinition goods, int tier)> reachable, int skill, System.Random rng)
        {
            float total = 0f;
            foreach (var entry in reachable)
                total += Weight(entry.tier, skill);

            float threshold = (float)rng.NextDouble() * total;
            foreach (var entry in reachable)
            {
                threshold -= Weight(entry.tier, skill);
                if (threshold < 0f)
                    return entry.goods;
            }
            return reachable[reachable.Count - 1].goods;
        }
    }
}
