using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Utils;
using SPTarkov.DI.Annotations;

namespace GekosBetterProgression;

/// <summary>
/// The database tables the mod works on. SPT injects each table separately, this groups them in one place.
/// </summary>
public record DatabaseTables(
    TemplateTable Templates,
    TradersTable Traders,
    HideoutTable Hideout,
    GlobalTable Globals,
    LocaleTable Locales
);

/// <summary>
/// Things that take long to look up while rebalancing. They depend on the traders being rebalanced, so every context has its own
/// </summary>
public class RebalanceCache
{
    //For each item the best known loyalty level it can be bought at, and the offer that proves it
    public readonly Dictionary<string, (int loyalty, string offer)> purchasability = new();

    //How the loyalty level of each offer was decided, for the settings page
    public readonly Dictionary<string, AlgoRebalance.ScoredOffer> scores = new();

    public Dictionary<string, List<string>>? defaultBuilds;

    public readonly Dictionary<string, List<Item>> attachments = new();
    public readonly HashSet<string> missingTemplateWarned = new();
}

// Singleton: both loaders and the router callbacks have to share the same instance
[Injectable(InjectionType.Singleton)]
public class Context
{
    
    public DatabaseTables tables;
    public ItemHelper itemHelper;
    public PresetHelper presetHelper;
    public ProfileHelper profileHelper;
    public QuestConfig questConfig;
    public HashUtil hashUtil;
    public GekoConfig config;
    public AdvancedConfig advancedConfig;
    public ILoggerWrapper logger;
    public LocaleService localeService;
    public readonly RebalanceCache cache = new();

    /// <summary>The crafts that the game comes with, everything else was added by mods</summary>
    public readonly HashSet<MongoId> baseCrafts = [];

    /// <summary>Null for the copy that the trader preview uses</summary>
    public Loading.SvmChanges? svm;

    private readonly HashSet<object> changed = new(ReferenceEqualityComparer.Instance);

    /// <summary>True only the first time, for steps that run again at the end and shouldn't change anything twice</summary>
    public bool IsFirstChange(object data) => changed.Add(data);

    public bool IsInitialized => config != null;

    public void PreInitialize(
        ItemHelper _itemHelper,
        PresetHelper _presetHelper,
        ProfileHelper _profileHelper,
        HashUtil _hashUtil,
        GekoConfig _config,
        AdvancedConfig _advancedConfig,
        ILoggerWrapper _logger
    )
    {
        this.itemHelper = _itemHelper;
        this.presetHelper = _presetHelper;
        this.profileHelper = _profileHelper;
        this.hashUtil = _hashUtil;
        this.config = _config;
        this.advancedConfig = _advancedConfig;
        this.logger = _logger;
    }

    public void PostInitialize(
        DatabaseTables _tables,
        QuestConfig _questConfig,
        ILoggerWrapper _logger,
        LocaleService _localeService
    )
    {
        this.tables = _tables;
        this.questConfig = _questConfig;
        this.logger = _logger;
        this.localeService = _localeService;
    }

}