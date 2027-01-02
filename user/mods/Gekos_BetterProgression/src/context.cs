using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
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
/// What the rebalancing finds out. It depends on the traders being rebalanced, so every context has its own
/// </summary>
public class RebalanceCache
{
    //How the loyalty level of each offer was decided, for the settings page
    public readonly Dictionary<string, AlgoRebalance.ScoredOffer> scores = new();

    public Dictionary<string, List<string>>? defaultBuilds;
}

// Singleton: both loaders and the router callbacks have to share the same instance
[Injectable(InjectionType.Singleton)]
public class Context
{
    public readonly RebalanceCache cache = new();

    //All of these are set while the server loads. They can't be asked for here, the server needs this to create the ones that work with profiles
    public ItemHelper itemHelper = null!;
    public PresetHelper presetHelper = null!;
    public ProfileHelper profileHelper = null!;
    public QuestConfig questConfig = null!;
    public DatabaseTables tables = null!;
    public GekoConfig config = null!;
    public AdvancedConfig advancedConfig = null!;
    public ILoggerWrapper logger = null!;

    /// <summary>The crafts that the game comes with, everything else was added by mods</summary>
    public readonly HashSet<MongoId> baseCrafts = [];

    /// <summary>Null for the copy that the trader preview uses</summary>
    public Loading.SvmChanges? svm;

    private readonly HashSet<object> changed = new(ReferenceEqualityComparer.Instance);

    /// <summary>True only the first time, for steps that run again at the end and shouldn't change anything twice</summary>
    public bool IsFirstChange(object data) => changed.Add(data);

    public bool IsInitialized => config != null;
}
