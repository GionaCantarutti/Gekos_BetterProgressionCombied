using System.Reflection;
using System.Text.RegularExpressions;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Eft.Weather;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Bot;
using SPTarkov.Server.Core.Services.InRaid;
using GekosBetterProgression.Web;
using SPTarkov.Server.Core.Services.Server;
using SPTarkov.Server.Core.Services.Server.SeasonalEvents;

namespace GekosBetterProgression.Events;

public record EventChoice(string id, string name, string description);

public record SeasonChoice(string id, string name);

public record EventsState(bool enable, int maxEvents, List<EventChoice> events, List<string> chosen, List<string> beforePrestige, List<SeasonChoice> seasons, string chosenSeason, string seasonBeforePrestige);

/// <param name="season">Empty if the character has the same season as everyone else</param>
public record ThemeChoice(List<string> events, string season);

/// <summary>
/// Turns seasonal events on and off depending on who's playing. The server only knows how to turn them on
/// </summary>
[Injectable(InjectionType.Singleton)]
public partial class EventService(
    Context context,
    IReadOnlyList<SptMod> mods,
    IServiceProvider services,
    SeasonalEventService seasonalEvents,
    SeasonalEventConfig eventConfig,
    IEnumerable<ISeasonalEventApplier> appliers,
    GlobalTable globals,
    BotTable bots,
    LocationTable locations,
    TradersTable traders,
    BotConfig botConfig,
    LocationConfig locationConfig,
    WeatherConfig weatherConfig,
    RaidWeatherService raidWeather,
    BotLootCacheService botLoot,
    SaveServer saves
)
{
    private const string CHOSEN = "gekosBetterProgressionEvents";
    private const string CHOSEN_SEASON = "gekosBetterProgressionSeason";

    private static readonly SeasonalEventType[] NOT_EVENTS = [SeasonalEventType.None, SeasonalEventType.Promo];

    private static readonly Dictionary<SeasonalEventType, (string name, string description)> KNOWN = new()
    {
        [SeasonalEventType.Halloween] = ("Halloween", "Zombies on almost every map, and your usual enemies wear Halloween gear. Traders dress up too and have extra Halloween quests"),
        [SeasonalEventType.HalloweenSummon] = ("Halloween ritual", "You can run into Zryachiy on most maps, and he's friendly at first. A ritual there brings cultists and a Zryachiy who isn't"),
        [SeasonalEventType.Christmas] = ("Christmas", "More Christmas loot, bots in festive clothes with presents to take, and Santa visiting your raids. The hideout gets decorated, and there are extra Christmas quests"),
        [SeasonalEventType.Khorovod] = ("Dance around the tree", "Bots gather around the Christmas trees in raids and dance"),
        [SeasonalEventType.Runddans] = ("Khorovod", "Light Prapor's Christmas trees in raids and protect them from everyone who wants to ruin the celebration. You need a Khorovod armband and special 40-degree fuel"),
        [SeasonalEventType.Scourge] = ("Scourge", "The Arena champion Scourge waits in The Lab with a squad. Extra quests tell you what they're after")
    };

    private readonly Lock switching = new();
    private readonly List<SeasonalEventType> on = [];
    private List<DataSnapshot.Change> toUndo = [];
    private Season? weatherBefore;

    private HashSet<SeasonalEventType>? activeTypes;
    private FieldInfo? currentEvents;

    public List<EventChoice> Offered { get; private set; } = [];

    public bool HasFika => mods.Any(mod => mod.ModMetadata.ModGuid.Contains("fika", StringComparison.OrdinalIgnoreCase));

    public bool IsOn => context.IsInitialized && context.config.seasonalEvents is { enable: true } config && (config.evenWithFika || !HasFika);

    public int MaxEvents => Math.Max(0, context.config.seasonalEvents.maxPerCharacter);

    /// <summary>Has to happen right before the server looks at the date, other mods could turn it back on until then</summary>
    public void StopCalendar()
    {
        if (IsOn && context.config.seasonalEvents.ignoreCalendar) eventConfig.EnableSeasonalEventDetection = false;
        else if (context.config.seasonalEvents.enable && HasFika) context.logger.Info("Picking seasonal events is turned off because FIKA is installed. It can be kept on with the evenWithFika option");
    }

    // ---------------------------------------------
    // WHAT CAN BE PICKED
    // ---------------------------------------------

    /// <summary>Finds every event that the server knows, including the ones from other mods, and tries if it can be turned off again</summary>
    public void FindEvents()
    {
        activeTypes = Field(seasonalEvents, "_activeEventTypes").GetValue(seasonalEvents) as HashSet<SeasonalEventType> ?? throw new Exception("the server keeps track of events in another way");
        currentEvents = Field(seasonalEvents, "_currentlyActiveEvents");

        var offered = new List<EventChoice>();
        DataSnapshot? before = null; //Takes a moment, so only if there's something to try
        foreach (var seasonalEvent in eventConfig.Events.DistinctBy(entry => entry.Type))
        {
            if (NOT_EVENTS.Contains(seasonalEvent.Type) || activeTypes.Contains(seasonalEvent.Type)) continue;
            string name = NameOf(seasonalEvent);
            if (!IsKnown(seasonalEvent.Type) && Problem(seasonalEvent, ref before) is { } why)
            {
                context.logger.Warning($"The {name} event can't be picked for characters, because {why}");
                continue;
            }
            offered.Add(new(seasonalEvent.Type.ToString(), name, KNOWN.GetValueOrDefault(seasonalEvent.Type).description ?? $"Comes from {ModOf(seasonalEvent.Type) ?? "another mod"}"));
        }
        Offered = offered;
    }

    private string? ModOf(SeasonalEventType type) => ApplierOf(type)?.Assembly is { } assembly ? mods.FirstOrDefault(mod => mod.Assemblies.Contains(assembly))?.ModMetadata.Name : null;

    private static FieldInfo Field(object owner, string name)
    {
        return owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new Exception("the server keeps track of events in another way");
    }

    private static string NameOf(SeasonalEvent seasonalEvent)
    {
        if (KNOWN.TryGetValue(seasonalEvent.Type, out var known)) return known.name;
        string name = seasonalEvent.Name.Length > 0 ? seasonalEvent.Name : Capitals().Replace(seasonalEvent.Type.ToString(), " ").ToLowerInvariant();
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    //Everything that events are known to change. Traders have a lot more, but only their pictures are touched
    //Maps of other mods can be missing from the location table itself
    private List<object> Data => [globals, bots, locations, .. locations.GetDictionary().Values, botConfig, locationConfig, .. traders.Select(trader => (object)trader.Value.Base), .. ExtraData.Values];

    //Events of other mods say what they work with when they're created
    private readonly Dictionary<Type, object> ExtraData = [];

    private Type? ApplierOf(SeasonalEventType type) => appliers.FirstOrDefault(applier => applier.Type == type)?.GetType();

    //The events that come with the server have been checked already, unless another mod replaced what they do
    private bool IsKnown(SeasonalEventType type) => KNOWN.ContainsKey(type) && ApplierOf(type)?.Assembly == typeof(SeasonalEventService).Assembly;

    private string? Problem(SeasonalEvent seasonalEvent, ref DataSnapshot? before)
    {
        var type = ApplierOf(seasonalEvent.Type);
        if (type is not null && type.Assembly != typeof(SeasonalEventService).Assembly)
        {
            int known = ExtraData.Count;
            foreach (var needed in type.GetConstructors().SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType))
            {
                if (needed == typeof(SeasonalEventEffects) || needed.Name.StartsWith("ISptLogger") || needed.Name is "RandomUtil" or "ICloner" or "TimeUtil" or "MathUtil") continue;
                if (needed.Name.EndsWith("Table") || needed.Name.EndsWith("Config"))
                {
                    if (Data.All(known => known.GetType() != needed) && needed != typeof(TradersTable) && needed != typeof(SeasonalEventConfig) && needed != typeof(WeatherConfig)) ExtraData[needed] = services.GetService(needed)!;
                    continue;
                }
                return $"it uses {needed.Name}, and there's no way to tell if that can be turned off again";
            }
            if (ExtraData.Count > known) before = null;
        }

        before ??= new DataSnapshot(Data);
        try
        {
            TurnOn([seasonalEvent], before, true);
            TurnOff();
            var left = before.ChangesUntil(new DataSnapshot(Data));
            return left.Count == 0 ? null : $"turning it off again leaves changes behind in {string.Join(", ", left.Select(change => change.ToString()).Distinct().Take(3))}";
        }
        catch (Exception e)
        {
            TurnOff();
            return $"turning it on failed: {(e.InnerException ?? e).Message}";
        }
    }

    // ---------------------------------------------
    // ON AND OFF
    // ---------------------------------------------

    private void TurnOn(List<SeasonalEvent> wanted, DataSnapshot before, bool isTry = false)
    {
        weatherBefore = weatherConfig.OverrideSeason;
        try
        {
            foreach (var seasonalEvent in wanted)
            {
                if (activeTypes!.Contains(seasonalEvent.Type)) continue;
                on.Add(seasonalEvent.Type);
                //Gifts are only given for the events in this list
                currentEvents!.SetValue(seasonalEvents, ((List<SeasonalEvent>)currentEvents.GetValue(seasonalEvents)!).Append(seasonalEvent).ToList());
                if (isTry) Try(seasonalEvent);
                else Update.Invoke(seasonalEvents, [globals.Configuration, seasonalEvent]);
            }
        }
        finally
        {
            toUndo = before.ChangesUntil(new DataSnapshot(Data));
            weatherConfig.OverrideSeason = weatherBefore; //The weather isn't part of the event
        }
    }

    private static readonly MethodInfo Update = Method("UpdateGlobalEvents");
    private static readonly MethodInfo UpdateFromSettings = Method("HandleModEvent");

    private static MethodInfo Method(string name) => typeof(SeasonalEventService).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new Exception("the server turns on events in another way");

    //The same as Update, but without telling the player that an event is on
    private void Try(SeasonalEvent seasonalEvent)
    {
        activeTypes!.Add(seasonalEvent.Type);
        if (appliers.FirstOrDefault(applier => applier.Type == seasonalEvent.Type) is { } applier) applier.Apply(seasonalEvent, globals.Configuration);
        else UpdateFromSettings.Invoke(seasonalEvents, [seasonalEvent, globals.Configuration]);
    }

    private void TurnOff()
    {
        foreach (var change in toUndo) change.Undo();
        toUndo = [];
        foreach (var type in on) activeTypes!.Remove(type);
        currentEvents!.SetValue(seasonalEvents, ((List<SeasonalEvent>)currentEvents.GetValue(seasonalEvents)!).Where(entry => !on.Contains(entry.Type)).ToList());
        on.Clear();
    }

    /// <summary>Makes the server run the events of a character, and only those</summary>
    public void SwitchTo(MongoId sessionId)
    {
        if (!IsOn) return;
        lock (switching)
        {
            SwitchEvents(sessionId);
            SwitchSeason(sessionId);
        }
    }

    private void SwitchEvents(MongoId sessionId)
    {
        if (activeTypes is null) return;
        var wanted = ChosenBy(sessionId);
        var types = eventConfig.Events.DistinctBy(entry => entry.Type).Where(entry => wanted.Contains(entry.Type.ToString()) && (on.Contains(entry.Type) || !activeTypes.Contains(entry.Type))).ToList();
        if (types.Select(entry => entry.Type).ToHashSet().SetEquals(on)) return;

        TurnOff();
        if (types.Count > 0) TurnOn(types, new DataSnapshot(Data));
        botLoot.ClearCache();
        context.logger.Info(types.Count == 0 ? "No seasonal events for this character" : $"Seasonal events for this character: {string.Join(", ", types.Select(NameOf))}");
    }

    // ---------------------------------------------
    // SEASONS
    // ---------------------------------------------

    private static readonly List<(Season season, string name)> SEASONS =
    [
        (Season.SPRING_EARLY, "Early spring"), (Season.SPRING, "Spring"), (Season.SUMMER, "Summer"), (Season.AUTUMN, "Autumn"),
        (Season.AUTUMN_LATE, "Late autumn"), (Season.WINTER, "Winter"), (Season.STORM, "Storm")
    ];

    private Season? usualSeason;
    private Season? currentSeason;
    private bool othersMayChange; //Only mods that are ignored

    /// <summary>Why seasons can't be picked although they're turned on, or null if they can</summary>
    public string? SeasonProblem { get; private set; }

    /// <summary>Empty if they can't be picked</summary>
    public List<SeasonChoice> OfferedSeasons { get; private set; } = [];

    /// <summary>Has to happen after other mods have changed the season</summary>
    public void FindSeasons()
    {
        if (!context.config.seasonalEvents.pickSeason) return;
        var seasonMods = SeasonMods.Find(mods);
        var ignored = context.config.seasonalEvents.seasonModsToIgnore;
        if (seasonMods.FirstOrDefault(mod => !ignored.Contains(mod.ModMetadata.ModGuid, StringComparer.OrdinalIgnoreCase)) is { } other)
        {
            SeasonProblem = Texts.Of("events.seasonMod", ("mod", other.ModMetadata.Name), ("id", other.ModMetadata.ModGuid));
            context.logger.Info(SeasonProblem);
            return;
        }
        othersMayChange = seasonMods.Count > 0;
        usualSeason = currentSeason = weatherConfig.OverrideSeason;
        OfferedSeasons = SEASONS.Select(entry => new SeasonChoice(entry.season.ToString(), entry.name)).ToList();
    }

    private void SwitchSeason(MongoId sessionId)
    {
        if (OfferedSeasons.Count == 0) return;
        if (weatherConfig.OverrideSeason != currentSeason && !othersMayChange)
        {
            SeasonProblem = Texts.Of("events.seasonChanged");
            OfferedSeasons = [];
            context.logger.Info(SeasonProblem);
            return;
        }

        var wanted = Enum.TryParse(SeasonOf(sessionId), out Season chosen) ? chosen : usualSeason;
        if (wanted == weatherConfig.OverrideSeason) return;
        weatherConfig.OverrideSeason = currentSeason = wanted;
        //The weather of the next hours has already been decided on, and it was for the other season
        if (raidWeather.GetUpcomingWeather() is List<Weather> forecast) forecast.Clear();
        context.logger.Info($"Season for this character: {(wanted is null ? "goes by the date" : SEASONS.First(entry => entry.season == wanted).name)}");
    }

    /// <summary>The season a character has. Empty if it's the usual one</summary>
    public string SeasonOf(MongoId sessionId)
    {
        if (!saves.ProfileExists(sessionId) || saves.GetProfile(sessionId).SptData?.ExtensionData?.TryGetValue(CHOSEN_SEASON, out var note) != true) return "";
        return AllowedSeason(note?.ToString());
    }

    private string AllowedSeason(string? season) => OfferedSeasons.Any(offered => offered.id == season) ? season! : "";

    // ---------------------------------------------
    // CHOICES
    // ---------------------------------------------

    /// <summary>What was picked for a character that is about to be created</summary>
    private readonly Dictionary<MongoId, ThemeChoice> pending = [];

    public EventsState Describe(MongoId sessionId) => new(
        IsOn && (HasEvents || OfferedSeasons.Count > 0), MaxEvents, HasEvents ? Offered : [], IsOn ? ChosenBy(sessionId) : [], IsOn ? BeforePrestige(sessionId).events : [],
        OfferedSeasons, SeasonOf(sessionId), BeforePrestige(sessionId).season
    );

    private bool HasEvents => Offered.Count > 0 && MaxEvents > 0;

    //A prestige creates the character again, which is when another theme can be picked. Until then it's the one it already had
    private ThemeChoice BeforePrestige(MongoId sessionId) => saves.ProfileExists(sessionId) && saves.GetProfile(sessionId).SptData?.PendingPrestige is not null ? new(ChosenBy(sessionId), SeasonOf(sessionId)) : new([], "");

    /// <summary>Has to be called before the character is created, that replaces everything that's known about the previous one</summary>
    public void KeepAfterPrestige(MongoId sessionId)
    {
        var before = BeforePrestige(sessionId);
        lock (pending) pending.TryAdd(sessionId, before);
    }

    public List<string> ChosenBy(MongoId sessionId) => saves.ProfileExists(sessionId) ? ChosenBy(saves.GetProfile(sessionId)) : [];

    public List<string> ChosenBy(SptProfile profile)
    {
        if (profile.SptData?.ExtensionData?.TryGetValue(CHOSEN, out var note) != true) return [];
        return Allowed((note?.ToString() ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
    }

    private List<string> Allowed(IEnumerable<string> events) => events.Where(id => Offered.Any(offered => offered.id == id)).Distinct().Take(MaxEvents).ToList();

    public void PickForNewCharacter(MongoId sessionId, IEnumerable<string> events, string? season)
    {
        lock (pending) pending[sessionId] = new(events.ToList(), season ?? "");
    }

    /// <summary>The character has been created. Nobody picking anything means no events and the usual season</summary>
    public async Task FinishNewCharacter(MongoId sessionId)
    {
        ThemeChoice? choice;
        lock (pending) pending.Remove(sessionId, out choice);
        await Choose(sessionId, choice?.events ?? [], choice?.season ?? "");
        SwitchTo(sessionId);
    }

    public async Task Choose(MongoId sessionId, IEnumerable<string> events, string season)
    {
        var data = saves.GetProfile(sessionId).SptData ?? throw new Exception("This profile has no character yet");
        data.ExtensionData ??= [];
        data.ExtensionData[CHOSEN] = string.Join(',', Allowed(events));
        //While they can't be picked, what was picked before stays for when they can be again
        if (OfferedSeasons.Count > 0) data.ExtensionData[CHOSEN_SEASON] = AllowedSeason(season);
        await saves.SaveProfileAsync(sessionId);
    }

    [GeneratedRegex("(?<!^)(?=[A-Z])")]
    private static partial Regex Capitals();
}
