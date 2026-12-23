using System.Text.Json;

namespace GekosBetterProgression.Web;

/// <summary>
/// Knows what things from other mods are called even when those mods aren't installed, see otherMods.json5
/// </summary>
public static class OtherMods
{
    private static readonly Dictionary<string, (string name, string mod)> known = Read();

    private static Dictionary<string, (string name, string mod)> Read()
    {
        var options = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var mods = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(ConfigLoader.ReadEmbedded("otherMods.json5"), options)!;
        return mods.SelectMany(mod => mod.Value.Select(thing => (id: thing.Key, name: thing.Value, mod: mod.Key))).ToDictionary(thing => thing.id, thing => (thing.name, thing.mod));
    }

    public static (string name, string mod)? Find(string id) => known.TryGetValue(id, out var found) ? found : null;
}
