using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace GekosBetterProgression;

/// <summary>
/// The dev mode of the settings page: changes the defaults and the presets that come with the mod, in its source code.
/// Only exists in Debug builds. Release builds, which are the ones that get shipped, don't know about the source code and never look for it
/// </summary>
public static class ShippedFiles
{
#if DEBUG
    private static readonly string[] SOURCE_FILES = ["GekosBetterProgression.csproj", ConfigLoader.MAIN_FILE, ConfigLoader.PRESETS_FOLDER];

    /// <summary>The folder with the source code, null if there's no dev mode</summary>
    public static string? Source { get; } = FindSource();

    //The compiler fills in where this file was
    private static string? FindSource([CallerFilePath] string thisFile = "")
    {
        string? folder = Path.GetDirectoryName(Path.GetDirectoryName(thisFile));
        return folder is not null && Path.IsPathFullyQualified(folder) && SOURCE_FILES.All(file => Path.Exists(Path.Combine(folder, file))) ? folder : null;
    }
#else
    /// <summary>The folder with the source code, null if there's no dev mode</summary>
    public static string? Source => null;
#endif

    /// <summary>A file of the source code, null if there's no dev mode</summary>
    public static string? Read(string file) => Source is not null && File.Exists(Path.Combine(Source, file)) ? File.ReadAllText(Path.Combine(Source, file)) : null;

    public static void Write(string file, string text) => File.WriteAllText(Path.Combine(Source ?? throw new InvalidOperationException("This build of the mod has no dev mode"), file), text);

    /// <summary>If this is what config.json5 looks like in the source code</summary>
    public static bool IsSourceConfig(string text) => Source is not null && File.ReadAllText(Path.Combine(Source, ConfigLoader.MAIN_FILE)) == text;

    /// <summary>
    /// Applies what changed between two configs to one that's written by hand. Whatever didn't change stays as it was written,
    /// even if it's something the other two don't mention
    /// </summary>
    public static JsonObject Merge(JsonObject written, JsonObject before, JsonObject after)
    {
        var result = new JsonObject();
        foreach (string name in written.Concat(after).Select(option => option.Key).Distinct())
        {
            bool isWritten = written.TryGetPropertyValue(name, out var current);
            bool wasThere = before.TryGetPropertyValue(name, out var old);
            bool isThere = after.TryGetPropertyValue(name, out var changed);

            if (wasThere == isThere && JsonNode.DeepEquals(old, changed))
            {
                if (isWritten) result[name] = current?.DeepClone();
            }
            else if (current is JsonObject section && (old is JsonObject || !wasThere) && (changed is JsonObject || !isThere))
            {
                var merged = Merge(section, old as JsonObject ?? [], changed as JsonObject ?? []);
                if (isThere || merged.Count > 0) result[name] = merged;
            }
            else if (isThere)
            {
                result[name] = changed?.DeepClone();
            }
        }
        return result;
    }
}
