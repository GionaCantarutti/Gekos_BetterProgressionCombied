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
    public const string MAIN_FILE = "config.json5";
    private const string USER_FILE = "userConfig.json5";
    private const string USER_BACKUP = "userConfig.backup.json5";
    private const string OLD_FILE = "config.old.json5";
    public const string PRESETS_FOLDER = "presets";
    private const string USER_PRESETS_FOLDER = "userPresets";
    public const string DEFAULT_PRESET = "default";
    private const string PRESETS = nameof(GekoConfig.presets);
    private const string NO_VIBE_CODE = nameof(GekoConfig.disableVibeCodedFeatures);
    private const string VERSION = nameof(GekoConfig.configVersion);

    //Options that got moved or renamed, so that everything written for an older version still works.
    //Full names such as "misc.oldName", oldest changes first
    private static readonly (string from, string to)[] RENAMES =
    [
        ("siccBuffs", "misc.siccBuffs"),
        ("algorithmicalRebalancing.logBartersAndLocks", "dev.logBartersAndQuestLocks"),
        ("algorithmicalRebalancing.ammoRules.logChanges", "dev.logAmmoLevels"),
        ("algorithmicalRebalancing.weaponRules.logChanges", "dev.logWeaponLevels"),
        ("algorithmicalRebalancing.weaponRules.magazineRules.logChanges", "dev.logMagazineLevels"),
        ("misc.craftProductMultiplier", "misc.craftMultipliers.amount"),
        ("misc.craftTimeMultiplier", "misc.craftMultipliers.time")
    ];

    //These used to be switches
    private static readonly (string from, string[] to)[] FIR_SWITCHES =
    [
        ("removeFirFromQuests", ["quests", "storyChapters", "dailyAndWeeklyTasks"]),
        ("removeFirFromHideout", ["hideout"]),
        ("removeFirFromFlea", ["flea"])
    ];

    private static readonly string[] NOT_IN_PRESETS = [PRESETS, NO_VIBE_CODE, VERSION];

    //What the config looked like in versions that didn't have a user file yet
    private static readonly string[] PREVIOUS_CONFIGS = ["PreviousConfigs.2.0.json5", "PreviousConfigs.2.2.json5"];

    private const string USER_FILE_HEADER = """
        //Your own settings for Geko's Better Progression. Updating the mod never touches this file, while config.json5 gets replaced
        //Look up options in config.json5 and copy here only the ones you want to change, inside of the same sections. For example:
        //
        //    "misc": {
        //        "craftMultipliers": {
        //            "time": 0.5
        //        }
        //    }
        //
        //To remove something from a section that lists items set it to null, for example "5c093ca986f7740a1867ab12": null
        //"presets" are groups of settings from the presets folder. You can pick more than one, later ones win over earlier ones, for example ["default", "Barter-only Flea"]. Your own settings always win over them
        """;

    /// <summary>The settings Load() ended up with, before anything is turned off by disableVibeCodedFeatures</summary>
    public JsonObject? Loaded { get; private set; }

    public GekoConfig Load()
    {
        var user = ReadFile(USER_FILE);

        if (ReadFile(MAIN_FILE) is { } main && !main.ContainsKey(VERSION)) user = ImportOldConfig(main, user);
        user ??= CreateUserFile();

        var presets = PresetsOf(user);
        var config = Compose(presets);
        foreach (string preset in presets.Where(preset => preset != DEFAULT_PRESET)) logger.Info($"Using preset \"{preset}\"");

        ApplyUser(config, user);
        Loaded = config;

        var result = Build(config);
        if (result.disableVibeCodedFeatures) logger.Info("Vibe-coded features are disabled");
        return result;
    }

    //Everything the player's own settings go on top of
    public JsonObject Compose(IEnumerable<string> presets) => Layers(presets)[^1].config;

    /// <summary>What the config looks like after each preset, starting from config.json5 on its own</summary>
    public List<(string preset, JsonObject config)> Layers(IEnumerable<string> presets)
    {
        var config = ReadMain();
        List<(string, JsonObject)> layers = [(DEFAULT_PRESET, config)];

        foreach (string preset in presets)
        {
            string? file = PresetFile(preset);
            if (file is null && preset == DEFAULT_PRESET) continue; //It doesn't change anything anyway
            if (file is null) throw Error($"There is no preset called \"{preset}\". Available ones: {string.Join(", ", AvailablePresets())}");

            config = (JsonObject)config.DeepClone();
            ApplyPreset(config, ReadFile(file)!, $"preset \"{preset}\"");
            layers.Add((preset, config));
        }

        return layers;
    }

    private void ApplyPreset(JsonObject config, JsonObject changes, string source)
    {
        //These are only up to the user
        foreach (string option in NOT_IN_PRESETS) changes.Remove(option);
        Apply(config, changes, source);
    }

    private JsonObject ReadMain()
    {
        var defaults = Parse(ReadEmbedded(MAIN_FILE), "the default config");
        if (ReadFile(MAIN_FILE) is not { } main) return defaults;

        MoveRenamed(main);
        ConfigMerger.Apply([], main, typeof(GekoConfig), name => WarnUnknown(name, MAIN_FILE));
        ConfigMerger.FillMissing(main, defaults, typeof(GekoConfig));

        //The one inside of the DLL only follows the source code after building it again
        if (!JsonNode.DeepEquals(main, defaults) && !ShippedFiles.IsSourceConfig(File.ReadAllText(Path.Combine(folder, MAIN_FILE))))
        {
            logger.Warning($"{MAIN_FILE} was edited. The changes work, but they will be lost when updating the mod. Move them to {USER_FILE} to keep them");
        }

        return main;
    }

    public JsonObject ReadUser() => ReadFile(USER_FILE) ?? new JsonObject();

    /// <summary>The presets that were picked. Ones that don't exist anymore are left out, they could have been renamed or deleted</summary>
    public List<string> PresetsOf(JsonObject user)
    {
        var picked = PresetNames(user[PRESETS] ?? ReadFile(MAIN_FILE)?[PRESETS] ?? new JsonArray(DEFAULT_PRESET));
        var missing = picked.Where(preset => preset != DEFAULT_PRESET && PresetFile(preset) is null).ToList();
        foreach (string preset in missing) logger.Warning($"There is no preset called \"{preset}\" anymore, so it's not in use. Available ones: {string.Join(", ", AvailablePresets())}");
        return picked.Except(missing).ToList();
    }

    public void ApplyUser(JsonObject config, JsonObject user) => Apply(config, user, USER_FILE);

    //Turns the settings into the config used by the mod, or fails if a value isn't valid
    public GekoConfig Build(JsonObject config)
    {
        try
        {
            var result = config.Deserialize<GekoConfig>(options)!;
            if (result.disableVibeCodedFeatures) result.TurnOffVibeCodedFeatures();
            return result;
        }
        catch (JsonException e)
        {
            throw Error($"The config has an invalid value at {e.Path}. Check {USER_FILE}, {MAIN_FILE} and the presets you are using");
        }
    }

    //The previous file is kept, it could have comments in it
    public void SaveUser(IEnumerable<string> presets, JsonObject changes)
    {
        var user = (JsonObject)changes.DeepClone();
        user.Remove(PRESETS);
        user.Insert(0, PRESETS, new JsonArray(presets.Select(preset => (JsonNode)preset).ToArray()));

        string path = Path.Combine(folder, USER_FILE);
        if (File.Exists(path)) File.Copy(path, Path.Combine(folder, USER_BACKUP), true);
        WriteUserFile(user);
    }

    public static string DefaultsText => ReadEmbedded(MAIN_FILE);

    private void Apply(JsonObject config, JsonObject changes, string source)
    {
        MoveRenamed(changes);
        ConfigMerger.Apply(config, changes, typeof(GekoConfig), name => WarnUnknown(name, source));
    }

    private void WarnUnknown(string name, string source)
    {
        logger.Warning($"\"{name}\" in {source} was ignored, it isn't an existing option or doesn't have a value");
    }

    private static void MoveRenamed(JsonObject changes)
    {
        foreach (var (from, to) in RENAMES) Rename(changes, from.Split('.'), to.Split('.'));

        if (changes["misc"] is not JsonObject misc) return;
        foreach (var (from, to) in FIR_SWITCHES)
        {
            if (misc[from] is not JsonValue value || !value.TryGetValue(out bool isRemoved)) continue;
            misc.Remove(from);
            if (misc["foundInRaid"] is not JsonObject rules) misc["foundInRaid"] = rules = new JsonObject();
            foreach (string rule in to) rules.TryAdd(rule, JsonValue.Create((isRemoved ? FirRule.notRequired : FirRule.leaveAsIs).ToString()));
        }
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

    private List<string> PresetNames(JsonNode presets)
    {
        try
        {
            return presets.Deserialize<List<string>>()!;
        }
        catch (JsonException)
        {
            throw Error($"\"{PRESETS}\" has to be a list of names, for example [\"Barter-only Flea\"]");
        }
    }

    //The ones made or imported by the player have their own folder, so that updates never touch them
    private string? PresetFile(string preset)
    {
        return new[] { PRESETS_FOLDER, USER_PRESETS_FOLDER }
            .Select(presets => Path.Combine(presets, preset + ".json5"))
            .FirstOrDefault(file => File.Exists(Path.Combine(folder, file)));
    }

    public List<string> AvailablePresets()
    {
        return new[] { PRESETS_FOLDER, USER_PRESETS_FOLDER }
            .Select(presets => Path.Combine(folder, presets))
            .Where(Directory.Exists)
            .SelectMany(path => Directory.GetFiles(path, "*.json5").Select(file => Path.GetFileNameWithoutExtension(file)).Order())
            .Distinct().ToList();
    }

    public bool IsUserPreset(string preset) => PresetFile(preset)?.StartsWith(USER_PRESETS_FOLDER) == true;

    /// <summary>The options that a preset sets, on their own</summary>
    public JsonObject ReadPreset(string preset)
    {
        var changes = ReadFile(PresetFile(preset) ?? throw Error($"There is no preset called \"{preset}\""))!;
        MoveRenamed(changes);
        foreach (string option in NOT_IN_PRESETS) changes.Remove(option);
        return changes;
    }

    /// <summary>Applies what changed between two configs to config.json5 or a preset, without touching the rest of the file</summary>
    public string ChangeFile(string file, JsonObject before, JsonObject after, Func<string, string?> nameOf)
    {
        string text = File.ReadAllText(Path.Combine(folder, file));
        var written = Parse(text, file);
        var wanted = ShippedFiles.Merge(written, before, after);
        string result = JsonText.Change(text, written, wanted, nameOf);
        if (!JsonNode.DeepEquals(Parse(result, file), wanted)) throw Error($"Couldn't change {file} without breaking it, edit it by hand");
        File.WriteAllText(Path.Combine(folder, file), result);
        return result;
    }

    public string PresetText(string preset) => PresetFile(preset) is { } file ? File.ReadAllText(Path.Combine(folder, file)) : "";

    //The comment at the top of the preset's file
    public string DescribePreset(string preset)
    {
        return string.Join("\n", PresetText(preset).Split('\n').Select(line => line.Trim()).TakeWhile(line => line.StartsWith("//")).Select(line => line[2..].Trim()));
    }

    /// <summary>Makes a preset out of settings that are complete, only what's different from config.json5 ends up in it</summary>
    public string CreatePreset(string name, string description, JsonObject settings)
    {
        var changes = ConfigMerger.Difference(ReadMain(), settings, typeof(GekoConfig));
        foreach (string option in NOT_IN_PRESETS) changes.Remove(option);

        return WritePreset(name, ToComment(description) + ToText(changes));
    }

    private static string ToComment(string description)
    {
        return string.Concat(description.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).Select(line => $"//{line}\n"));
    }

    /// <summary>Changes the name and description of a preset, by default only if it was made or imported by the player. If the user file mentions it, it does so by the new name afterwards</summary>
    public string EditPreset(string preset, string name, string description, bool evenIfShipped = false)
    {
        if (!IsUserPreset(preset) && !evenIfShipped) throw Error($"\"{preset}\" can't be changed, only presets made or imported by you can");
        name = CleanName(name, preset);
        if (preset == DEFAULT_PRESET && name != preset) throw Error("The default preset has to keep its name");

        string path = Path.Combine(folder, PresetFile(preset)!);
        string text = string.Join("\n", File.ReadAllText(path).Split('\n').SkipWhile(line => line.Trim().StartsWith("//")));
        File.WriteAllText(path, ToComment(description) + text);
        if (name == preset) return name;

        //Has to be read before the old name is gone
        var user = ReadUser();
        var presets = PresetsOf(user);
        string renamed = Path.Combine(Path.GetDirectoryName(path)!, name + ".json5");
        File.Move(path, renamed);
        try
        {
            if (presets.Contains(preset)) SaveUser(presets.Select(other => other == preset ? name : other), user);
        }
        catch
        {
            //The preset wouldn't be in use anymore if the user file still had its old name
            File.Move(renamed, path);
            throw;
        }
        return name;
    }

    /// <summary>Adds a preset that came from somewhere else, but only if it can be used</summary>
    public string ImportPreset(string name, string text)
    {
        var config = ReadMain();
        ApplyPreset(config, Parse(text, $"\"{name}\""), $"preset \"{name}\"");
        Build(config);
        return WritePreset(name, text);
    }

    private string WritePreset(string name, string text)
    {
        name = CleanName(name);
        Directory.CreateDirectory(Path.Combine(folder, USER_PRESETS_FOLDER));
        File.WriteAllText(Path.Combine(folder, USER_PRESETS_FOLDER, name + ".json5"), text);
        return name;
    }

    //Fails if the name can't be used or is already taken by a preset other than the given one
    private string CleanName(string name, string? except = null)
    {
        name = new string(name.Trim().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_').Take(60).ToArray()).Trim();
        if (name.Length == 0) throw Error("The preset needs a name made of letters or numbers");
        if (AvailablePresets().Where(preset => preset != except).Contains(name, StringComparer.OrdinalIgnoreCase)) throw Error($"There already is a preset called \"{name}\"");
        return name;
    }

    public void DeletePreset(string preset)
    {
        if (IsUserPreset(preset)) File.Delete(Path.Combine(folder, PresetFile(preset)!));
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
        File.WriteAllText(Path.Combine(folder, USER_FILE), USER_FILE_HEADER + "\n" + ToText(user));
    }

    private static string ToText(JsonObject settings)
    {
        return settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true, IndentSize = 4, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
    }

    //Versions up to 2.2.2 had everything in config.json5. Only the options that are different from what those versions came with
    //were changed by the player, all the others should follow the new defaults
    private JsonObject ImportOldConfig(JsonObject old, JsonObject? user)
    {
        if (user is not null && user.Any(option => option.Key != PRESETS))
        {
            throw Error($"{MAIN_FILE} is from an old version of the mod, but {USER_FILE} already has settings in it. Remove one of the two");
        }

        MoveRenamed(old);
        var changes = PREVIOUS_CONFIGS
            .Select(name =>
            {
                var defaults = Parse(ReadEmbedded(name), name);
                MoveRenamed(defaults);
                return ConfigMerger.Difference(defaults, old, typeof(GekoConfig));
            })
            .MinBy(difference => difference.Count == 0 ? 0 : ConfigMerger.Count(difference))!;

        int count = changes.Count == 0 ? 0 : ConfigMerger.Count(changes);
        changes.Insert(0, PRESETS, user?[PRESETS]?.DeepClone() ?? new JsonArray(DEFAULT_PRESET));

        //The old file is only moved away once its settings are safe
        WriteUserFile(changes);
        string main = Path.Combine(folder, MAIN_FILE);
        string backup = Path.Combine(folder, OLD_FILE);
        for (int i = 2; File.Exists(backup); i++) backup = Path.Combine(folder, $"config.old{i}.json5");
        File.Move(main, backup);
        File.WriteAllText(main, DefaultsText);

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

    public static string ReadEmbedded(string name)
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
