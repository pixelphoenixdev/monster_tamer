using System;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// One line of the shop's price list. Anything listed can be sold back for a share of its
    /// price; only lines marked for sale can be bought.
    /// </summary>
    [Serializable]
    public struct ShopEntry
    {
        [Tooltip("An item or a food.")]
        public GameDefinition goods;
        [Min(1), Tooltip("Coins to buy one.")]
        public int price;
        [Tooltip("The shop stocks it. Unticked, the shop only buys it off you.")]
        public bool forSale;
    }
}
