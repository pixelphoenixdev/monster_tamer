using System;
using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Care;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Overworld
{
    public enum BattleOutcome
    {
        /// <summary>The enemy went down.</summary>
        Won,
        /// <summary>The raised creature went down.</summary>
        Lost,
        /// <summary>The trainer walked away from the fight.</summary>
        Fled,
        /// <summary>The enemy was caught.</summary>
        Captured,
    }

    /// <summary>
    /// What a fight out in the world leaves behind. Winning takes the enemy off the map for the
    /// day and pays out its loot and some trainer XP. Catching it takes it off the map too.
    /// Losing costs the purse and some Loyalty, and the creature comes home injured. Fleeing
    /// changes nothing. Pure rules; the arena decides the outcome and where to go next.
    /// </summary>
    public static class EncounterOutcome
    {
        /// <returns>What was won, for the notice ("2 x Wood").</returns>
        public static List<string> ApplyWin(Encounter encounter, WorldState world, WorldMapDefinition map, Inventory stock,
            PlayerProgress player, LifecycleRules lifecycle, Func<float> roll)
        {
            var report = new List<string>();
            MarkDefeated(encounter, world);
            player.AddXp(lifecycle.xpPerWorldWin, lifecycle.xpPerLevel);

            if (map == null || encounter.spawnIndex < 0 || encounter.spawnIndex >= map.Enemies.Count)
                return report;

            var spawn = map.Enemies[encounter.spawnIndex];
            if (spawn.loot != null)
                foreach (var entry in spawn.loot)
                {
                    if (entry.item == null || entry.amount <= 0)
                        continue;
                    stock.Add(entry.item, entry.amount);
                    report.Add($"{entry.amount} x {entry.item.DisplayName}");
                }
            if (spawn.food != null)
                foreach (var drop in spawn.food)
                {
                    if (drop.food == null || roll() >= drop.chance)
                        continue;
                    int amount = Mathf.Max(1, drop.amount);
                    stock.Add(drop.food, amount);
                    report.Add($"{amount} x {drop.food.DisplayName}");
                }
            return report;
        }

        public static void ApplyCaptured(Encounter encounter, WorldState world) => MarkDefeated(encounter, world);

        /// <returns>The coins lost.</returns>
        public static int ApplyLoss(HomeBase home, CreatureState creature, CareRules rules)
        {
            creature.Stats.Add(StatId.Loyalty, -rules.worldLossLoyalty);
            creature.IsInjured = true;
            return home.LoseAllCoins();
        }

        static void MarkDefeated(Encounter encounter, WorldState world)
        {
            var enemy = world.For(encounter.mapId).Enemy(encounter.enemyId);
            if (enemy != null)
                enemy.defeated = true;
        }
    }
}
