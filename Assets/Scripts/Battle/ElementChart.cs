using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Type effectiveness (GDD §6.6): how much damage each attacking element deals to each
    /// defending affinity. Pairs not listed, and anything Neutral, deal 1x.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Element Chart", fileName = "ElementChart")]
    public class ElementChart : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ElementDefinition attacker;
            public ElementDefinition defender;
            [Min(0f)] public float multiplier;
        }

        [SerializeField, Min(1f), Tooltip("Damage bonus when a skill's element matches its user's affinity.")]
        float sameElementBonus = 1.25f;

        [SerializeField]
        List<Entry> entries = new();

        public float SameElementBonus
        {
            get => sameElementBonus;
            internal set => sameElementBonus = value;
        }

        public float Multiplier(ElementDefinition attacker, ElementDefinition defender)
        {
            if (attacker == null || defender == null)
                return 1f;

            foreach (var entry in entries)
                if (entry.attacker == attacker && entry.defender == defender)
                    return entry.multiplier;
            return 1f;
        }

        public void SetMultiplier(ElementDefinition attacker, ElementDefinition defender, float multiplier)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].attacker == attacker && entries[i].defender == defender)
                {
                    entries[i] = new Entry { attacker = attacker, defender = defender, multiplier = multiplier };
                    return;
                }
            }
            entries.Add(new Entry { attacker = attacker, defender = defender, multiplier = multiplier });
        }
    }
}
