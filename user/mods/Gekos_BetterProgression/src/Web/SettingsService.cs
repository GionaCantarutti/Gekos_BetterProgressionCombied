using System.Text.Json.Nodes;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Utils;

namespace GekosBetterProgression.Web;

/// <summary>
/// What the settings page needs to know about the config, and the only way it writes to it
/// </summary>
[Injectable(InjectionType.Singleton)]
public class SettingsService
{
    private string folder = "";

    /// <summary>The settings the server was started with. Changes only do something after a restart</summary>
    public JsonObject Running { get; private set; } = new();

    public Dictionary<string, string> Docs { get; } = OptionDocs.Read(ConfigLoader.DefaultsText);

    public string DocOf(IEnumerable<string> path) => Docs.GetValueOrDefault(string.Join('.', path), "");

    public bool IsVibeCoded(IEnumerable<string> path) => DocOf(path).StartsWith(SettingsUi.VIBE_CODED);

    public void Started(string modFolder, JsonObject running)
    {
        folder = modFolder;
        Running = running;
    }

    public SettingsDraft Open() => new(folder);
}

public enum ValueOrigin { Default, Preset, User }

/// <summary>
/// Settings that are being edited. Nothing is written until Save() is called, apart from files of presets
/// </summary>
public class SettingsDraft
{
    private static readonly string[] NOT_EDITABLE = [nameof(GekoConfig.presets), nameof(GekoConfig.configVersion)];

    private readonly ConfigLoader loader;
    private List<(string preset, JsonObject config)> layers = [];
    private HashSet<(IdKind, string)> baselineIds = [];
    private JsonObject saved;
    private List<string> savedPresets;

    /// <summary>config.json5 and the presets, without the player's own changes</summary>
    public JsonObject Baseline => layers[^1].config;
    public JsonObject Current { get; private set; }

    /// <summary>The presets in use, from the weakest to the strongest. The default one is always below all of them and isn't listed</summary>
    public List<string> Presets { get; private set; }
    public List<string> Warnings { get; } = [];

    /// <summary>Goes up with every change</summary>
    public int Version { get; private set; }

    public SettingsDraft(string folder)
    {
        loader = new ConfigLoader(folder, JsonUtil.JsonSerializerOptionsNoIndent!, new WarningCollector(Warnings));

        var user = loader.ReadUser();
        Presets = loader.PresetsOf(user).Where(preset => preset != ConfigLoader.DEFAULT_PRESET).Distinct().ToList();
        Current = Rebuild(user);
        saved = (JsonObject)Current.DeepClone();
        savedPresets = Presets;
    }

    private JsonObject Rebuild(JsonObject changes)
    {
        layers = loader.Layers(Presets);
        foreach (var (_, config) in layers) HideNotEditable(config);
        baselineIds = OptionTypes.Ids(Baseline).Select(found => (found.kind, found.id)).ToHashSet();

        var result = (JsonObject)Baseline.DeepClone();
        loader.ApplyUser(result, changes);
        HideNotEditable(result);
        return result;
    }

    private static void HideNotEditable(JsonObject config)
    {
        foreach (string option in NOT_EDITABLE) config.Remove(option);
    }

    // ---------------------------------------------
    // PRESETS
    // ---------------------------------------------

    public IEnumerable<string> UnusedPresets => loader.AvailablePresets().Where(preset => preset != ConfigLoader.DEFAULT_PRESET && !Presets.Contains(preset));
    public string DescribePreset(string preset) => loader.DescribePreset(preset);
    public string PresetText(string preset) => loader.PresetText(preset);
    public bool IsUserPreset(string preset) => loader.IsUserPreset(preset);
    public string ImportPreset(string name, string text) => loader.ImportPreset(name, text);

    //A preset that is still mentioned in the user's file would stop the server from starting
    public bool CanDeletePreset(string preset) => IsUserPreset(preset) && !Presets.Contains(preset) && !savedPresets.Contains(preset);
    public void DeletePreset(string preset)
    {
        if (CanDeletePreset(preset)) loader.DeletePreset(preset);
    }

    /// <summary>Changes the file right away, no matter if the preset is in use</summary>
    public void EditPreset(string preset, string name, string description)
    {
        name = loader.EditPreset(preset, name, description);
        Presets = Presets.Select(Renamed).ToList();
        savedPresets = savedPresets.Select(Renamed).ToList();
        layers = layers.Select(layer => (Renamed(layer.preset), layer.config)).ToList();

        string Renamed(string other) => other == preset ? name : other;
    }

    /// <summary>Everything that's different from the defaults ends up in the new preset, which can then take the place of the other presets and the player's changes</summary>
    public string CreatePreset(string name, string description, bool use)
    {
        name = loader.CreatePreset(name, description, Current);
        if (!use) return name;

        var noVibeCode = Current[nameof(GekoConfig.disableVibeCodedFeatures)]!.DeepClone();
        Presets = [name];
        Current = Rebuild(new JsonObject { [nameof(GekoConfig.disableVibeCodedFeatures)] = noVibeCode });
        Version++;
        return name;
    }

    //The player's own changes are kept, only what's below them changes
    public void UsePresets(List<string> presets)
    {
        var changes = OwnChanges;
        var before = Presets;
        try
        {
            Presets = presets;
            Current = Rebuild(changes);
        }
        catch
        {
            Presets = before;
            Current = Rebuild(changes);
            throw;
        }
        Version++;
    }

    // ---------------------------------------------
    // CHANGES
    // ---------------------------------------------

    private JsonObject OwnChanges => ConfigMerger.Difference(Baseline, Current, typeof(GekoConfig));

    public bool IsDirty => !Presets.SequenceEqual(savedPresets) || !JsonNode.DeepEquals(saved, Current);

    public int UnsavedChanges => Count(ConfigMerger.Difference(saved, Current, typeof(GekoConfig))) + (Presets.SequenceEqual(savedPresets) ? 0 : 1);

    public int OwnChangesCount => Count(OwnChanges);

    private static int Count(JsonObject changes) => changes.Count == 0 ? 0 : ConfigMerger.Count(changes);

    /// <summary>How many options of a section the player changed</summary>
    public int OwnChangesIn(IReadOnlyList<string> path, Func<string, bool> includes)
    {
        JsonNode? changes = OwnChanges;
        foreach (string name in path) changes = (changes as JsonObject)?[name];
        if (changes is not JsonObject section) return changes is null ? 0 : 1;
        return section.Where(option => includes(option.Key)).Sum(option => ConfigMerger.Count(option.Value));
    }

    /// <summary>True if what's saved is not what the server is running with</summary>
    public bool NeedsRestart(JsonObject running)
    {
        var comparable = (JsonObject)running.DeepClone();
        HideNotEditable(comparable);
        return !JsonNode.DeepEquals(comparable, saved);
    }

    /// <summary>Where the value of an option comes from, and the name of the preset if it's one of those</summary>
    public (ValueOrigin origin, string preset) OriginOf(IReadOnlyList<string> path)
    {
        if (IsChanged(path)) return (ValueOrigin.User, "");
        for (int i = layers.Count - 1; i > 0; i--)
        {
            if (!JsonNode.DeepEquals(Find(layers[i].config, path), Find(layers[i - 1].config, path))) return (ValueOrigin.Preset, layers[i].preset);
        }
        return (ValueOrigin.Default, "");
    }

    public bool IsChanged(IEnumerable<string> path) => !JsonNode.DeepEquals(Find(Current, path), Find(Baseline, path));

    /// <summary>True for IDs that weren't added by the player. The defaults also have some for items of other mods, which might not be installed</summary>
    public bool IsFromBaseline(IdKind kind, string id) => baselineIds.Contains((kind, id));

    /// <summary>IDs added by the player that don't exist</summary>
    public List<(string[] path, IdKind kind, string id)> UnknownIds(NameService names)
    {
        return OptionTypes.Ids(Current).Where(found => !names.Exists(found.kind, found.id) && !IsFromBaseline(found.kind, found.id) && OtherMods.Find(found.id) is null).ToList();
    }

    // ---------------------------------------------
    // EDITING
    // ---------------------------------------------

    public JsonNode? Get(IEnumerable<string> path) => Find(Current, path);

    public bool IsOn(params string[] path) => Get(path)?.GetValue<bool>() == true;

    private static JsonNode? Find(JsonNode? node, IEnumerable<string> path)
    {
        foreach (string name in path)
        {
            node = node switch
            {
                JsonObject section => section[name],
                JsonArray list when int.TryParse(name, out int index) && index < list.Count => list[index],
                _ => null
            };
        }
        return node;
    }

    public void Set(IReadOnlyList<string> path, JsonNode? value)
    {
        switch (Get(path.SkipLast(1)))
        {
            case JsonObject section:
                section[path[^1]] = value;
                break;
            case JsonArray list:
                list[int.Parse(path[^1])] = value;
                break;
        }
        Version++;
    }

    public void Add(IReadOnlyList<string> path, JsonNode? value)
    {
        (Get(path) as JsonArray)?.Add(value);
        Version++;
    }

    public void Remove(IReadOnlyList<string> path)
    {
        switch (Get(path.SkipLast(1)))
        {
            case JsonObject section:
                section.Remove(path[^1]);
                break;
            case JsonArray list:
                list.RemoveAt(int.Parse(path[^1]));
                break;
        }
        Version++;
    }

    public bool IsInBaseline(IEnumerable<string> path) => Find(Baseline, path) is not null;

    public void Reset(IReadOnlyList<string> path)
    {
        //Entries that the player added to a list have nothing to go back to
        if (Find(Baseline, path) is { } original) Set(path, original.DeepClone());
        else Remove(path);
    }

    public void ResetAll()
    {
        Current = (JsonObject)Baseline.DeepClone();
        Version++;
    }

    public GekoConfig Build() => loader.Build(Current);
    public GekoConfig BuildSaved() => loader.Build(saved);

    public void Save()
    {
        Build(); //Fails if something isn't valid
        loader.SaveUser([ConfigLoader.DEFAULT_PRESET, .. Presets], OwnChanges);
        saved = (JsonObject)Current.DeepClone();
        savedPresets = Presets;
    }

    //Shows problems with the files on the page instead of in the server's console
    private class WarningCollector(List<string> warnings) : ILoggerWrapper
    {
        public void Warning(string message)
        {
            if (!warnings.Contains(message)) warnings.Add(message);
        }

        public void Success(string message) { }
        public void Error(string message, Exception? ex = null) { }
        public void Info(string message) { }
        public void Debug(string message) { }
    }
}
