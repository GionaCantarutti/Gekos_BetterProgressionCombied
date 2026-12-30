using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;

namespace GekosBetterProgression.Web;

public enum OptionShape { Switch, Number, Text, Choice, Section, Dictionary, List }

/// <summary>
/// Works out from the type of an option how it should be edited
/// </summary>
public static class OptionTypes
{
    public static OptionShape ShapeOf(Type type)
    {
        if (type == typeof(bool)) return OptionShape.Switch;
        if (type == typeof(int) || type == typeof(double)) return OptionShape.Number;
        if (type == typeof(string)) return OptionShape.Text;
        if (type.IsEnum) return OptionShape.Choice;
        if (typeof(IDictionary).IsAssignableFrom(type)) return OptionShape.Dictionary;
        if (typeof(IEnumerable).IsAssignableFrom(type)) return OptionShape.List;
        return OptionShape.Section;
    }

    public static Type ElementOf(Type type)
    {
        return type.IsArray ? type.GetElementType()! : type.GetGenericArguments()[^1];
    }

    //Presets have their own place in the page, and the version isn't meant to be changed
    public static IEnumerable<PropertyInfo> OptionsOf(Type section)
    {
        return section.GetProperties().Where(option => option.CanWrite && option.Name is not (nameof(GekoConfig.presets) or nameof(GekoConfig.configVersion)));
    }

    public static PropertyInfo? FeaturedIn(Type section) => OptionsOf(section).FirstOrDefault(option => option.GetCustomAttribute<FeaturedAttribute>() is not null);

    public static string TitleAround(PropertyInfo featured) => featured.GetCustomAttribute<FeaturedAttribute>()!.TitleOfTheRest;

    public static PropertyInfo OptionAt(IEnumerable<string> path)
    {
        var type = typeof(GekoConfig);
        PropertyInfo? option = null;
        foreach (string name in path)
        {
            option = type.GetProperty(name)!;
            type = option.PropertyType;
        }
        return option!;
    }

    /// <summary>If it's an option of its own and not part of the entries of a list</summary>
    public static bool IsOption(IEnumerable<string> path)
    {
        var type = typeof(GekoConfig);
        foreach (string name in path)
        {
            if (ShapeOf(type) != OptionShape.Section || type.GetProperty(name) is not { } option) return false;
            type = option.PropertyType;
        }
        return true;
    }

    /// <summary>Everything that has a name on the page: options, what the entries of lists are made of and the choices of an option</summary>
    public static IEnumerable<string[]> Titled() => Titled(typeof(GekoConfig), []).DistinctBy(path => string.Join('.', path));

    private static IEnumerable<string[]> Titled(Type type, string[] above)
    {
        foreach (var option in section(type))
        {
            string[] path = [.. above, option.Name];
            yield return path;

            var inner = option.PropertyType;
            while (ShapeOf(inner) is OptionShape.List or OptionShape.Dictionary) inner = ElementOf(inner);
            if (inner.IsEnum) foreach (string choice in Enum.GetNames(inner)) yield return [choice];
            if (ShapeOf(inner) == OptionShape.Section) foreach (var found in Titled(inner, path)) yield return found;
        }

        static IEnumerable<PropertyInfo> section(Type type) => OptionsOf(type).Where(option => option.Name != "enable");
    }

    public static IdKind KindOf(PropertyInfo? option) => option?.GetCustomAttribute<IdsAttribute>()?.Kind ?? IdKind.None;
    public static IdKind ValueKindOf(PropertyInfo? option) => option?.GetCustomAttribute<IdsAttribute>()?.Values ?? IdKind.None;

    //Arrays of numbers are pairs such as the two ends of a range or the size of a container, those always have two values
    public static bool IsPair(Type type) => type == typeof(int[]) || type == typeof(double[]);

    public static JsonNode? NewValue(Type type)
    {
        switch (ShapeOf(type))
        {
            case OptionShape.Switch: return JsonValue.Create(false);
            case OptionShape.Number: return JsonValue.Create(0);
            case OptionShape.Text: return JsonValue.Create("");
            case OptionShape.Choice: return JsonValue.Create(Enum.GetNames(type)[0]);
            case OptionShape.Dictionary: return new JsonObject();
            case OptionShape.List: return IsPair(type) ? new JsonArray(1, 1) : type == typeof(int[][]) ? new JsonArray(new JsonArray(1, 1)) : new JsonArray();
            default:
                var section = new JsonObject();
                foreach (var option in OptionsOf(type)) section[option.Name] = NewValue(option.PropertyType);
                return section;
        }
    }

    /// <summary>Everything in the settings that refers to something in the game</summary>
    public static IEnumerable<(string[] path, IdKind kind, string id)> Ids(JsonObject settings) => Ids(settings, typeof(GekoConfig), null, []);

    private static IEnumerable<(string[] path, IdKind kind, string id)> Ids(JsonNode? node, Type type, PropertyInfo? option, string[] path)
    {
        switch (node)
        {
            case JsonObject dictionary when ShapeOf(type) == OptionShape.Dictionary:
                foreach (var (key, value) in dictionary)
                {
                    if (KindOf(option) != IdKind.None) yield return (path, KindOf(option), key);
                    if (ValueKindOf(option) == IdKind.None || value is not JsonArray ids) continue;
                    foreach (var id in ids) yield return (path, ValueKindOf(option), id?.ToString() ?? "");
                }
                break;

            case JsonObject section:
                foreach (var inner in OptionsOf(type))
                {
                    foreach (var found in Ids(section[inner.Name], inner.PropertyType, inner, [.. path, inner.Name])) yield return found;
                }
                break;

            case JsonArray list:
                foreach (var entry in list)
                {
                    //What's inside of a list is found through the list itself
                    foreach (var (_, kind, id) in Ids(entry, ElementOf(type), option, path)) yield return (path, kind, id);
                }
                break;

            case not null when type == typeof(string) && KindOf(option) != IdKind.None:
                yield return (path, KindOf(option), node.ToString());
                break;
        }
    }
}
