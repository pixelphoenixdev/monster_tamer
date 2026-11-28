using System.Collections.Generic;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Sanity checks for authored maps: every way out has a way back, and every table points at
    /// real content. Run by a test, so broken map wiring fails the build rather than a playtest.
    /// </summary>
    public static class WorldMapChecks
    {
        public static List<string> FindProblems(IEnumerable<WorldMapDefinition> maps)
        {
            var problems = new List<string>();
            foreach (var map in maps)
            {
                if (map == null)
                {
                    problems.Add("a missing (null) map");
                    continue;
                }

                var edges = new HashSet<MapEdge>();
                foreach (var exit in map.Exits)
                {
                    if (!edges.Add(exit.edge))
                        problems.Add($"{map.name}: two exits on the {exit.edge} edge");

                    // Home is always there to return to; any other exit needs a matching way back.
                    if (exit.target == null)
                        continue;
                    if (!exit.target.TryGetExit(exit.arriveAt, out var back))
                        problems.Add($"{map.name} {exit.edge} → {exit.target.name}: no exit on its {exit.arriveAt} edge to come back by");
                    else if (back.target != map || back.arriveAt != exit.edge)
                        problems.Add($"{map.name} {exit.edge} → {exit.target.name}: its {exit.arriveAt} exit doesn't lead back to {map.name} {exit.edge}");
                }

                foreach (var spawn in map.Enemies)
                    if (spawn.species == null)
                        problems.Add($"{map.name}: an enemy entry with no species");
                if (map.Enemies.Count == 0 && map.EnemyCount.y > 0)
                    problems.Add($"{map.name}: enemies wanted but the enemy table is empty");
                if (map.EnemyCount.x > map.EnemyCount.y)
                    problems.Add($"{map.name}: enemy count min is above max");

                foreach (var loot in map.ChestLootTable)
                {
                    if (loot.goods == null)
                        problems.Add($"{map.name}: a chest loot entry with nothing in it");
                    if (loot.min > loot.max)
                        problems.Add($"{map.name}: chest loot {(loot.goods != null ? loot.goods.name : "?")} min is above max");
                }
                if (map.ChestLootTable.Count == 0 && map.ChestCount.y > 0)
                    problems.Add($"{map.name}: chests wanted but the loot table is empty");
                if (map.ChestCount.x > map.ChestCount.y)
                    problems.Add($"{map.name}: chest count min is above max");
            }
            return problems;
        }
    }
}
