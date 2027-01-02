using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;

namespace GekosBetterProgression;

//Written like this in the config
[JsonConverter(typeof(JsonStringEnumConverter<ScoreRounding>))]
public enum ScoreRounding { down, nearest, up }

[JsonConverter(typeof(JsonStringEnumConverter<ModifierRule>))]
public enum ModifierRule { automatic, always, never }

[JsonConverter(typeof(JsonStringEnumConverter<SeasonVersion>))]
public enum SeasonVersion { mostRecent, best, worst, letMeChoose }

[JsonConverter(typeof(JsonStringEnumConverter<FirRule>))]
public enum FirRule { required, notRequired, leaveAsIs }

//The steps that change what traders sell or what's on the flea market can't be any later, both are only set up once
[JsonConverter(typeof(JsonStringEnumConverter<TradeMoment>))]
public enum TradeMoment { normal, beforeTradersOpen }

[JsonConverter(typeof(JsonStringEnumConverter<LoadMoment>))]
public enum LoadMoment { normal, beforeTradersOpen, afterOtherMods }

[JsonConverter(typeof(JsonStringEnumConverter<SvmRule>))]
public enum SvmRule { svm, thisMod }

[JsonConverter(typeof(JsonStringEnumConverter<BetterFleaRule>))]
public enum BetterFleaRule { betterFlea, thisMod }

[JsonConverter(typeof(JsonStringEnumConverter<SprintSpeedRule>))]
public enum SprintSpeedRule { skillsExtended, thisMod, both }

public record GekoConfig
{
    public bool disableVibeCodedFeatures { get; set; }
    public int configVersion { get; set; }
    public List<string> presets { get; set; } = [];

    [Ids(IdKind.Container, Values = IdKind.Container)]
    public Dictionary<string, List<string>> containerVariants { get; set; } = new();
    public required SecureContainerProgression secureContainerProgression { get; set; }
    public required FleaMarketChanges fleaMarketChanges { get; set; }
    public required HideoutBuildsChanges hideoutBuildsChanges { get; set; }
    public required StashProgression stashProgression { get; set; }
    public required SkillChanges skillChanges { get; set; }
    public SeasonModifiers seasonModifiers { get; set; } = new();
    public SeasonalEvents seasonalEvents { get; set; } = new();
    public required RefChanges refChanges { get; set; }
    public required BitcoinChanges bitcoinChanges { get; set; }
    public required OverrideInitialStanding overrideInitialStanding { get; set; }
    public required Misc misc { get; set; }
    public OtherMods otherMods { get; set; } = new();
    public required AlgorithmicalRebalancing algorithmicalRebalancing { get; set; }
    public LoadOrder loadOrder { get; set; } = new();
    public required Dev dev { get; set; }

    /// <summary>
    /// Everything that disableVibeCodedFeatures turns off, apart from FleaLevelChanges which is skipped when loading.
    /// New features of this kind have to be added here. Bugfixes, support for new SPT versions and the ways to configure the mod (user file, presets, web UI) don't belong in it
    /// </summary>
    public void TurnOffVibeCodedFeatures()
    {
        fleaMarketChanges.barterOnly.enable = false;
        skillChanges.skillPointsSystem.limitToPlayerLevel = false;
        skillChanges.skillPointsSystem.showPointsOnTab = false;
        skillChanges.athletics.enable = false;
        skillChanges.skillPointSources.enable = false;
        skillChanges.improvements.enable = false;
        skillChanges.showEliteEffects = false;
        refChanges.dogtagPriceMultiplier = 1;
        misc.disableScavRaids = false;
        misc.arenaCrates.banUnlockRecipes = false;
        misc.arenaCrates.instantUnlock = false;
        stashProgression.removeStartingItems = [];
        seasonModifiers.enable = false;
        seasonalEvents.enable = false;
    }

    // ===================== SECURE CONTAINER =====================

    public record SecureContainerProgression
    {
        public bool enable { get; set; }
        [Ids(IdKind.SecureContainer)]
        public required string starterContainer { get; set; }
        public bool changeSizes { get; set; } = true;
        [Ids(IdKind.SecureContainer), GridSize]
        public required Dictionary<string, int[][]> sizeChanges { get; set; }
    }

    // ===================== FLEA =====================

    public record FleaMarketChanges
    {
        public bool changeUnlockLevel { get; set; } = true;
        public int unlockLevel { get; set; } = 15;
        public bool categoriesUnlockLater { get; set; } = true;
        public bool disableFleaMarket { get; set; }
        public bool stillAllowKeys { get; set; }
        [Ids(IdKind.Item)]
        public required List<string> fleaWhitelist { get; set; }
        public BarterOnlyFlea barterOnly { get; set; } = new();
    }

    public record BarterOnlyFlea
    {
        public bool enable { get; set; }
        public double cashOfferPercent { get; set; } = 0;
        public bool hideUnmatchedOffers { get; set; } = false;
        public int minimumVariety { get; set; } = 15;
        public bool showTraderOffers { get; set; } = true;
        public bool disablePlayerSales { get; set; } = true;
        public bool onlyPristineItems { get; set; } = false;
        public double priceMultiplier { get; set; } = 1;
        public double priceVariancePercent { get; set; } = 50;
        public int[] requestedItemCount { get; set; } = [1, 2];
        public int[] offersPerItem { get; set; } = [7, 30];
        public int[] itemsPerOffer { get; set; } = [1, 5];
        [Ids(IdKind.ItemCategory)]
        public List<string> offeredCategories { get; set; } = [];
        [Ids(IdKind.ItemCategory)]
        public List<string> requestedCategories { get; set; } = [];
        [Ids(IdKind.Item)]
        public Dictionary<string, double> requestedItemPrices { get; set; } = [];
    }

    // ===================== HIDEOUT =====================

    public record HideoutBuildsChanges
    {
        public bool enable { get; set; }
        public int threshold { get; set; }
        public double factor { get; set; }
        public bool roundDown { get; set; }
    }

    // ===================== STASH =====================

    public record StashProgression
    {
        public bool enable { get; set; }
        public int startingStashLevel { get; set; }
        public bool changeStashSizes { get; set; } = true;
        [FixedList("Level")]
        public required List<int> stashSizes { get; set; }
        public double stashUpgradeCostFactor { get; set; }
        public int stashUpgradeLoyaltyDelta { get; set; }
        [Ids(IdKind.ItemOrCategory), StartingItems]
        public List<string> removeStartingItems { get; set; } = [];
    }

    // ===================== SKILLS =====================

    public record SkillChanges
    {
        public bool enable { get; set; }

        public bool showEliteEffects { get; set; } = true;

        public bool changeFatigue { get; set; } = true;
        public double skillFreshEffectiveness { get; set; }
        public int skillFreshPoints { get; set; }
        public int skillPointsBeforeFatigue { get; set; }
        public double skillMinEffectiveness { get; set; }

        public required CustomMultipliers customMultipliers { get; set; }
        [Featured("sections.rest")]
        public required SkillPointsSystem skillPointsSystem { get; set; }
        public SkillPointSources skillPointSources { get; set; } = new();
        public required Athletics athletics { get; set; }
        public Improvements improvements { get; set; } = new();

        public record CustomMultipliers
        {
            public double globalXPMultiplier { get; set; }
            [Ids(IdKind.Skill)]
            public required Dictionary<string, double> skillXPMultipliers { get; set; }
            [Ids(IdKind.SkillBuff)]
            public required Dictionary<string, double> skillBuffMultipliers { get; set; }
        }

        public record SkillPointsSystem
        {
            public bool enable { get; set; }
            public double skillPointsPerLevel { get; set; }
            public bool automaticallyRefundOverflows { get; set; }
            public bool enableDeallocation { get; set; }
            public bool limitToPlayerLevel { get; set; }
            public double playerLevelSkillCapMultiplier { get; set; } = 1;
            public bool showPointsOnTab { get; set; } = true;
        }

        public record SkillPointSources
        {
            public bool enable { get; set; }
            public int pointsPerCoin { get; set; } = 1;
            public int pointsPerGoldenCoin { get; set; } = 5;
            public double goldenCoinChance { get; set; } = 10;
            public bool allowInSecureContainers { get; set; } = true;
            public Quests bossQuests { get; set; } = new();
            public Quests storyChapters { get; set; } = new();
            public Tasks weeklyTasks { get; set; } = new();
            public Tasks dailyTasks { get; set; } = new();
            public RefOffer refOffer { get; set; } = new();
            public Bosses bosses { get; set; } = new();
            public Loot loot { get; set; } = new();
            public Achievements achievements { get; set; } = new();

            public record Quests
            {
                public bool enable { get; set; }
                [Ids(IdKind.Quest)]
                public Dictionary<string, int> coins { get; set; } = [];
                [Ids(IdKind.Quest)]
                public Dictionary<string, int> goldenCoins { get; set; } = [];
            }

            public record Tasks
            {
                public bool enable { get; set; }
                public double chance { get; set; }
                public int[] coins { get; set; } = [1, 1];
                public double goldenChance { get; set; }
                public int[] goldenCoins { get; set; } = [1, 1];
            }

            public record RefOffer
            {
                public bool enable { get; set; }
                public int price { get; set; } = 50;
                public int perRestock { get; set; } = 1;
                public int loyaltyLevel { get; set; } = 1;
                public int goldenPrice { get; set; } = 250;
                public int goldenPerRestock { get; set; }
                public int goldenLoyaltyLevel { get; set; } = 1;
            }

            public record Bosses
            {
                public bool enable { get; set; }
                public double chance { get; set; }
                [Ids(IdKind.Boss)]
                public List<string> exceptions { get; set; } = [];
            }

            public record Loot
            {
                public bool enable { get; set; }
                public double containerChance { get; set; }
                public double looseLootChance { get; set; }
                public double airdropChance { get; set; }
            }

            public record Achievements
            {
                public bool enable { get; set; }
                public int common { get; set; }
                public int rare { get; set; }
                public int legendary { get; set; }
            }
        }

        public record Athletics
        {
            public bool enable { get; set; }
            public double inertiaReductionPerLevel { get; set; }
            public bool eliteRemovesInertia { get; set; }
            public bool affectsPlayerScav { get; set; }
            public required XpSources xp { get; set; }

            public record XpSources
            {
                public double perMeterFromSpawn { get; set; }
                public double perMeterInCombat { get; set; }
                public double perVault { get; set; }
                public double combatSecondsAfterScavShots { get; set; }
                public double combatSecondsAfterPmcShots { get; set; }
                public bool logAfterRaid { get; set; }
            }
        }
    }

    // ===================== SKILL IMPROVEMENTS =====================

    //Sent to the client as they are
    public record Improvements
    {
        public bool enable { get; set; }
        public SearchAndAttention searchAndAttention { get; set; } = new();
        public Perception perception { get; set; } = new();
        public Vitality vitality { get; set; } = new();
        public Surgery surgery { get; set; } = new();
        public Throwables throwables { get; set; } = new();
        public TroubleshootingSkill troubleshootingSkill { get; set; } = new();

        public record SearchAndAttention
        {
            public bool separateRoles { get; set; } = true;
            public double instantItemChancePerLevel { get; set; } = 0.5;
            public bool searchAffectsContainers { get; set; } = true;
        }

        public record Perception
        {
            public bool enable { get; set; } = true;
            public double hearingRangePerLevel { get; set; } = 0.2;
            public double quieterOwnStepsPerLevel { get; set; } = 1;
        }

        public record Vitality
        {
            public bool enable { get; set; } = true;
            public double healingMultiplier { get; set; } = 2;
            public bool useHideoutBonuses { get; set; } = true;
            public bool focusOnHurtParts { get; set; } = true;
        }

        public record Surgery
        {
            public bool enable { get; set; } = true;
            public double limbHealthPercent { get; set; } = 50;
            public bool canMove { get; set; }
        }

        public record Throwables
        {
            public bool enable { get; set; } = true;
            public double throwSpeedPerLevel { get; set; } = 1;
            public bool throwStrengthWorks { get; set; } = true;
            public bool quickThrow { get; set; } = true;
            public double quickThrowMaxSeconds { get; set; } = 0.2;
        }

        public record TroubleshootingSkill
        {
            public bool enable { get; set; } = true;
            public double fewerMalfunctionsPerLevel { get; set; } = 1;
            public bool elitePrevention { get; set; } = true;
            public double minutesBetweenPreventions { get; set; } = 5;
            public double secondsWithoutMalfunctions { get; set; } = 10;
            public bool noHeatMeanwhile { get; set; } = true;
            public bool showNotification { get; set; } = true;
        }
    }

    // ===================== SEASON MODIFIERS =====================

    public record SeasonModifiers
    {
        public bool enable { get; set; }
        public int freePoints { get; set; }
        public SeasonVersion sameModifierInSeveralSeasons { get; set; }
        public Buying buying { get; set; } = new();
        public bool limitPointsToSkillCaps { get; set; } = true;
        [Ids(IdKind.Modifier)]
        public Dictionary<string, ModifierRule> pickAtCreation { get; set; } = [];
        [Ids(IdKind.Modifier)]
        public Dictionary<string, ModifierRule> buyLater { get; set; } = [];
        public OwnModifiers ownModifiers { get; set; } = new();

        public record Buying
        {
            public bool enable { get; set; } = true;
            public double costMultiplier { get; set; } = 3;
            public bool allowDrawbacks { get; set; } = true;
            public double drawbackMultiplier { get; set; } = 2;
            public bool allowUndoing { get; set; }
            [Ids(IdKind.Modifier)]
            public Dictionary<string, double> individualMultipliers { get; set; } = [];
        }

        public record OwnModifiers
        {
            public HeadStart headStart { get; set; } = new();
            public QuickLearner quickLearner { get; set; } = new();
            public SlowLearner slowLearner { get; set; } = new();
            public UnderTheCounter underTheCounter { get; set; } = new();
            public LateBloomer lateBloomer { get; set; } = new();
            public MasterOfNone masterOfNone { get; set; } = new();
            public Haggler haggler { get; set; } = new();
            public CashIsTrash cashIsTrash { get; set; } = new();
        }

        public record OwnModifier
        {
            public bool enable { get; set; } = true;
            public int modifierPoints { get; set; }
        }

        public record HeadStart : OwnModifier
        {
            public int extraSkillPoints { get; set; } = 15;
        }

        public record QuickLearner : OwnModifier
        {
            public int levelsPerExtraPoint { get; set; } = 2;
        }

        public record SlowLearner : OwnModifier
        {
            public int levelsPerLostPoint { get; set; } = 2;
        }

        public record UnderTheCounter : OwnModifier
        {
            public int loyaltyLevelsLater { get; set; } = 1;
        }

        public record LateBloomer : OwnModifier
        {
            public int firstLevelWithPoints { get; set; } = 15;
            public int levelsPerExtraPoint { get; set; } = 2;
        }

        public record MasterOfNone : OwnModifier;

        public record Haggler : OwnModifier
        {
            public int loyaltyLevelsEarlier { get; set; } = 1;
        }

        public record CashIsTrash : OwnModifier;
    }

    // ===================== SEASONAL EVENTS =====================

    public record SeasonalEvents
    {
        public bool enable { get; set; }
        public bool evenWithFika { get; set; }
        public int maxPerCharacter { get; set; } = 1;
        public bool pickSeason { get; set; } = true;
        [Ids(IdKind.Mod)]
        public List<string> seasonModsToIgnore { get; set; } = [];
        public bool ignoreCalendar { get; set; } = true;
    }

    // ===================== REF =====================

    public record RefChanges
    {
        public bool enable { get; set; }
        public bool refBuysInGPCoins { get; set; }
        public bool refOnlyBuysDogtags { get; set; }
        public bool refAlsoBuysLegaMedals { get; set; }
        public double dogtagPriceMultiplier { get; set; } = 1;
        public required RefStandingOnKill refStandingOnKill { get; set; }

        public record RefStandingOnKill
        {
            public bool enable { get; set; }
            public required List<KillRange> repByKillLevel { get; set; }

            public record KillRange
            {
                public required int[] levelRange { get; set; }
                public double rep { get; set; }
            }
        }
    }

    // ===================== SICC =====================

    public record SICCBuffs
    {
        public bool enable { get; set; }
        public bool canHoldWhatDocsCan { get; set; }
        [Ids(IdKind.ItemOrCategory)]
        public required List<string> additionalWhitelistedItems { get; set; }
    }

    // ===================== BITCOIN =====================

    public record BitcoinChanges
    {
        public bool enable { get; set; }
        public bool cannotBuyGPU { get; set; }
        public bool overrideValue { get; set; }
        public int value { get; set; }
        public bool changeProduction { get; set; } = true;
        public double btcFarmSpeedMult { get; set; }
        public double gpuBoostRate { get; set; }
        public int btcCapacity { get; set; }
    }

    // ===================== INITIAL STANDING =====================

    public record OverrideInitialStanding
    {
        public bool enable { get; set; }
        public bool changeDefault { get; set; } = true;
        public double defaultOverride { get; set; }
        [Ids(IdKind.Trader)]
        public required Dictionary<string, double> individualOverrides { get; set; }
    }

    // ===================== MISC =====================

    public record Misc
    {
        public bool disableScavRaids { get; set; }

        public FoundInRaid foundInRaid { get; set; } = new();

        public CraftMultipliers craftMultipliers { get; set; } = new();

        public bool enableExtraQuestRewards { get; set; }
        public bool addCustomTrades { get; set; }

        public ArenaCrates arenaCrates { get; set; } = new();
        public required SICCBuffs siccBuffs { get; set; }
        public required ContainerSizeChanges containerSizeChanges { get; set; }
        [Ids(IdKind.Item)]
        public required Dictionary<string, int> priceChanges { get; set; }

        public record FoundInRaid
        {
            public FirRule quests { get; set; } = FirRule.notRequired;
            public FirRule storyChapters { get; set; } = FirRule.notRequired;
            public FirRule dailyAndWeeklyTasks { get; set; } = FirRule.notRequired;
            public FirRule hideout { get; set; } = FirRule.notRequired;
            public FirRule flea { get; set; } = FirRule.notRequired;
        }

        public record CraftMultipliers
        {
            public bool enable { get; set; }
            public double amount { get; set; } = 1;
            public double time { get; set; } = 1;
            public bool ignoreModdedCrafts { get; set; } = true;
            [Ids(IdKind.Item)]
            public List<string> exceptions { get; set; } = [];
        }

        public record ArenaCrates
        {
            public bool banUnlockRecipes { get; set; }
            public bool instantUnlock { get; set; }
        }

        public record ContainerSizeChanges
        {
            public bool enable { get; set; }

            [Ids(IdKind.Container), GridSize]
            public required Dictionary<string, int[]> changes { get; set; }
        }
    }

    // ===================== OTHER MODS =====================

    public record OtherMods
    {
        public Svm svm { get; set; } = new();
        public BetterFlea betterFlea { get; set; } = new();
        public SkillsExtended skillsExtended { get; set; } = new();
        public ClassicMovement classicMovement { get; set; } = new();

        public record Svm
        {
            public SvmRule whoWins { get; set; }
        }

        public record BetterFlea
        {
            public BetterFleaRule whoHandlesBarters { get; set; }
            public BetterFleaRule whoDecidesPlayerSales { get; set; } = BetterFleaRule.thisMod;
        }

        public record SkillsExtended
        {
            public bool countSkillPoints { get; set; } = true;
            public SprintSpeedRule whoseSprintSpeed { get; set; }
        }

        public record ClassicMovement
        {
            public ModifierRule athleticsChangesInertia { get; set; }
        }
    }

    // ===================== LOAD ORDER =====================

    public record LoadOrder
    {
        public TradeMoment traders { get; set; }
        public TradeMoment fleaMarket { get; set; }
        public LoadMoment hideout { get; set; }
        public LoadMoment quests { get; set; }
        public LoadMoment skills { get; set; }
        public bool catchLateAdditions { get; set; } = true;
    }

    // ===================== ALGORITHMIC REBALANCING =====================

    public record AlgorithmicalRebalancing
    {
        public bool enable { get; set; }
        public ScoreRounding scoreRounding { get; set; }
        public bool clampToMaxLevel { get; set; }
        public bool forceClampingOfQuestlockedItems { get; set; }

        public double barterDelta { get; set; }
        public double questLockDelta { get; set; }

        [Ids(IdKind.Trader)]
        public required List<string> excludeTraders { get; set; }
        [Ids(IdKind.Trader)]
        public required Dictionary<string, double> deltaByTrader { get; set; }

        public required AmmoRules ammoRules { get; set; }
        public required WeaponRules weaponRules { get; set; }
        public required ExplicitLoyaltyDelta explicitLoyaltyDelta { get; set; }
        public required ExplicitLoyaltyOverride explicitLoyaltyOverride { get; set; }

        public record AmmoRules
        {
            public bool enable { get; set; }
            public double globalDelta { get; set; }
            public double defaultBaseLoyaltyByPen { get; set; }

            public required List<AmmoPenRule> ammoBaseLoyaltyByPen { get; set; }
            public required List<CaliberRule> caliberRules { get; set; }
            public required List<DamageRule> damageRules { get; set; }

            [Ids(IdKind.Caliber)]
            public required List<string> ignoreCalibers { get; set; }
            public required AmmoCraftSettings craftSettings { get; set; }

            public record AmmoPenRule
            {
                public required int[] penInterval { get; set; }
                public double baseLoyalty { get; set; }
            }

            [ListKey("caliber")]
            public record CaliberRule
            {
                [Ids(IdKind.Caliber)]
                public required string caliber { get; set; }
                public double loyaltyDelta { get; set; }
            }

            public record DamageRule
            {
                public required int[] damageInterval { get; set; }
                public double loyaltyDelta { get; set; }
            }

            public record AmmoCraftSettings
            {
                public bool enable { get; set; }
                public required List<LoyaltyRange> loyaltyToLevelRanges { get; set; }

                public record LoyaltyRange
                {
                    public required double[] range { get; set; }
                    public int level { get; set; }
                }
            }
        }

        public record WeaponRules
        {
            public bool enable { get; set; }
            public double globalDelta { get; set; }
            public bool attachmentsFollowDefaultBuild { get; set; }
            public double advancedAttachmentsDelta { get; set; }
            [Ids(IdKind.Caliber)]
            public List<string> ignoreCalibers { get; set; } = [];

            public double defaultBaseLoyalty { get; set; }
            public required List<WeaponCaliberBase> weaponBaseLoyaltyByCaliber { get; set; }

            public required List<FireModeRule> fireModeRules { get; set; }
            public required List<FireRateRule> fireRateRules { get; set; }
            public List<WeaponClassRule> weaponClassRules { get; set; } = [];

            public required UpshiftRules upshiftRules { get; set; }
            public MagazineRules magazineRules { get; set; } = new();

            public record MagazineRules
            {
                public bool enable { get; set; }
                    public double capacityTolerance { get; set; } = 0.1;
                public double capacityStepDelta { get; set; } = 1;
                public MagazineUpshiftRules upshiftRules { get; set; } = new();

                public record MagazineUpshiftRules
                {
                    public bool enable { get; set; }
                    public int shiftAmount { get; set; } = 1;
                    // Key = stat name, value = smallest difference that counts
                    [Ids(IdKind.MagazineStat)]
                    public Dictionary<string, double> comparedStats { get; set; } = new()
                    {
                        ["LoadUnloadModifier"] = 5,
                        ["CheckTimeModifier"] = 10,
                        ["Ergonomics"] = 1,
                        ["MalfunctionChance"] = 0.015,
                        ["Weight"] = 0.5
                    };
                }
            }

            [ListKey("caliber")]
            public record WeaponCaliberBase
            {
                [Ids(IdKind.Caliber)]
                public required string caliber { get; set; }
                public double baseLoyalty { get; set; }
            }

            [ListKey("mode")]
            public record FireModeRule
            {
                [Ids(IdKind.FireMode)]
                public required string mode { get; set; }
                public double delta { get; set; }
            }

            [ListKey("weaponClass")]
            public record WeaponClassRule
            {
                [Ids(IdKind.WeaponClass)]
                public required string weaponClass { get; set; }
                public double delta { get; set; }
            }

            public record FireRateRule
            {
                public required int[] rateInterval { get; set; }
                public double delta { get; set; }
            }

            public record UpshiftRules
            {
                public bool enable { get; set; }
                public int shiftAmount { get; set; }
                public bool shiftDownInstead { get; set; }

                public bool devideNicheByFiremode { get; set; }
                public bool devideNicheByCaliber { get; set; }
                public bool devideNicheByBarterType { get; set; }
                public bool devideNicheByQuestLock { get; set; }

                [Ids(IdKind.Weapon)]
                public required Dictionary<string, int> powerLevels { get; set; }
            }
        }

        public record ExplicitLoyaltyDelta
        {
            [Ids(IdKind.Offer)]
            public required Dictionary<string, double> trades { get; set; }
            [Ids(IdKind.Item)]
            public required Dictionary<string, double> items { get; set; }
        }

        public record ExplicitLoyaltyOverride
        {
            [Ids(IdKind.Offer)]
            public required Dictionary<string, int> trades { get; set; }
            [Ids(IdKind.Item)]
            public required Dictionary<string, int> items { get; set; }
        }
    }

    // ===================== DEV =====================

    public record Dev
    {
        public bool muteProgressOnServerLoad { get; set; }
        public bool showFullError { get; set; }
        public bool logBartersAndQuestLocks { get; set; }
        public bool logAmmoLevels { get; set; }
        public bool logWeaponLevels { get; set; }
        public bool logMagazineLevels { get; set; }
    }
}
