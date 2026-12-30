using System.Text.RegularExpressions;

namespace GekosBetterProgression.Web;

/// <summary>
/// Small things shared by the parts of the settings page
/// </summary>
public static partial class SettingsUi
{
    public const string PAGE = "/gekos-better-progression";

    //Every option that disableVibeCodedFeatures turns off is marked with this in the comments of config.json5
    public const string VIBE_CODED = "Vibe-coded feature";

    private static readonly HashSet<string> Acronyms = ["xp", "gp", "gpu", "btc", "fir", "id", "sicc", "pmc"];

    //refBuysInGPCoins becomes "Ref buys in GP coins"
    public static string Title(string option)
    {
        return Texts.TitleOf(option) ?? Generated(option);
    }

    /// <summary>The name of an option. The same name can mean something else in another section</summary>
    public static string TitleOf(IReadOnlyList<string> path) => Texts.TitleOf(string.Join('.', path)) ?? Title(path[^1]);

    /// <summary>What an option is called if nobody gave it a name</summary>
    public static string Generated(string option)
    {
        if (option.Length == 0 || !char.IsLower(option[0])) return option;

        var words = Words().Matches(option)
            .Select(word => Acronyms.Contains(word.Value.ToLowerInvariant()) ? word.Value.ToUpperInvariant() : word.Value.ToLowerInvariant());
        var text = string.Join(' ', words);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>What an option does, without the line that only says that it's vibe-coded</summary>
    public static string WithoutMark(string doc) => doc.StartsWith(VIBE_CODED) ? string.Join('\n', doc.Split('\n').Skip(1)) : doc;

    public static string Describe(IdKind kind) => kind switch
    {
        IdKind.None => "text",
        IdKind.Item => "an item",
        IdKind.ItemCategory => "a category",
        IdKind.ItemOrCategory => "an item or category",
        IdKind.Offer => "an offer",
        _ => "a " + Title(char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..]).ToLowerInvariant()
    };

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex Words();
}
