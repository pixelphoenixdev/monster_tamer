using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A tree, boulder, scrap pile or berry bush out in the world. Only a party with the right work
    /// skill can use it (the raised creature's or the companion's): Lumbering chops a tree for wood,
    /// Mining breaks a boulder for stone, Scavenging picks through scrap for chest-like finds, more
    /// and better than a chest, and Foraging picks a bush for berries. A better rank gathers more.
    /// Used ones stay spent until the map's next day.
    /// </summary>
    public class FieldNode : Interactable
    {
        FieldNodeState state;
        WorldMapDefinition map;
        SpriteRenderer body;
        Color freshColor;

        public FieldNodeState State => state;

        public void Setup(FieldNodeState state, WorldMapDefinition map, SpriteRenderer body)
        {
            this.state = state;
            this.map = map;
            this.body = body;
            freshColor = body != null ? body.color : Color.white;
            ShowState();
        }

        public override bool CanInteract => state != null && !state.used;

        public override string Prompt
        {
            get
            {
                if (state == null)
                    return null;
                var skill = SkillFor(state.kind);
                var (rank, _) = PartySkills.Best(GameSession.Instance, skill);
                return rank > 0 ? $"{Verb(state.kind)} {Noun(state.kind)}" : $"{Capitalised(Noun(state.kind))}  <color=#ffb35c>(needs {WorkSkills.Name(skill)})</color>";
            }
        }

        public override void Interact(PlayerCharacter trainer)
        {
            var session = GameSession.Instance;
            if (session == null || state == null || state.used)
                return;

            var skill = SkillFor(state.kind);
            var (rank, who) = PartySkills.Best(session, skill);
            if (rank <= 0)
            {
                Toast.Show($"A creature with {WorkSkills.Name(skill)} could {Verb(state.kind).ToLowerInvariant()} this. Take one along as your companion (Esc → Companion).");
                return;
            }

            var found = Gather(state, rank, map, session.BaseRules, session.Base.Stock, new System.Random());
            ShowState();
            Toast.Show(found.Count > 0
                ? $"{who} {Past(state.kind)} the {Noun(state.kind)}: {string.Join(", ", found)}."
                : $"{who} {Past(state.kind)} the {Noun(state.kind)}, but found nothing.");
        }

        void ShowState()
        {
            if (body != null && state != null)
                body.color = state.used ? Color.Lerp(freshColor, new Color(0.35f, 0.32f, 0.3f), 0.65f) : freshColor;
        }

        // --- The rules, kept apart from the scene so they can be tested -------------------------

        /// <summary>The work skill a kind of node needs.</summary>
        public static WorkKind SkillFor(FieldNodeKind kind) => kind switch
        {
            FieldNodeKind.Tree => WorkKind.Lumbering,
            FieldNodeKind.Boulder => WorkKind.Mining,
            FieldNodeKind.ScrapPile => WorkKind.Scavenging,
            _ => WorkKind.Foraging,
        };

        /// <summary>
        /// Uses a node up and puts what it gave into the stores. Returns what was found ("3 x Wood").
        /// Nothing for a node that's already used or a party without the skill (rank 0).
        /// </summary>
        public static List<string> Gather(FieldNodeState node, int rank, WorldMapDefinition map, BaseRules rules, Inventory stock, System.Random rng)
        {
            var found = new List<string>();
            if (node == null || node.used || rank <= 0)
                return found;

            node.used = true;
            foreach (var (goods, amount) in Roll(node.kind, rank, map, rules, rng))
            {
                stock.Add(goods, amount);
                found.Add($"{amount} x {goods.DisplayName}");
            }
            return found;
        }

        /// <summary>What a node of this kind gives a party of this rank.</summary>
        public static List<(GameDefinition goods, int amount)> Roll(FieldNodeKind kind, int rank, WorldMapDefinition map, BaseRules rules, System.Random rng)
        {
            var found = new List<(GameDefinition goods, int amount)>();
            if (rank <= 0 || rules == null)
                return found;

            if (kind == FieldNodeKind.ScrapPile)
                return RollScrap(rank, map, rules, rng);

            GameDefinition goods = kind switch
            {
                FieldNodeKind.Tree => rules.treeYield,
                FieldNodeKind.Boulder => rules.boulderYield,
                _ => rules.bushYield,
            };
            if (goods == null)
                return found;

            int least = rules.fieldYieldBase + rank;
            found.Add((goods, rng.Next(least, least + 2)));
            return found;
        }

        /// <summary>
        /// Picks through scrap: drawn from the map's chest loot, but more finds than any chest
        /// holds, odds nudged towards the rarer things, and a little more of each the better the
        /// scavenger.
        /// </summary>
        static List<(GameDefinition goods, int amount)> RollScrap(int rank, WorldMapDefinition map, BaseRules rules, System.Random rng)
        {
            var found = new List<(GameDefinition goods, int amount)>();
            if (map == null || map.ChestLootTable.Count == 0)
                return found;

            var table = map.ChestLootTable;
            float exponent = 1f - Mathf.Clamp01(rules.scrapRareBias);
            float total = 0f;
            foreach (var loot in table)
                total += Weight(loot, exponent);
            if (total <= 0f)
                return found;

            int finds = Mathf.Max(1, map.LootPerChest.y) + rules.scrapExtraFinds + rank;
            for (int i = 0; i < finds; i++)
            {
                float threshold = (float)rng.NextDouble() * total;
                ChestLoot picked = table[table.Count - 1];
                foreach (var loot in table)
                {
                    threshold -= Weight(loot, exponent);
                    if (threshold < 0f)
                    {
                        picked = loot;
                        break;
                    }
                }
                if (picked.goods == null)
                    continue;

                int min = Mathf.Max(1, picked.min), max = Mathf.Max(min, picked.max);
                int amount = rng.Next(min, max + 1) + (rank - 1);
                int index = found.FindIndex(f => f.goods == picked.goods);
                if (index >= 0)
                    found[index] = (picked.goods, found[index].amount + amount);
                else
                    found.Add((picked.goods, amount));
            }
            return found;
        }

        static float Weight(ChestLoot loot, float exponent) =>
            loot.goods == null || loot.weight <= 0f ? 0f : Mathf.Pow(loot.weight, exponent);

        static string Noun(FieldNodeKind kind) => kind switch
        {
            FieldNodeKind.Tree => "tree",
            FieldNodeKind.Boulder => "boulder",
            FieldNodeKind.ScrapPile => "scrap pile",
            _ => "berry bush",
        };

        static string Verb(FieldNodeKind kind) => kind switch
        {
            FieldNodeKind.Tree => "Chop",
            FieldNodeKind.Boulder => "Break",
            FieldNodeKind.ScrapPile => "Scavenge",
            _ => "Pick",
        };

        static string Past(FieldNodeKind kind) => kind switch
        {
            FieldNodeKind.Tree => "chopped",
            FieldNodeKind.Boulder => "broke",
            FieldNodeKind.ScrapPile => "picked through",
            _ => "picked",
        };

        static string Capitalised(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
