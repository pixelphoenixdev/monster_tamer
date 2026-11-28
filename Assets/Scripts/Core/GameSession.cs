using CreatureGame.Care;
using CreatureGame.Creatures;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureGame.Core
{
    /// <summary>
    /// Survives scene loads and owns the run: the clock, the raised creature, its care rules,
    /// its lifecycle and the player's own progress. Put one in every playable scene. The first
    /// one becomes the session and later copies remove themselves, so any scene can be played
    /// directly from the editor.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameSession : MonoBehaviour
    {
        [SerializeField] CreatureSpeciesDefinition startingSpecies;
        [SerializeField] string creatureName = "Pip";
        [SerializeField] CareRules careRules;
        [SerializeField] LifecycleRules lifecycleRules;
        [SerializeField] Base.BaseRules baseRules;
        [SerializeField] ContentRegistry content;
        [SerializeField, Tooltip("What the base starts with: a few seeds and a meal or two.")]
        Base.ItemAmount[] startingItems = new Base.ItemAmount[0];
        [SerializeField] Care.FoodItemDefinition[] startingFood = new Care.FoodItemDefinition[0];

        [Header("Clock")]
        [SerializeField, Min(1f), Tooltip("Real seconds for one full in-game day.")]
        float realSecondsPerGameDay = 1200f;
        [SerializeField, Min(1)] int startDay = 1;
        [SerializeField, Range(0f, 23.99f)] float startHour = 8f;

        [SerializeField, Min(1f), Tooltip("Time runs this much faster while the creature sleeps or an egg is waiting, so the player isn't left clicking through empty hours.")]
        float idleTimeScale = 30f;

        [Header("Saving")]
        [SerializeField, Tooltip("Load the save on startup, if there is one.")]
        bool loadOnStart = true;
        [SerializeField, Tooltip("Save at the start of every in-game day.")]
        bool autosaveDaily = true;

        public static GameSession Instance { get; private set; }

        /// <summary>The save slot this game lives in (1-based).</summary>
        public int Slot { get; private set; } = 1;

        public GameClock Clock { get; private set; }
        public CreatureState Creature { get; private set; }
        public CareSystem Care { get; private set; }
        public LifecycleSystem Lifecycle { get; private set; }
        public PlayerProgress Player { get; private set; }
        public Base.HomeBase Base { get; private set; }
        /// <summary>Today's chests, enemies and beds out in the world, map by map.</summary>
        public Overworld.WorldState World { get; private set; } = new();
        /// <summary>Where the trainer is headed across the next scene load.</summary>
        public Overworld.TravelPlan Travel { get; } = new();
        /// <summary>The world fight under way, from the enemy's touch until the battle's outcome is settled. Null for sparring.</summary>
        public Overworld.Encounter PendingEncounter { get; set; }
        /// <summary>The zone chosen at the base, read when the expedition scene loads.</summary>
        public World.ExpeditionZoneDefinition PendingZone { get; set; }

        public ContentRegistry Content => content;
        public LifecycleRules LifecycleRules => lifecycleRules;
        public Base.BaseRules BaseRules => baseRules;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (careRules == null)
                careRules = ScriptableObject.CreateInstance<CareRules>();
            if (lifecycleRules == null)
                lifecycleRules = ScriptableObject.CreateInstance<LifecycleRules>();
            if (baseRules == null)
                baseRules = ScriptableObject.CreateInstance<Base.BaseRules>();

            Clock = new GameClock(realSecondsPerGameDay, startDay, startHour);
            Creature = CreatureState.Create(startingSpecies, creatureName);
            Player = new PlayerProgress();
            Base = new Base.HomeBase(Clock, baseRules, content);
            Care = new CareSystem(Creature, Clock, careRules, Base.Stock);
            Lifecycle = new LifecycleSystem(Creature, Clock, lifecycleRules, Player);
            Care.TrainingEfficiency = () => Base.UpgradeMultiplier * Base.TrainingStationMultiplier;
            if (lifecycleRules.hatchlingSpecies != null)
                Care.TrainingReference = lifecycleRules.hatchlingSpecies.CreateStats();

            // The creature only winds down while it's at home.
            Care.AtBase = SceneManager.GetActiveScene().name == SceneNames.Base;
            SceneManager.activeSceneChanged += OnSceneChanged;

            StockStartingSupplies();

            // The main menu says which slot and whether to start over; played straight from the
            // editor there's no request, and it's slot 1 as it always was.
            var start = SessionStart.Take();
            Slot = start != null ? Mathf.Clamp(start.slot, 1, SaveService.SlotCount) : 1;
            if (start != null && start.newGame)
                Save(); // claims the slot, so the menu shows it as used even before the first autosave
            else if ((start != null || loadOnStart) && content != null && SaveService.SaveExists(SaveService.SlotPath(Slot)))
                Load();

            if (autosaveDaily)
                Clock.DayStarted += _ => Save();
        }

        /// <summary>True while nothing can be done but wait, so the clock runs fast.</summary>
        public bool IsFastForwarding => Creature.IsAsleep || Creature.Stage == LifeStage.Egg;

        void Update()
        {
            // A duplicate copy still ticks for the frame before Unity destroys it.
            if (Clock == null)
                return;

            Clock.Tick(Time.deltaTime * (IsFastForwarding ? idleTimeScale : 1f));
        }

        void OnDestroy()
        {
            if (Instance != this)
                return;

            SceneManager.activeSceneChanged -= OnSceneChanged;
            Care.Dispose();
            Lifecycle.Dispose();
            Base.Dispose();
            Instance = null;
        }

        void OnSceneChanged(Scene previous, Scene next) => Care.AtBase = next.name == SceneNames.Base;

        void StockStartingSupplies()
        {
            foreach (var entry in startingItems)
                Base.Stock.Add(entry.item, entry.amount);
            foreach (var food in startingFood)
                Base.Stock.Add(food, 3);
        }

        /// <summary>Counts a finished battle towards the creature's history and the player's level.</summary>
        public void RecordBattle()
        {
            Creature.BattlesFought++;
            Player.AddXp(lifecycleRules.xpPerBattle, lifecycleRules.xpPerLevel);
        }

        public void Save() => SaveService.SaveToFile(SaveService.Capture(Clock, Creature, Player, Base, World), SaveService.SlotPath(Slot));

        public bool Load()
        {
            if (content == null || !SaveService.TryLoadFromFile(out var data, SaveService.SlotPath(Slot)))
                return false;

            SaveService.Restore(data, Clock, Creature, Player, Base, content, World);
            return true;
        }

        /// <summary>
        /// Saves, ends this session and goes back to the main menu. A new session starts from
        /// whatever the menu picks next.
        /// </summary>
        public void ReturnToMainMenu()
        {
            Save();
            PendingEncounter = null;
            Destroy(gameObject);
            SceneManager.LoadSceneAsync(SceneNames.MainMenu);
        }
    }
}
