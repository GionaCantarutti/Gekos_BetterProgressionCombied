using System.Reflection;
using GekosBetterProgression.Web;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Web;

namespace GekosBetterProgression;

public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "com.geko.gekosbetterprogression";
    public string Name { get; init; } = "Geko's Better Progression";
    public string Author { get; init; } = "DrunkGeko";
    public List<string>? Contributors { get; init; } = ["marbL-"];
    public SemanticVersioning.Version Version { get; init; } = new("3.5.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/GionaCantarutti/Gekos_BetterProgressionCombied";
    public bool HasPrepatcher { get; init; } = false;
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
    ModHelper modHelper,
    ItemHelper itemHelper,
    PresetHelper presetHelper,
    ProfileHelper profileHelper,
    QuestConfig questConfig,
    SettingsService settings,
    Events.EventService events,
    Context context
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());

        context.itemHelper = itemHelper;
        context.presetHelper = presetHelper;
        context.profileHelper = profileHelper;
        context.questConfig = questConfig;
        context.logger = new LoggerWrapper<PreSPTLoader>(logger);
        context.advancedConfig = modHelper.GetJsonDataFromFile<AdvancedConfig>(pathToMod, "advancedConfig.json5");

        var loader = new ConfigLoader(pathToMod, JsonUtil.JsonSerializerOptionsNoIndent!, context.logger);
        context.config = loader.Load();
        settings.Started(pathToMod, loader.Loaded!);

        Events.EventPatches.Events = events;
        new Events.CalendarPatch().Enable();

        return Task.CompletedTask;
    }
}

[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 100)] //Load a fair bit after traders are registered, so that we can safely modify their assortments
public class PostDBLoader(
    Context context,
    ISptLogger<PostDBLoader> logger,
    TemplateTable templateTable,
    TradersTable tradersTable,
    HideoutTable hideoutTable,
    GlobalTable globalTable,
    LocaleTable localeTable,
    TraderPreviewService traderPreview,
    BaseGame baseGame,
    Loading.SvmChanges svm,
    Loading.ChangeSteps steps
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized) throw new Exception("Context was not initialized!");

        context.tables = new DatabaseTables(templateTable, tradersTable, hideoutTable, globalTable, localeTable);
        context.logger = new LoggerWrapper<PostDBLoader>(logger);
        context.svm = svm;

        //Has to see the traders before anything is changed
        traderPreview.Capture(context);
        baseGame.Capture(context);

        steps.Run(LoadMoment.normal);

        logger.Success("Geko's Better Progression finished loading!");

        return Task.CompletedTask;
    }
}
