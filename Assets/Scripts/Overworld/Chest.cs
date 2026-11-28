using System;
using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A treasure chest out in the world. Opening it moves what it holds into the base's stores
    /// and marks it opened in the world state, so it stays empty for the rest of the day.
    /// </summary>
    public class Chest : Interactable
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] Color openedColor = new(0.45f, 0.35f, 0.25f);

        ChestState state;
        Inventory stock;
        Func<string, GameDefinition> resolve;

        public ChestState State => state;

        public override string Prompt => "Open chest";
        public override bool CanInteract => state != null && !state.opened && stock != null;

        /// <summary>Hooks the chest to its saved state and to where its loot goes.</summary>
        public void Setup(ChestState state, Inventory stock, Func<string, GameDefinition> resolve, SpriteRenderer body)
        {
            this.state = state;
            this.stock = stock;
            this.resolve = resolve;
            this.body = body;
            ShowState();
        }

        public override void Interact(PlayerCharacter trainer)
        {
            var found = Open(state, stock, resolve);
            ShowState();
            Toast.Show(found.Count > 0 ? $"Found {string.Join(", ", found)}." : "It's empty.");
        }

        /// <summary>
        /// Empties a chest into the stores, once. Returns what was found ("2 x Wood"), or nothing
        /// if it was already open. Loot that no longer exists in the game is skipped.
        /// </summary>
        public static List<string> Open(ChestState chest, Inventory stock, Func<string, GameDefinition> resolve)
        {
            var found = new List<string>();
            if (chest == null || chest.opened)
                return found;

            chest.opened = true;
            foreach (var entry in chest.loot)
            {
                var goods = resolve(entry.goodsId);
                if (goods == null || entry.amount <= 0)
                    continue;
                stock.Add(goods, entry.amount);
                found.Add($"{entry.amount} x {goods.DisplayName}");
            }
            return found;
        }

        void ShowState()
        {
            if (body != null && state != null && state.opened)
                body.color = openedColor;
        }
    }
}
