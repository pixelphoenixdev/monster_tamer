using System.Collections.Generic;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Something the trainer can walk up to and use with the interact key: a bed, a chest.
    /// Every enabled one is listed in <see cref="All"/> so the trainer can find the nearest
    /// without physics.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        static readonly List<Interactable> all = new();

        [SerializeField, Min(0.1f), Tooltip("How close the trainer must be to use it.")]
        float range = 1.5f;

        public static IReadOnlyList<Interactable> All => all;

        public float Range { get => range; set => range = value; }
        public Vector2 Position => transform.position;

        /// <summary>What the on-screen hint says, e.g. "Bed". Null or empty hides the hint.</summary>
        public abstract string Prompt { get; }

        /// <summary>False while it has nothing to offer (e.g. an opened chest). It's then skipped.</summary>
        public virtual bool CanInteract => true;

        public abstract void Interact(PlayerCharacter trainer);

        protected virtual void OnEnable() => all.Add(this);
        protected virtual void OnDisable() => all.Remove(this);

        /// <summary>The nearest usable one within its own range of <paramref name="position"/>, or null.</summary>
        public static Interactable NearestTo(Vector2 position)
        {
            Interactable nearest = null;
            float best = float.MaxValue;
            foreach (var candidate in all)
            {
                if (!candidate.CanInteract)
                    continue;
                float distance = Vector2.Distance(position, candidate.Position);
                if (distance <= candidate.range && distance < best)
                {
                    best = distance;
                    nearest = candidate;
                }
            }
            return nearest;
        }
    }
}
