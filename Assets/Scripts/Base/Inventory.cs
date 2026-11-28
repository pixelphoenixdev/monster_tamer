using System.Collections.Generic;
using CreatureGame.Core;

namespace CreatureGame.Base
{
    /// <summary>
    /// The base's stockpile, counted by definition id so it can hold items and food alike and
    /// be saved as plain data.
    /// </summary>
    public class Inventory
    {
        readonly Dictionary<string, int> counts = new();

        public IReadOnlyDictionary<string, int> Counts => counts;

        public int Count(GameDefinition definition) => definition != null && counts.TryGetValue(definition.Id, out int count) ? count : 0;

        public void Add(GameDefinition definition, int amount)
        {
            if (definition == null || amount == 0)
                return;

            int total = Count(definition) + amount;
            if (total <= 0)
                counts.Remove(definition.Id);
            else
                counts[definition.Id] = total;
        }

        public bool Has(GameDefinition definition, int amount = 1) => Count(definition) >= amount;

        public bool TryConsume(GameDefinition definition, int amount = 1)
        {
            if (!Has(definition, amount))
                return false;

            Add(definition, -amount);
            return true;
        }

        public bool CanAfford(IReadOnlyList<ItemAmount> cost)
        {
            foreach (var entry in cost)
                if (!Has(entry.item, entry.amount))
                    return false;
            return true;
        }

        public bool TryPay(IReadOnlyList<ItemAmount> cost)
        {
            if (!CanAfford(cost))
                return false;

            foreach (var entry in cost)
                Add(entry.item, -entry.amount);
            return true;
        }

        public void Clear() => counts.Clear();

        internal void Restore(string id, int count)
        {
            if (count > 0)
                counts[id] = count;
        }
    }
}
