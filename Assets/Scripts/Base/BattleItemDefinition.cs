using UnityEngine;

namespace CreatureGame.Base
{
    public enum BattleItemEffect
    {
        /// <summary>Restores a share of max HP to whichever creature it hits, friend or foe.</summary>
        Heal,
        /// <summary>Takes a share of max HP from whichever creature it hits, friend or foe.</summary>
        Damage,
    }

    /// <summary>
    /// Something the player can throw into the battle from the item list, like a Potion or a
    /// Rock. It affects whatever creature it hits. Capture balls are their own definition; the
    /// battle item list shows both.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Battle Item", fileName = "BattleItem")]
    public class BattleItemDefinition : ItemDefinition
    {
        [SerializeField] BattleItemEffect effect;

        [SerializeField, Range(0f, 1f), Tooltip("Share of the target's max HP healed or dealt.")]
        float maxHpFraction = 0.15f;

        public BattleItemEffect Effect => effect;
        public float MaxHpFraction => maxHpFraction;

        internal void Init(BattleItemEffect effect, float maxHpFraction)
        {
            this.effect = effect;
            this.maxHpFraction = maxHpFraction;
            Init(ItemKind.Tool, null);
        }
    }
}
