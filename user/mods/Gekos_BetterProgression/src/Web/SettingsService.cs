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

    public void Started(string modFolder, JsonObject running)
    {
        folder = modFolder;
        Running = running;
    }

    public SettingsDraft Open() => new(folder);
}

/// <summary>
/// Settings that are being edited. Nothing is written until Save() is called
/// </summary>
public class SettingsDraft
{
    private static readonly string[] NOT_EDITABLE = [nameof(GekoConfig.presets), nameof(GekoConfig.configVersion)];

    private readonly ConfigLoader loader;
    private JsonObject saved;
    private List<string> savedPresets;

    /// <summary>config.json5 and the presets, without the player's own changes</summary>
    public JsonObject Baseline { get; private set; }
    public JsonObject Current { get; private set; }
    public List<string> Presets { get; private set; }
    public List<string> Warnings { get; } = [];

    /// <summary>Goes up with every change</summary>
    public int Version { get; private set; }

    public SettingsDraft(string folder)
    {
        loader = new ConfigLoader(folder, JsonUtil.JsonSerializerOptionsNoIndent!, new WarningCollector(Warnings));

        var user = loader.ReadUser();
        Presets = loader.PresetsOf(user);
        Baseline = loader.Compose(Presets);
        Current = (JsonObject)Baseline.DeepClone();
        loader.ApplyUser(Current, user);
        HideNotEditable();

        saved = (JsonObject)Current.DeepClone();
        savedPresets = Presets;
    }

    private void HideNotEditable()
    {
        foreach (string option in NOT_EDITABLE)
        {
            Baseline.Remove(option);
            Current.Remove(option);
        }
    }

    public IReadOnlyList<string> AvailablePresets => loader.AvailablePresets();
    public string DescribePreset(string preset) => loader.DescribePreset(preset);

    public bool IsDirty => !Presets.SequenceEqual(savedPresets) || !JsonNode.DeepEquals(saved, Current);

    public int UnsavedChanges
    {
        get
        {
            var changes = ConfigMerger.Difference(saved, Current, typeof(GekoConfig));
            return (changes.Count == 0 ? 0 : ConfigMerger.Count(changes)) + (Presets.SequenceEqual(savedPresets) ? 0 : 1);
        }
    }

    /// <summary>True if what's saved is not what the server is running with</summary>
    public bool NeedsRestart(JsonObject running)
    {
        var comparable = (JsonObject)running.DeepClone();
        foreach (string option in NOT_EDITABLE) comparable.Remove(option);
        return !JsonNode.DeepEquals(comparable, saved);
    }

    //The player's own changes are kept, only what's below them changes
    public void UsePresets(List<string> presets)
    {
        var changes = ConfigMerger.Difference(Baseline, Current, typeof(GekoConfig));
        Baseline = loader.Compose(presets);
        Current = (JsonObject)Baseline.DeepClone();
        loader.ApplyUser(Current, changes);
        Presets = presets;
        HideNotEditable();
        Version++;
    }

    public JsonNode? Get(IEnumerable<string> path) => Find(Current, path);

    public bool IsChanged(IEnumerable<string> path) => !JsonNode.DeepEquals(Find(Current, path), Find(Baseline, path));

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

    public void Reset(IReadOnlyList<string> path) => Set(path, Find(Baseline, path)?.DeepClone());

    public GekoConfig Build() => loader.Build(Current);
    public GekoConfig BuildSaved() => loader.Build(saved);

    public void Save()
    {
        Build(); //Fails if something isn't valid
        loader.SaveUser(Presets, ConfigMerger.Difference(Baseline, Current, typeof(GekoConfig)));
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
