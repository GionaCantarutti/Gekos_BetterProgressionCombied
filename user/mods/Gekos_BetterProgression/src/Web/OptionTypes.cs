using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;

namespace GekosBetterProgression.Web;

public enum OptionShape { Switch, Number, Text, Section, Dictionary, List }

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

    //Arrays of numbers are pairs such as the two ends of a range or the size of a container, those always have two values
    public static bool IsPair(Type type) => type == typeof(int[]) || type == typeof(double[]);

    public static JsonNode? NewValue(Type type)
    {
        switch (ShapeOf(type))
        {
            case OptionShape.Switch: return JsonValue.Create(false);
            case OptionShape.Number: return JsonValue.Create(0);
            case OptionShape.Text: return JsonValue.Create("");
            case OptionShape.Dictionary: return new JsonObject();
            case OptionShape.List: return IsPair(type) ? new JsonArray(1, 1) : new JsonArray();
            default:
                var section = new JsonObject();
                foreach (var option in OptionsOf(type)) section[option.Name] = NewValue(option.PropertyType);
                return section;
        }
    }
}
