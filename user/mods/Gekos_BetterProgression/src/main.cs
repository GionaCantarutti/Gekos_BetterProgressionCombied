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
    public SemanticVersioning.Version Version { get; init; } = new("3.5.0");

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
    public string? Url { get; init; } = "https://github.com/GionaCantarutti/Gekos_BetterProgressionCombied";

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
        LocaleService localeService,
        TraderPreviewService traderPreview,
        BaseGame baseGame,
        Loading.SvmChanges svm,
        Loading.ChangeSteps steps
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
        context.svm = svm;

        //Has to see the traders before anything is changed
        traderPreview.Capture(context);
        baseGame.Capture(context);

        steps.Run(LoadMoment.normal);

        logger.Success("Geko's Better Progression finished loading!");

        return Task.CompletedTask;

    }
}
