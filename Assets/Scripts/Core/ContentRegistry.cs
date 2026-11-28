using System.Collections.Generic;
using CreatureGame.Battle;
using CreatureGame.Care;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Core
{
    /// <summary>
    /// Every authored definition in one place, looked up by id. Save data stores ids, so this is
    /// what turns a loaded save back into real assets. Repopulate it from the Inspector's
    /// context menu after adding content.
    /// </summary>
    [CreateAssetMenu(menuName = "Creature Game/Content Registry", fileName = "ContentRegistry")]
    public class ContentRegistry : ScriptableObject
    {
        [SerializeField] List<CreatureSpeciesDefinition> species = new();
        [SerializeField] List<EvolutionBranchDefinition> branches = new();
        [SerializeField] List<CommandDefinition> commands = new();
        [SerializeField] List<SkillDefinition> skills = new();
        [SerializeField] List<ElementDefinition> elements = new();
        [SerializeField] List<FoodItemDefinition> foods = new();
        [SerializeField] List<TrainingDrillDefinition> drills = new();
        [SerializeField] List<CareActionDefinition> careActions = new();
        [SerializeField] List<Base.ItemDefinition> items = new();
        [SerializeField] List<Base.CropDefinition> crops = new();
        [SerializeField] List<Base.JobDefinition> jobs = new();
        [SerializeField] List<Base.BuildingDefinition> buildings = new();
        [SerializeField] List<World.ExpeditionZoneDefinition> zones = new();
        [SerializeField] List<World.ResourceNodeDefinition> resourceNodes = new();
        [SerializeField] List<Base.CraftingRecipeDefinition> recipes = new();
        [SerializeField] List<Overworld.WorldMapDefinition> maps = new();

        Dictionary<string, GameDefinition> byId;

        public IReadOnlyList<CreatureSpeciesDefinition> Species => species;
        public IReadOnlyList<EvolutionBranchDefinition> Branches => branches;
        public IReadOnlyList<CommandDefinition> Commands => commands;
        public IReadOnlyList<SkillDefinition> Skills => skills;
        public IReadOnlyList<FoodItemDefinition> Foods => foods;
        public IReadOnlyList<CareActionDefinition> CareActions => careActions;
        public IReadOnlyList<TrainingDrillDefinition> Drills => drills;
        public IReadOnlyList<Base.CropDefinition> Crops => crops;
        public IReadOnlyList<Base.JobDefinition> Jobs => jobs;
        public IReadOnlyList<Base.BuildingDefinition> Buildings => buildings;
        public IReadOnlyList<Base.ItemDefinition> Items => items;
        public IReadOnlyList<World.ExpeditionZoneDefinition> Zones => zones;
        public IReadOnlyList<Base.CraftingRecipeDefinition> Recipes => recipes;
        public IReadOnlyList<Overworld.WorldMapDefinition> Maps => maps;

        /// <summary>The definition with this id, or null.</summary>
        public T Get<T>(string id) where T : GameDefinition
        {
            if (string.IsNullOrEmpty(id))
                return null;

            byId ??= Build();
            return byId.TryGetValue(id, out var definition) ? definition as T : null;
        }

        Dictionary<string, GameDefinition> Build()
        {
            var map = new Dictionary<string, GameDefinition>();
            void AddAll<T>(List<T> list) where T : GameDefinition
            {
                foreach (var definition in list)
                    if (definition != null)
                        map[definition.Id] = definition;
            }

            AddAll(species);
            AddAll(branches);
            AddAll(commands);
            AddAll(skills);
            AddAll(elements);
            AddAll(foods);
            AddAll(drills);
            AddAll(careActions);
            AddAll(items);
            AddAll(crops);
            AddAll(jobs);
            AddAll(buildings);
            AddAll(zones);
            AddAll(resourceNodes);
            AddAll(recipes);
            AddAll(maps);
            return map;
        }

        void OnValidate() => byId = null;

#if UNITY_EDITOR
        [ContextMenu("Find all content")]
        void FindAllContent()
        {
            species = FindAssets<CreatureSpeciesDefinition>();
            branches = FindAssets<EvolutionBranchDefinition>();
            commands = FindAssets<CommandDefinition>();
            skills = FindAssets<SkillDefinition>();
            elements = FindAssets<ElementDefinition>();
            foods = FindAssets<FoodItemDefinition>();
            drills = FindAssets<TrainingDrillDefinition>();
            careActions = FindAssets<CareActionDefinition>();
            items = FindAssets<Base.ItemDefinition>();
            crops = FindAssets<Base.CropDefinition>();
            jobs = FindAssets<Base.JobDefinition>();
            buildings = FindAssets<Base.BuildingDefinition>();
            zones = FindAssets<World.ExpeditionZoneDefinition>();
            resourceNodes = FindAssets<World.ResourceNodeDefinition>();
            recipes = FindAssets<Base.CraftingRecipeDefinition>();
            maps = FindAssets<Overworld.WorldMapDefinition>();
            byId = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        static List<T> FindAssets<T>() where T : Object
        {
            var found = new List<T>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
                found.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
            return found;
        }
#endif
    }
}
