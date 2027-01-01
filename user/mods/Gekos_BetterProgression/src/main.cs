using SPTarkov.Server.Core.Services.Ragfair;
using SPTarkov.Server.Web;
using GekosBetterProgression.Web;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Helpers;
using System.Reflection;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;
using GekosBetterProgression.Changes;
using GekosBetterProgression.AlgoRebalance;

namespace GekosBetterProgression;

/// <summary>
/// This is the replacement for the former package.json data. This is required for all mods.
///
/// This is where we define all the metadata associated with this mod.
/// You don't have to do anything with it, other than fill it out.
/// All properties must be implemented, properties you don't use may be left null.
/// It is read by the mod loader when this mod is loaded.
/// </summary>
public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    /// <summary>
    /// Any string can be used for a modId, but it should ideally be unique and not easily duplicated
    /// a 'bad' ID would be: "mymod", "mod1", "questmod"
    /// It is recommended (but not mandatory) to use the reverse domain name notation,
    /// see: https://docs.oracle.com/javase/tutorial/java/package/namingpkgs.html
    /// </summary>
    public string ModGuid { get; init; } = "com.geko.gekosbetterprogression";

    /// <summary>
    /// The name of your mod
    /// </summary>
    public string Name { get; init; } = "Geko's Better Progression";

    /// <summary>
    /// Who created the mod (you!)
    /// </summary>
    public string Author { get; init; } = "DrunkGeko";

    /// <summary>
    /// A list of people who helped you create the mod
    /// </summary>
    public List<string>? Contributors { get; init; } = ["marbL-"];

    /// <summary>
    ///  The version of the mod, follows SEMVER rules (https://semver.org/)
    /// </summary>
    public SemanticVersioning.Version Version { get; init; } = new("3.4.1");

    /// <summary>
    /// What version of SPT is your mod made for, follows SEMVER rules (https://semver.org/)
    /// </summary>
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    /// <summary>
    /// ModIds that you know cause problems with your mod
    /// </summary>
    public List<string>? Incompatibilities { get; init; }

    /// <summary>
    /// ModIds your mod REQUIRES to function
    /// </summary>
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    /// <summary>
    /// Where to find your mod online
    /// </summary>
    public string? Url { get; init; } = "https://forge.sp-tarkov.com/mod/2088/gekos-better-progression";

    /// <summary>
    /// Does your mod ship a server prepatcher?
    /// </summary>
    public bool HasPrepatcher { get; init; } = false;

    /// <summary>
    /// What Licence does your mod use
    /// </summary>
    public string License { get; init; } = "MIT";

    //The settings page, linked on the front page of the server's website
    public string? WWWRootUrl { get; init; }
    public string? HomePage { get; init; } = SettingsUi.PAGE;
    public string? HomePageDescription { get; init; } = "Change the settings of the mod and preview what they do to the traders.";
}

// The database is fully loaded by Preload, we only need this to run before PostDBLoader.
[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class PreSPTLoader(
        ISptLogger<PreSPTLoader> logger,
        ItemHelper itemHelper,
        PresetHelper presetHelper,
        ProfileHelper profileHelper,
        HashUtil hashUtil,
        ModHelper modHelper,
        SettingsService settings,
        Events.EventService events,
        Context context
    ) // We inject a logger for use inside our class, it must have the class inside the diamond <> brackets
    : IOnLoad // Implement the IOnLoad interface so that this mod can do something on server load
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {

        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());

        var advancedConfig = modHelper.GetJsonDataFromFile<AdvancedConfig>(pathToMod, "advancedConfig.json5");

        var logWrapper = new LoggerWrapper<PreSPTLoader>(logger);
        var loader = new ConfigLoader(pathToMod, JsonUtil.JsonSerializerOptionsNoIndent!, logWrapper);
        var config = loader.Load();
        settings.Started(pathToMod, loader.Loaded!);

        context.PreInitialize(itemHelper, presetHelper, profileHelper, hashUtil, config, advancedConfig, logWrapper);
        Events.EventPatches.Events = events;
        new Events.CalendarPatch().Enable();

        return Task.CompletedTask;
    }
}

// We want to load after PostDBModLoader is complete, so we set our type priority to that, plus 1.
[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 100)] //Load a fair bit after traders are registered, so that we can safely modify their assortments
public class PostDBLoader(
    Context context,
    ISptLogger<PostDBLoader> logger,
        TemplateTable templateTable,
        TradersTable tradersTable,
        HideoutTable hideoutTable,
        GlobalTable globalTable,
        LocaleTable localeTable,
        QuestConfig questConfig,
        RagfairConfig ragfairConfig,
        RagfairPriceService ragfairPriceService,
        RandomUtil randomUtil,
        LocaleService localeService,
        TraderPreviewService traderPreview,
        BaseGame baseGame
)
    : IOnLoad // Implement the `IOnLoad` interface so that this mod can do something
{

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized)
        {
            throw new Exception("Context was not initialized!");
        }

        var logWrapper = new LoggerWrapper<PostDBLoader>(logger);

        var tables = new DatabaseTables(templateTable, tradersTable, hideoutTable, globalTable, localeTable);

        context.PostInitialize(tables, questConfig, logWrapper, localeService);

        //Has to see the traders before anything is changed
        traderPreview.Capture(context);
        baseGame.Capture(context);

        ApplyPostDBChanges(context);

        logger.Success("Geko's Better Progression finished loading!");

        return Task.CompletedTask;

    }

    private void ApplyPostDBChanges(Context context)
    {
        var cfg = context.config;
        var log = cfg.dev.muteProgressOnServerLoad
            ? null
            : context.logger;

        SafelyRunIf(cfg.algorithmicalRebalancing.enable, () => AlgoRebalance.Core.AlgorithmicallyRebalance(context), log,
            "Running algorithmical rebalancing...",
            "Failed to run algorithmical rebalancing!");

        // SafelyRunIf(true, () => ChangeStackSizes(context), log,
        //     "Changing stack sizes...",
        //     "Failed to apply changes to stack sizes!");

        SafelyRunIf(cfg.secureContainerProgression.enable, () => SecureContainerChanges.Apply(context), log,
            "Applying secure container changes...",
            "Failed to apply secure container changes!");

        SafelyRunIf(cfg.stashProgression.enable, () => StashChanges.Apply(context), log,
            "Applying stash progression changes...",
            "Failed to apply stash progression changes!");

        SafelyRunIf(cfg.stashProgression.enable && cfg.stashProgression.removeStartingItems.Count > 0, () => StartingItemChanges.Apply(context), log,
            "Removing starting items...",
            "Failed to remove starting items!");

        SafelyRunIf(!cfg.disableVibeCodedFeatures, () => FleaLevelChanges.Apply(context), log,
            "Changing flea market unlock levels...",
            "Failed to change flea market unlock levels!");

        SafelyRunIf(cfg.fleaMarketChanges.barterOnly.enable, () => BarterFlea.Apply(context, ragfairConfig, ragfairPriceService, randomUtil), log,
            "Making the flea market barter only...",
            "Failed to make the flea market barter only!");

        //Has to come before the flea market is disabled, for the same reason as the barter only one
        SafelyRunIf(cfg.seasonModifiers.enable && !cfg.fleaMarketChanges.barterOnly.enable, () => { BarterFlea.Prepare(context, ragfairConfig, ragfairPriceService, randomUtil); return true; }, null,
            "", "Failed to work out what barters can ask for!");

        SafelyRunIf(cfg.fleaMarketChanges.disableFleaMarket, () => FleaChanges.Apply(context), log,
            "Disabling flea market...",
            "Failed to disable flea market!");

        //The server only honours the per item flea restrictions while this list is enabled
        if (cfg.fleaMarketChanges.disableFleaMarket && !ragfairConfig.Dynamic.Blacklist.EnableBsgList)
        {
            logger.Warning("The flea market can't be disabled because another mod turned off the BSG flea blacklist. If you use SVM, check the \"Disable BSG Flea market blacklist\" option in its Flea Market section");
        }

        SafelyRunIf(cfg.hideoutBuildsChanges.enable, () => BuildChanges.Apply(context), log,
            "Applying changes to hideout build costs...",
            "Failed to apply changes to hideout build costs!");

        SafelyRunIf(cfg.skillChanges.enable, () => SkillChanges.Apply(context), log,
            "Applying changes to skills...",
            "Failed to apply changes to skills!");

        SafelyRunIf(AthleticsChanges.IsEnabled(cfg), () => AthleticsChanges.Apply(context), log,
            "Splitting Athletics from Strength...",
            "Failed to split Athletics from Strength!");

        SafelyRunIf(true, () => CraftingChanges.Apply(context), log,
            "Applying changes to craft times and output counts...",
            "Failed to apply changes to craft times and output counts!");

        SafelyRunIf(cfg.misc.arenaCrates.instantUnlock, () => ArenaCrateChanges.ApplyInstantUnlock(context), log,
            "Letting Arena crates be opened without unlocking them...",
            "Failed to let Arena crates be opened without unlocking them!");

        SafelyRunIf(true, () => PriceChanges.Apply(context), log,
            "Applying changes to item prices...",
            "Failed to apply changes to item prices!");

        SafelyRunIf(cfg.misc.siccBuffs.enable, () => SICCCaseChanges.Apply(context), log,
            "Applying changes to SICC container...",
            "Failed to apply changes to SICC container!");

        SafelyRunIf(cfg.misc.removeFirFromQuests, () => FirChanges.RemoveFirFromQuests(context), log,
            "Removing FiR requirements from quests...",
            "Failed to remove FiR requirements from quests!");
            
        SafelyRunIf(cfg.misc.removeFirFromQuests, () => FirChanges.RemoveFirFromRepeatables(context), log,
            "Removing FiR requirements from repeatable quests...",
            "Failed to remove FiR requirements from repeatable quests!");

        SafelyRunIf(cfg.misc.removeFirFromHideout, () => FirChanges.RemoveFirFromHideout(context), log,
            "Removing FiR requirements from hideout builds...",
            "Failed to remove FiR requirements from hideout builds!");

        SafelyRunIf(cfg.misc.removeFirFromFlea, () => FirChanges.RemoveFirFromFlea(context), log,
            "Removing FiR requirements from flea market listings...",
            "Failed to remove FiR requirements from flea market listings!");

        SafelyRunIf(cfg.misc.addCustomTrades, () => AdditionalItemsChanges.Apply(context), log,
            "Adding custom items...",
            "Failed to add custom items!");

        SafelyRunIf(cfg.misc.addCustomTrades, () => AdditionalTradesChanges.Apply(context), log,
            "Adding custom trades...",
            "Failed to add custom trades!");

        SafelyRunIf(cfg.bitcoinChanges.enable, () => BitcoinChanges.Apply(context), log,
            "Applying changes to bitcoin farming...",
            "Failed to apply changes to bitcoin farming!");

        SafelyRunIf(cfg.overrideInitialStanding.enable, () => TraderStartRepChanges.Apply(context), log,
            "Setting initial trader standing...",
            "Failed to set initial trader standing!");

        SafelyRunIf(cfg.refChanges.enable, () => RefChanges.Apply(context), log,
            "Applying changes to Ref item purchasing...",
            "Failed to apply changes to Ref item purchasing!");

        SafelyRunIf(cfg.misc.enableExtraQuestRewards, () => AdditionalQuestRewardChanges.Apply(context), log,
            "Adding additional quest rewards...",
            "Failed to add additional quest rewards!");

        SafelyRunIf(cfg.misc.containerSizeChanges.enable, () => ContainerChanges.Apply(context), log,
            "Applying changes to container sizes...",
            "Failed to change sizes of containers!");
    }

    //ToDo: incorporate success logging into this, depending on success return value from called function
    private void SafelyRunIf(bool condition, Func<bool> action, ILoggerWrapper? log, string progressMessage, string failMessage)
    {
        if (!condition) return;

        try
        {
            log?.Info(progressMessage);

            if (action())
            {
                //log?.Success("Done!");
            }
        }
        catch (Exception ex)
        {
            logger.Error(failMessage);

            if (context.config.dev.showFullError)
            {
                logger.Error($"Error Details: {ex.Message}");
                logger.Error($"Stack Trace:\n{ex.StackTrace}");
            }
        }
    }
}