using UnityEngine;

namespace CreatureGame.Core
{
    /// <summary>
    /// Base class for all data-driven content (species, commands, foods, ...).
    /// Save data refers to definitions by <see cref="Id"/>, never by asset reference,
    /// so an id must not change once saves exist that use it.
    /// </summary>
    public abstract class GameDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Stable id used by save data. Leave empty to use the asset name.")]
        string id;

        [SerializeField]
        string displayName;

        public string Id => string.IsNullOrWhiteSpace(id) ? name : id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    }
}
