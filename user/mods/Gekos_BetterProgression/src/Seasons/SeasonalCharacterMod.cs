using System.Collections;
using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Eft.Seasons;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace GekosBetterProgression.Seasons;

/// <summary>
/// Everything that is used from the Seasonal Character mod by homelessginger. It's looked up by name instead of being referenced, because this mod also has to
/// work without it. If an update changes one of these parts then Connect fails, and only the season modifiers are turned off
/// </summary>
[Injectable(InjectionType.Singleton)]
public class SeasonalCharacterMod(IReadOnlyList<SptMod> mods, IServiceProvider services)
{
    private const string GUID = "com.homelessginger.seasonalcharacter";
    private const string NAMESPACE = "SeasonalCharacter.Server.";
    private const BindingFlags MEMBERS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private object data = null!;
    private object choice = null!;
    private object changes = null!;
    private object mail = null!;
    private MethodInfo apply = null!, canUndo = null!, send = null!, atStartOnly = null!, seasonsOf = null!;
    private Dictionary<string, string> seasonOf = null!;
    private Dictionary<string, List<string>> versions = null!;
    private Dictionary<string, string> seasonNames = [];

    private SptMod? Mod => mods.FirstOrDefault(mod => mod.ModMetadata.ModGuid == GUID);

    public bool IsInstalled => Mod is not null;
    public bool IsConnected { get; private set; }

    /// <summary>What modifiers are called, by ID</summary>
    public Dictionary<string, string> Names { get; private set; } = [];
    public Dictionary<string, List<System.Text.Json.Nodes.JsonObject>> CodeEffects { get; private set; } = [];

    /// <summary>Modifiers that aren't from a season are listed with how many there are</summary>
    public List<(string Name, int Count)> AddOns { get; private set; } = [];

    /// <summary>Throws if something isn't there anymore</summary>
    public void Connect()
    {
        var assembly = Mod?.Assemblies.FirstOrDefault(assembly => assembly.GetType(NAMESPACE + "SeasonData") is not null)
            ?? throw new Exception("its server part doesn't have SeasonData");

        data = Service(assembly, "SeasonData");
        changes = Service(assembly, "ModifierChanges");
        mail = Service(assembly, "ScheduledMail");
        choice = Read<object>(data, "Seasons");

        Names = Read<Dictionary<string, string>>(data, "Names");
        CodeEffects = Read<Dictionary<string, List<System.Text.Json.Nodes.JsonObject>>>(data, "CodeEffects");
        seasonOf = Read<Dictionary<string, string>>(choice, "SeasonOf");
        versions = Read<Dictionary<string, List<string>>>(choice, "Versions");
        seasonNames = Read<IEnumerable>(choice, "All").Cast<object>().ToDictionary(season => Read<string>(season, "Id"), season => Read<string>(season, "Name"));
        AddOns = Read<List<(string, int)>>(choice, "AddOns");

        atStartOnly = Method(data, "AtStartOnly", typeof(bool), typeof(string));
        seasonsOf = Method(choice, "Of", typeof(List<string>), typeof(SptProfile));
        canUndo = Method(changes, "CanUndo", typeof(bool), typeof(SeasonalPerk));
        apply = Method(changes, "Apply", typeof(void), typeof(SptProfile), typeof(PmcData), typeof(List<SeasonalPerk>), typeof(List<SeasonalPerk>));
        send = Method(mail, "Send", typeof(void), typeof(MongoId), typeof(SptProfile));
        IsConnected = true;
    }

    /// <summary>What checks if a character can afford its modifiers. Throws if it isn't there anymore</summary>
    public MethodInfo PointsCheck()
    {
        var all = data.GetType().Assembly.GetTypes().SelectMany(type => type.GetMethods(MEMBERS | BindingFlags.Static | BindingFlags.DeclaredOnly)).Where(ChecksModifiers).ToList();
        if (all.FirstOrDefault(method => method.Name == "BrokenRule" && method.DeclaringType!.FullName == NAMESPACE + "CharacterSetup") is { } check) return check;

        //It could have been renamed or moved. That's only safe to use if there's no doubt about which one it is
        if (all.Count != 1) throw new Exception("the points are checked in another way");
        IsGuess = true;
        return all[0];
    }

    //Takes the picked modifiers, and gives back what's wrong with them or nothing
    private static bool ChecksModifiers(MethodInfo method)
    {
        return method.ReturnType == typeof(string) && method.GetParameters() is [{ ParameterType: var type }, ..] && type == typeof(List<SeasonalPerk>);
    }

    /// <summary>True if PointsCheck didn't find what it was looking for, but something that looks just like it</summary>
    public bool IsGuess { get; private set; }

    public void Disconnect() => IsConnected = false;

    private object Service(Assembly assembly, string name)
    {
        var type = assembly.GetType(NAMESPACE + name) ?? throw new Exception($"it no longer has {name}");
        return services.GetService(type) ?? throw new Exception($"{name} can't be used");
    }

    private static T Read<T>(object owner, string name)
    {
        object? value = owner.GetType().GetProperty(name, MEMBERS)?.GetValue(owner);
        return value is T found ? found : throw new Exception($"{owner.GetType().Name}.{name} isn't what it used to be");
    }

    private static MethodInfo Method(object owner, string name, Type result, params Type[] parameters)
    {
        var method = owner.GetType().GetMethod(name, MEMBERS, parameters);
        return method?.ReturnType == result ? method : throw new Exception($"{owner.GetType().Name}.{name} isn't what it used to be");
    }

    /// <summary>Only makes sense for a new character</summary>
    public bool AtStartOnly(MongoId modifier) => (bool)atStartOnly.Invoke(data, [modifier.ToString()])!;

    public bool CanUndo(SeasonalPerk modifier) => (bool)canUndo.Invoke(changes, [modifier])!;

    public string NameOf(MongoId modifier) => Names.GetValueOrDefault(modifier.ToString(), modifier.ToString());

    /// <summary>The name of the season a modifier is from</summary>
    public string SeasonOf(MongoId modifier)
    {
        if (!seasonOf.TryGetValue(modifier.ToString(), out var season)) return OwnModifiers.Find(modifier) is null ? "Add-on" : "Geko's Better Progression";
        return seasonNames.GetValueOrDefault(season, "");
    }

    /// <summary>True if it's from one of the character's seasons, or if it doesn't belong to any season</summary>
    public bool IsInSeasonsOf(SptProfile profile, MongoId modifier)
    {
        return !seasonOf.TryGetValue(modifier.ToString(), out var season) || ((List<string>)seasonsOf.Invoke(choice, [profile])!).Contains(season);
    }

    /// <summary>The same modifier can be in more than one season, with different values. A character can only have one of them. Oldest season first</summary>
    public IEnumerable<List<string>> AllVersions => versions.Values.Distinct();

    public IEnumerable<string> VersionsOf(MongoId modifier) => versions.GetValueOrDefault(modifier.ToString()) ?? [];

    /// <summary>Changes the character and gives it everything that comes with a modifier. Doesn't check anything and doesn't save</summary>
    public void Apply(MongoId sessionId, SptProfile profile, PmcData pmc, List<SeasonalPerk> removed, List<SeasonalPerk> added)
    {
        apply.Invoke(changes, [profile, pmc, removed, added]);
        send.Invoke(mail, [sessionId, profile]);
    }
}
