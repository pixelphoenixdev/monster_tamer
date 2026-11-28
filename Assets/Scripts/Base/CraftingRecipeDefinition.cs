using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>Something the base can make out of gathered materials (GDD §8).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Crafting Recipe", fileName = "Recipe")]
    public class CraftingRecipeDefinition : GameDefinition
    {
        [SerializeField, TextArea] string description;
        [SerializeField] ItemAmount[] cost = new ItemAmount[0];
        [SerializeField] ItemAmount result;
        [SerializeField, Min(0f)] float hours = 1f;

        public string Description => description;
        public ItemAmount[] Cost => cost;
        public ItemAmount Result => result;
        public float Hours => hours;

        internal void Init(ItemAmount[] cost, ItemAmount result, float hours)
        {
            this.cost = cost;
            this.result = result;
            this.hours = hours;
        }
    }
}
