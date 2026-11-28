using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// A ball thrown at a wild creature (GDD §7). Better balls multiply the odds rather than
    /// replacing them, so wearing the target down is still what makes a capture work — a good
    /// ball shortens the fight it takes, it doesn't excuse skipping it.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Capture Ball", fileName = "CaptureBall")]
    public class CaptureBallDefinition : ItemDefinition
    {
        [SerializeField, Min(0.1f), Tooltip("Multiplies the capture chance. 1 is a plain ball.")]
        float captureMultiplier = 1f;

        public float CaptureMultiplier => captureMultiplier;

        internal void Init(float captureMultiplier)
        {
            this.captureMultiplier = captureMultiplier;
            Init(ItemKind.Tool, null);
        }
    }
}
