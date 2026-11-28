using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>An elemental type for skills and creature affinities (GDD §6.6). A missing element means Neutral.</summary>
    [CreateAssetMenu(menuName = "Creature Game/Element", fileName = "Element")]
    public class ElementDefinition : GameDefinition
    {
        [SerializeField]
        Color color = Color.white;

        public Color Color => color;
    }
}
