using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GekosBetterProgression;

/// <summary>
/// Puts the config together. Each of these goes on top of the previous one:
/// 1. config.json5, which comes with the mod and gets replaced by every update
/// 2. The presets that were picked, only made of the options they change
/// 3. userConfig.json5, with the options the player changed. It's created by the mod and is never part of a release
/// </summary>
public class ConfigLoader(string folder, JsonSerializerOptions options, ILoggerWrapper logger)
{
    private const string MAIN_FILE = "config.json5";
    private const string USER_FILE = "userConfig.json5";
    private const string OLD_FILE = "config.old.json5";
    private const string PRESETS_FOLDER = "presets";
    private const string DEFAULT_PRESET = "default";
    private const string PRESETS = nameof(GekoConfig.presets);
    private const string NO_VIBE_CODE = nameof(GekoConfig.disableVibeCodedFeatures);
    private const string VERSION = nameof(GekoConfig.configVersion);

    //Options that got moved or renamed after 3.0.0, so that user files and presets written for an older version still work.
    //Full names such as "misc.oldName", oldest changes first
    private static readonly (string from, string to)[] RENAMES = [];

    //What the config looked like in versions that didn't have a user file yet
    private static readonly string[] PREVIOUS_CONFIGS = ["PreviousConfigs.2.0.json5", "PreviousConfigs.2.2.json5"];

    private const string USER_FILE_HEADER = """
        //Your own settings for Geko's Better Progression. Updating the mod never touches this file, while config.json5 gets replaced
        //Look up options in config.json5 and copy here only the ones you want to change, inside of the same sections. For example:
        //
        //    "misc": {
        //        "craftTimeMultiplier": 0.5
        //    }
        //
        //To remove something from a section that lists items set it to null, for example "5c093ca986f7740a1867ab12": null
        //"presets" are groups of settings from the presets folder. You can pick more than one, later ones win over earlier ones, for example ["default", "barter-flea"]. Your own settings always win over them
        """;

    public GekoConfig Load()
    {
        string defaultsText = ReadEmbedded(MAIN_FILE);
        var defaults = Parse(defaultsText, "the default config");

        var user = ReadFile(USER_FILE);
        var main = ReadFile(MAIN_FILE);

        if (main is not null && !main.ContainsKey(VERSION))
        {
            user = ImportOldConfig(main, user, defaultsText);
            main = null;
        }

        var config = main ?? (JsonObject)defaults.DeepClone();
        if (main is not null)
        {
            ReportUnknown(main, MAIN_FILE);
            ConfigMerger.FillMissing(config, defaults, typeof(GekoConfig));

            if (!JsonNode.DeepEquals(config, defaults))
            {
                logger.Warning($"{MAIN_FILE} was edited. The changes work, but they will be lost when updating the mod. Move them to {USER_FILE} to keep them");
            }
        }

        user ??= CreateUserFile();

        foreach (string preset in PresetNames(user[PRESETS] ?? config[PRESETS]))
        {
            var changes = ReadFile(Path.Combine(PRESETS_FOLDER, preset + ".json5"));
            if (changes is null && preset == DEFAULT_PRESET) continue; //It doesn't change anything anyway
            if (changes is null) throw Error($"There is no preset called \"{preset}\". Available ones: {AvailablePresets()}");

            //These are only up to the user
            changes.Remove(PRESETS);
            changes.Remove(NO_VIBE_CODE);
            Apply(config, changes, $"preset \"{preset}\"");
            if (preset != DEFAULT_PRESET) logger.Info($"Using preset \"{preset}\"");
        }

        Apply(config, user, USER_FILE);

        try
        {
            var result = config.Deserialize<GekoConfig>(options)!;
            if (result.disableVibeCodedFeatures)
            {
                result.TurnOffVibeCodedFeatures();
                logger.Info("Vibe-coded features are disabled");
            }
            return result;
        }
        catch (JsonException e)
        {
            throw Error($"The config has an invalid value at {e.Path}. Check {USER_FILE}, {MAIN_FILE} and the presets you are using");
        }
    }

    private void Apply(JsonObject config, JsonObject changes, string source)
    {
        foreach (var (from, to) in RENAMES) Rename(changes, from.Split('.'), to.Split('.'));
        ConfigMerger.Apply(config, changes, typeof(GekoConfig), name => WarnUnknown(name, source));
    }

    private void ReportUnknown(JsonObject config, string source)
    {
        ConfigMerger.Apply([], config, typeof(GekoConfig), name => WarnUnknown(name, source));
    }

    private void WarnUnknown(string name, string source)
    {
        logger.Warning($"\"{name}\" in {source} was ignored, it isn't an existing option or doesn't have a value");
    }

    private static void Rename(JsonObject changes, string[] from, string[] to)
    {
        JsonObject? section = changes;
        foreach (string name in from.SkipLast(1)) section = section?[name] as JsonObject;
        if (section is null || !section.TryGetPropertyValue(from[^1], out var value)) return;

        section.Remove(from[^1]);

        JsonObject target = changes;
        foreach (string name in to.SkipLast(1))
        {
            if (target[name] is not JsonObject next) target[name] = next = new JsonObject();
            target = next;
        }
        if (!target.ContainsKey(to[^1])) target[to[^1]] = value;
    }

    private IEnumerable<string> PresetNames(JsonNode? presets)
    {
        if (presets is null) return [];
        try
        {
            return presets.Deserialize<List<string>>()!;
        }
        catch (JsonException)
        {
            throw Error($"\"{PRESETS}\" has to be a list of names, for example [\"barter-flea\"]");
        }
    }

    private string AvailablePresets()
    {
        string path = Path.Combine(folder, PRESETS_FOLDER);
        if (!Directory.Exists(path)) return "none";
        return string.Join(", ", Directory.GetFiles(path, "*.json5").Select(Path.GetFileNameWithoutExtension).Order());
    }

    private JsonObject CreateUserFile()
    {
        var user = new JsonObject { [PRESETS] = new JsonArray(DEFAULT_PRESET) };
        try
        {
            WriteUserFile(user);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Warning($"Couldn't create {USER_FILE}: {e.Message}");
        }
        return user;
    }

    private void WriteUserFile(JsonObject user)
    {
        var writeOptions = new JsonSerializerOptions { WriteIndented = true, IndentSize = 4, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(Path.Combine(folder, USER_FILE), USER_FILE_HEADER + "\n" + user.ToJsonString(writeOptions) + "\n");
    }

    //Versions up to 2.2.2 had everything in config.json5. Only the options that are different from what those versions came with
    //were changed by the player, all the others should follow the new defaults
    private JsonObject ImportOldConfig(JsonObject old, JsonObject? user, string defaultsText)
    {
        if (user is not null && user.Any(option => option.Key != PRESETS))
        {
            throw Error($"{MAIN_FILE} is from an old version of the mod, but {USER_FILE} already has settings in it. Remove one of the two");
        }

        var changes = PREVIOUS_CONFIGS
            .Select(name => ConfigMerger.Difference(Parse(ReadEmbedded(name), name), old, typeof(GekoConfig)))
            .MinBy(difference => difference.Count == 0 ? 0 : ConfigMerger.Count(difference))!;

        int count = changes.Count == 0 ? 0 : ConfigMerger.Count(changes);
        changes.Insert(0, PRESETS, user?[PRESETS]?.DeepClone() ?? new JsonArray(DEFAULT_PRESET));

        //The old file is only moved away once its settings are safe
        WriteUserFile(changes);
        string main = Path.Combine(folder, MAIN_FILE);
        string backup = Path.Combine(folder, OLD_FILE);
        for (int i = 2; File.Exists(backup); i++) backup = Path.Combine(folder, $"config.old{i}.json5");
        File.Move(main, backup);
        File.WriteAllText(main, defaultsText);

        logger.Success($"Found the config of an older version. The {count} settings you had changed are now in {USER_FILE}, and the old file was renamed to {Path.GetFileName(backup)}");
        return changes;
    }

    private JsonObject? ReadFile(string name)
    {
        string path = Path.Combine(folder, name);
        return File.Exists(path) ? Parse(File.ReadAllText(path), name) : null;
    }

    private JsonObject Parse(string text, string source)
    {
        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return ToNode(document.RootElement) as JsonObject ?? throw Error($"{source} has to start with {{ and end with }}");
        }
        catch (JsonException e)
        {
            throw Error($"{source} has a mistake around line {e.LineNumber + 1}, such as a missing comma or bracket: {e.Message}");
        }
    }

    //The built in conversion doesn't allow the same option to show up twice, here the last one counts
    private static JsonNode? ToNode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var section = new JsonObject();
                foreach (var property in element.EnumerateObject()) section[property.Name] = ToNode(property.Value);
                return section;
            case JsonValueKind.Array:
                return new JsonArray(element.EnumerateArray().Select(ToNode).ToArray());
            case JsonValueKind.Null:
                return null;
            default:
                return JsonValue.Create(element.Clone());
        }
    }

    private static string ReadEmbedded(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"The mod's DLL doesn't contain {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    //Playing with the wrong settings could mess up a profile, so the server isn't allowed to start with a broken config
    private Exception Error(string message)
    {
        logger.Error(message);
        return new Exception($"Geko's Better Progression: {message}");
    }
}
