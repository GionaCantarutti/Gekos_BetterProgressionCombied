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

    //Names that can't be worked out from the name of the option
    private static readonly Dictionary<string, string> Titles = new()
    {
        ["disableVibeCodedFeatures"] = "Disable vibe-coded features",
        ["siccBuffs"] = "SICC buffs",
        ["algorithmicalRebalancing"] = "Trader rebalancing",
        ["overrideInitialStanding"] = "Starting trader standing",
        ["dev"] = "Troubleshooting"
    };

    private static readonly HashSet<string> Acronyms = ["xp", "gp", "gpu", "btc", "fir", "id", "sicc", "pmc"];

    //refBuysInGPCoins becomes "Ref buys in GP coins"
    public static string Title(string option)
    {
        if (Titles.TryGetValue(option, out var title)) return title;
        if (option.Length == 0 || !char.IsLower(option[0])) return option;

        var words = Words().Matches(option)
            .Select(word => Acronyms.Contains(word.Value.ToLowerInvariant()) ? word.Value.ToUpperInvariant() : word.Value.ToLowerInvariant());
        var text = string.Join(' ', words);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex Words();
}
