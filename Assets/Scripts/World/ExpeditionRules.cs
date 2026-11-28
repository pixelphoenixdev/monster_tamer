using System.Collections.Generic;
using CreatureGame.Base;
using UnityEngine;

namespace CreatureGame.World
{
    /// <summary>The arithmetic behind an expedition, kept separate so it can be tested on its own.</summary>
    public static class ExpeditionRules
    {
        /// <summary>Picks a weighted encounter. <paramref name="roll"/> is a uniform value in [0, 1).</summary>
        public static WildSpawn? PickEncounter(IReadOnlyList<WildSpawn> table, float roll)
        {
            float total = 0f;
            foreach (var entry in table)
                if (entry.species != null)
                    total += Mathf.Max(0f, entry.weight);

            if (total <= 0f)
                return null;

            float threshold = Mathf.Clamp01(roll) * total;
            foreach (var entry in table)
            {
                if (entry.species == null)
                    continue;
                threshold -= Mathf.Max(0f, entry.weight);
                if (threshold < 0f)
                    return entry;
            }

            return null;
        }

        /// <summary>How strong a wild creature is: its own strength, plus depth, plus night.</summary>
        public static float Strength(in WildSpawn spawn, ExpeditionZoneDefinition zone, int depth, bool night)
        {
            float strength = spawn.strength <= 0f ? 1f : spawn.strength;
            strength *= 1f + zone.StrengthPerDepth * depth;
            if (night)
                strength *= zone.NightStrength;
            return strength;
        }

        /// <summary>Loot scales with how deep the creature was found.</summary>
        public static int LootAmount(int baseAmount, ExpeditionZoneDefinition zone, int depth) =>
            Mathf.Max(1, Mathf.RoundToInt(baseAmount * (1f + zone.LootPerDepth * depth)));

        public static void GrantLoot(Inventory stock, ItemAmount[] loot, ExpeditionZoneDefinition zone, int depth, List<string> report = null)
        {
            if (loot == null)
                return;

            foreach (var entry in loot)
            {
                if (entry.item == null)
                    continue;
                int amount = LootAmount(entry.amount, zone, depth);
                stock.Add(entry.item, amount);
                report?.Add($"{amount} x {entry.item.DisplayName}");
            }
        }

        /// <summary>Rolls each food drop on its own. <paramref name="roll"/> returns uniform values in [0, 1).</summary>
        public static void GrantFood(Inventory stock, FoodDrop[] drops, ExpeditionZoneDefinition zone, int depth,
            System.Func<float> roll, List<string> report = null)
        {
            if (drops == null)
                return;

            foreach (var drop in drops)
            {
                if (drop.food == null || roll() >= drop.chance)
                    continue;
                int amount = LootAmount(Mathf.Max(1, drop.amount), zone, depth);
                stock.Add(drop.food, amount);
                report?.Add($"{amount} x {drop.food.DisplayName}");
            }
        }

        /// <summary>Hours to walk home from this depth: the deeper you pushed, the longer it takes.</summary>
        public static float HoursHome(ExpeditionZoneDefinition zone, int depth) =>
            zone.HoursToArrive + zone.HoursHomePerStep * depth;
    }
}
