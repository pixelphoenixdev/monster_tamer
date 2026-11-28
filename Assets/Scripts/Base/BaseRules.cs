using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>Tunable numbers for the base, farm, crew and capturing (GDD §7-8).</summary>
    [CreateAssetMenu(menuName = "Creature Game/Base Rules", fileName = "BaseRules")]
    public class BaseRules : ScriptableObject
    {
        [Header("Farm")]
        [Min(1)] public int startingPlots = 4;
        [Min(0f)] public float plantHours = 0.5f;
        [Min(0f), Tooltip("Hauling a watering can yourself: 20 minutes a plot.")]
        public float waterHours = 20f / 60f;
        [Min(0f)] public float harvestHours = 0.5f;
        [Min(0f)] public float buildHours = 2f;

        [Header("Watering")]
        [Min(0f), Tooltip("Water a plot loses each hour.")]
        public float waterDrainPerHour = 4f;
        [Min(0f), Tooltip("Water added by one watering.")]
        public float waterPerWatering = 60f;
        [Range(0f, 100f), Tooltip("At or above this, a plot is considered soaked and not worth watering again.")]
        public float soakedWater = 90f;
        [Range(0f, 100f), Tooltip("Above this much water, crops grow at full speed.")]
        public float dampWater = 30f;
        [Range(0f, 100f), Tooltip("Above this, they grow at the drying-out speed.")]
        public float dryingWater = 10f;
        [Range(0f, 100f), Tooltip("Above this, they barely creep along. At or below it they stop.")]
        public float parchedWater = 1f;
        [Range(0f, 1f)] public float dryingGrowthSpeed = 0.5f;
        [Range(0f, 1f)] public float parchedGrowthSpeed = 0.2f;

        [Header("Gardening (by the gardener's aptitude, ranks 1-3)")]
        [Tooltip("Harvest multiplier at gardening rank 1, 2 and 3. Rounded to whole crops, never below one.")]
        public float[] gardeningYieldMultiplier = { 1f, 1.5f, 2f };
        [Tooltip("Chance a gardener's harvest also gives back the crop's seeds, at gardening rank 1, 2 and 3.")]
        public float[] gardeningSeedChance = { 0.4f, 0.65f, 0.9f };

        [Header("Crew")]
        [Min(0)] public int startingWorkerSlots = 2;
        [Range(0f, 100f), Tooltip("How settled a freshly caught creature is.")]
        public float startingTaming = 20f;
        [Min(0f)] public float tamingPerFedDay = 5f;
        [Min(0f)] public float tamingLostWhenUnfed = 10f;
        [Range(0f, 1f), Tooltip("How well a hungry creature works. It sulks, but it doesn't down tools entirely.")]
        public float unfedWorkMultiplier = 0.5f;

        [Header("The working day")]
        [Range(0f, 24f), Tooltip("Hour the crew start work.")]
        public float workStartHour = 7f;
        [Range(0f, 24f), Tooltip("Hour the crew knock off for the night.")]
        public float workEndHour = 19f;
        [Min(0.1f), Tooltip("Global multiplier on how fast the crew get through a shift.")]
        public float workSpeedMultiplier = 2f;

        [Header("Crew stamina and stress")]
        [Min(0f)] public float staminaPerWorkHour = 10f;
        [Min(0f)] public float stressPerWorkHour = 7f;
        [Min(0f), Tooltip("Stamina recovered per hour of a breather.")]
        public float staminaPerBreakHour = 25f;
        [Min(0f), Tooltip("Stress shed per hour of a breather.")]
        public float stressReliefPerBreakHour = 20f;
        [Range(0f, 100f), Tooltip("Stamina it waits for before going back to work.")]
        public float backToWorkStamina = 50f;
        [Range(0f, 100f), Tooltip("Stress it needs to be under before going back to work.")]
        public float backToWorkStress = 50f;

        [Header("Capturing (GDD §7)")]
        [Tooltip("Every kind of ball the player can throw, plainest first. One is spent per attempt, caught or not.")]
        public CaptureBallDefinition[] captureBalls = new CaptureBallDefinition[0];

        [Header("Battle items")]
        [Tooltip("Items listed in the battle item menu alongside the capture balls, e.g. Potion and Rock.")]
        public BattleItemDefinition[] battleItems = new BattleItemDefinition[0];

        [Header("Base upgrades (one unlocked per trainer level gained)")]
        [Tooltip("Materials one base upgrade costs.")]
        public ItemAmount[] upgradeCost = new ItemAmount[0];
        [Min(0f)] public float upgradeHours = 3f;
        [Min(0f), Tooltip("Extra training gain and crew work speed per upgrade.")]
        public float upgradeEfficiencyBonus = 0.05f;

        [Header("Training station (upgraded once per base level)")]
        [Tooltip("Materials for each training station upgrade in turn: the first buys level 2, the next level 3, and so on. " +
                 "Past the end, the last one's amounts grow by that much again per extra level.")]
        public UpgradeCost[] trainingStationCosts = new UpgradeCost[0];
        [Min(0f)] public float trainingStationUpgradeHours = 2f;
        [Min(0f), Tooltip("Extra training gain per training station upgrade.")]
        public float trainingStationBonus = 0.1f;

        [Header("Shop")]
        [Min(0)] public int startingCoins = 100;
        [Range(0f, 1f), Tooltip("Share of the price the shop pays when you sell to it.")]
        public float sellPriceFraction = 0.5f;
        [Tooltip("Everything the shop deals in, with its price.")]
        public ShopEntry[] shop = new ShopEntry[0];

        [Header("Essence and rank")]
        [Min(1), Tooltip("Essence left behind by a released crew member. Its tier is that creature's rank.")]
        public int essencePerRelease = 1;
        [Min(0f), Tooltip("Rank points one essence gives, per tier.")]
        public float essencePointsPerTier = 25f;
        [Min(1f), Tooltip("Rank points to go from rank 1 to 2. Each rank after needs this much more again.")]
        public float rankPointsBase = 100f;
        [Min(1)] public int maxRank = 10;
        [Min(1f), Tooltip("Essence of the creature's own element goes this much further.")]
        public float sameElementMultiplier = 1.3f;
        [Min(1f), Tooltip("Essence from the very same kind of creature goes this much further. Stacks with the element bonus.")]
        public float sameSpeciesMultiplier = 2f;
        [Min(0f), Tooltip("Extra work speed per rank above 1.")]
        public float workBonusPerRank = 0.2f;
        [Min(0f), Tooltip("Stamina and stress build this much slower per rank above 1.")]
        public float enduranceBonusPerRank = 0.1f;

        [Header("Foraging at home")]
        [Min(0f), Tooltip("Hours the trainer spends scrounging around the base.")]
        public float forageHours = 2f;
        [Tooltip("Food that can turn up. One is found per outing.")]
        public Care.FoodItemDefinition[] forageFoods = new Care.FoodItemDefinition[0];
        [Tooltip("Seeds and odds and ends that can turn up alongside it.")]
        public ItemDefinition[] forageItems = new ItemDefinition[0];
        [Range(0f, 1f)] public float forageItemChance = 0.5f;

        [Header("Gathering out in the world (trees, boulders, scrap piles, berry bushes)")]
        [Tooltip("What a tree gives to a creature with Lumbering.")]
        public ItemDefinition treeYield;
        [Tooltip("What a boulder gives to a creature with Mining.")]
        public ItemDefinition boulderYield;
        [Tooltip("What a berry bush gives to a creature with Foraging.")]
        public Care.FoodItemDefinition bushYield;
        [Min(0), Tooltip("A tree, boulder or bush gives this many plus the party's skill rank, up to one more (rank 1: 2-3, rank 3: 4-5).")]
        public int fieldYieldBase = 1;
        [Min(0), Tooltip("A scrap pile holds this many more finds than the most a chest on its map can, plus one per rank of Scavenging.")]
        public int scrapExtraFinds = 1;
        [Range(0f, 1f), Tooltip("How far a scrap pile evens out the odds towards the rarer finds of its map's chest loot (0 = same odds as a chest, 1 = all equally likely).")]
        public float scrapRareBias = 0.5f;

        [Header("Capturing (GDD §7)")]
        [Range(0f, 1f), Tooltip("Attemptable at or below this share of the target's HP.")]
        public float captureHpThreshold = 0.35f;
        [Range(0f, 1f), Tooltip("Chance against a target right on the threshold, with a plain ball.")]
        public float captureBaseChance = 0.1f;
        [Range(0f, 1f), Tooltip("Extra chance as the target nears collapse. Kept well short of certain so a better ball has something to buy.")]
        public float captureWeakenedBonus = 0.45f;
        [Range(0f, 1f), Tooltip("A target below this share of its Stamina is flagging, and can be caught unhurt.")]
        public float captureStaminaThreshold = 0.35f;
        [Range(0f, 1f), Tooltip("How far exhaustion goes towards a capture next to a beating. Below 1, hurting it still works better.")]
        public float captureTiredWeight = 0.7f;
    }

    /// <summary>The materials one upgrade step costs. A class so a list of them shows in the Inspector.</summary>
    [System.Serializable]
    public class UpgradeCost
    {
        public ItemAmount[] cost = new ItemAmount[0];
    }
}
