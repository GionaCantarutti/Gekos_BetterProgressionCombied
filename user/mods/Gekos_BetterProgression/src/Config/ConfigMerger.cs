using System.Collections;
using System.Text.Json.Nodes;

namespace GekosBetterProgression;

/// <summary>
/// Marks something that is used in lists where every entry is about a different thing, such as one entry per caliber.
/// Those lists get merged entry by entry, any other list is replaced as a whole
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class ListKeyAttribute(string key) : Attribute
{
    public string Key { get; } = key;
}

/// <summary>
/// Applies changes on top of a config and works out the changes between two configs.
/// Follows the types of the config, because in JSON a section with fixed options looks the same as a dictionary the user can add things to
/// </summary>
public static class ConfigMerger
{
    //In a list with keys this takes away an entry: { "caliber": "Caliber12g", "remove": true }. In dictionaries setting the value to null does
    private const string REMOVE = "remove";

    //Options that don't exist get reported and ignored
    public static void Apply(JsonObject config, JsonObject changes, Type type, Action<string> reportUnknown, string path = "")
    {
        bool isDictionary = IsDictionary(type);

        foreach (var (name, value) in changes)
        {
            string fullName = path + name;
            Type? valueType = TypeOf(type, name);

            if (valueType is null || (value is null && !isDictionary))
            {
                reportUnknown(fullName);
            }
            else if (value is null)
            {
                config.Remove(name);
            }
            else if (value is JsonObject section && config[name] is JsonObject current)
            {
                Apply(current, section, valueType, reportUnknown, fullName + ".");
            }
            else if (value is JsonArray list && config[name] is JsonArray currentList && ListKey(valueType) is { } key)
            {
                ApplyList(currentList, list, key, ElementType(valueType)!, reportUnknown, fullName + ".");
            }
            else
            {
                config[name] = value.DeepClone();
            }
        }
    }

    private static void ApplyList(JsonArray config, JsonArray changes, string key, Type type, Action<string> reportUnknown, string path)
    {
        foreach (var entry in changes)
        {
            if (entry is not JsonObject change || change[key] is not { } id)
            {
                reportUnknown($"{path}(entry without \"{key}\")");
                continue;
            }

            var current = config.OfType<JsonObject>().FirstOrDefault(e => JsonNode.DeepEquals(e[key], id));

            if (change[REMOVE] is JsonValue remove && remove.TryGetValue(out bool removed) && removed)
            {
                if (current is not null) config.Remove(current);
            }
            else if (current is not null)
            {
                Apply(current, change, type, reportUnknown, $"{path}{id}.");
            }
            else
            {
                config.Add(change.DeepClone());
            }
        }
    }

    //The changes that turn one config into the other. Options that don't exist anymore are left out
    public static JsonObject Difference(JsonObject from, JsonObject to, Type type)
    {
        var changes = new JsonObject();

        foreach (var (name, value) in to)
        {
            if (TypeOf(type, name) is not { } valueType || value is null || JsonNode.DeepEquals(from[name], value)) continue;

            if (value is JsonObject section && from[name] is JsonObject previous)
            {
                var inner = Difference(previous, section, valueType);
                if (inner.Count > 0) changes[name] = inner;
            }
            else if (value is JsonArray list && from[name] is JsonArray previousList && ListKey(valueType) is { } key)
            {
                var inner = ListDifference(previousList, list, key, ElementType(valueType)!);
                if (inner.Count > 0) changes[name] = inner;
            }
            else
            {
                changes[name] = value.DeepClone();
            }
        }

        if (IsDictionary(type))
        {
            foreach (var (name, _) in from)
            {
                if (!to.ContainsKey(name)) changes[name] = null;
            }
        }

        return changes;
    }

    private static JsonArray ListDifference(JsonArray from, JsonArray to, string key, Type type)
    {
        var changes = new JsonArray();
        var before = ByKey(from, key);
        var after = ByKey(to, key);

        foreach (var (id, entry) in after)
        {
            if (!before.TryGetValue(id, out var previous))
            {
                changes.Add(entry.DeepClone());
                continue;
            }

            var inner = Difference(previous, entry, type);
            if (inner.Count == 0) continue;

            inner.Insert(0, key, entry[key]!.DeepClone());
            changes.Add(inner);
        }

        foreach (var (id, entry) in before)
        {
            if (!after.ContainsKey(id)) changes.Add(new JsonObject { [key] = entry[key]!.DeepClone(), [REMOVE] = true });
        }

        return changes;
    }

    //When something is listed twice the last one counts, just like it does for the rest of the mod
    private static Dictionary<string, JsonObject> ByKey(JsonArray list, string key)
    {
        var result = new Dictionary<string, JsonObject>();
        foreach (var entry in list.OfType<JsonObject>())
        {
            if (entry[key] is { } id) result[id.ToString()] = entry;
        }
        return result;
    }

    //Adds the options that a config doesn't mention. Dictionaries are left alone, leaving something out of those is a choice
    public static void FillMissing(JsonObject config, JsonObject defaults, Type type)
    {
        if (IsDictionary(type)) return;

        foreach (var (name, value) in defaults)
        {
            if (config[name] is null)
            {
                config[name] = value?.DeepClone();
            }
            else if (config[name] is JsonObject section && value is JsonObject defaultSection && TypeOf(type, name) is { } valueType)
            {
                FillMissing(section, defaultSection, valueType);
            }
        }
    }

    public static int Count(JsonObject changes) => changes.Sum(entry => CountOption(entry.Value));

    public static int CountOption(JsonNode? change) => change is JsonObject { Count: > 0 } section ? Count(section) : 1;

    private static bool IsDictionary(Type type) => typeof(IDictionary).IsAssignableFrom(type);

    private static Type? TypeOf(Type type, string name)
    {
        return IsDictionary(type) ? type.GetGenericArguments()[1] : type.GetProperty(name)?.PropertyType;
    }

    private static Type? ElementType(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
    }

    private static string? ListKey(Type type)
    {
        return ElementType(type)?.GetCustomAttributes(typeof(ListKeyAttribute), false).Cast<ListKeyAttribute>().FirstOrDefault()?.Key;
    }
}
