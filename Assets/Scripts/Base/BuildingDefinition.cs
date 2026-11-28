using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>Something built at the base out of gathered materials (GDD §8).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Building", fileName = "Building")]
    public class BuildingDefinition : GameDefinition
    {
        [SerializeField, TextArea] string description;
        [SerializeField] ItemAmount[] cost = new ItemAmount[0];
        [SerializeField, Min(0), Tooltip("Extra creatures that can be put to work.")]
        int workerSlots;
        [SerializeField, Min(0), Tooltip("Extra farm plots opened up.")]
        int farmPlots;
        [SerializeField, Min(0), Tooltip("Plots this waters by itself each day.")]
        int plotsWateredDaily;
        [SerializeField, Tooltip("Can be built once more for every base upgrade, rather than just once.")]
        bool repeatsWithUpgrades;

        public string Description => description;
        public bool RepeatsWithUpgrades => repeatsWithUpgrades;
        public ItemAmount[] Cost => cost;
        public int WorkerSlots => workerSlots;
        public int FarmPlots => farmPlots;
        public int PlotsWateredDaily => plotsWateredDaily;

        internal void Init(string description, ItemAmount[] cost, int workerSlots, int farmPlots, int plotsWateredDaily,
            bool repeatsWithUpgrades = false)
        {
            this.repeatsWithUpgrades = repeatsWithUpgrades;
            this.description = description;
            this.cost = cost;
            this.workerSlots = workerSlots;
            this.farmPlots = farmPlots;
            this.plotsWateredDaily = plotsWateredDaily;
        }
    }
}
