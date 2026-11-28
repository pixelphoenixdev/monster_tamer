using System;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    public enum ItemKind
    {
        Material,
        Seed,
        /// <summary>Something used up doing a thing, like a capture ball.</summary>
        Tool,
    }

    /// <summary>Something the base can stockpile: materials and seeds. Food has its own definition.</summary>
    [CreateAssetMenu(menuName = "Creature Game/Item", fileName = "Item")]
    public class ItemDefinition : GameDefinition
    {
        [SerializeField] ItemKind kind = ItemKind.Material;
        [SerializeField, TextArea] string description;
        [SerializeField, Range(0, 3), Tooltip("What a scavenger must be skilled at to bring it back: 1 common, 2 good, 3 fine. 0 = never scavenged (unless a map's chests hold it).")]
        int gatherTier;

        public ItemKind Kind => kind;
        public string Description => description;
        public int GatherTier { get => gatherTier; internal set => gatherTier = value; }

        internal void Init(ItemKind kind, string description)
        {
            this.kind = kind;
            this.description = description;
        }
    }

    /// <summary>A quantity of one item, for costs and yields.</summary>
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition item;
        [Min(1)] public int amount;
    }
}
