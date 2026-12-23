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
        ["secureContainerProgression"] = "Secure containers",
        ["fleaMarketChanges"] = "Flea market",
        ["hideoutBuildsChanges"] = "Hideout builds",
        ["stashProgression"] = "Stash",
        ["skillChanges"] = "Skills",
        ["refChanges"] = "Ref",
        ["bitcoinChanges"] = "Bitcoin",
        ["disableFleaMarket"] = "Disable the flea market",
        ["siccBuffs"] = "SICC buffs",
        ["algorithmicalRebalancing"] = "Trader rebalancing",
        ["overrideInitialStanding"] = "Starting trader standing",
        ["containerVariants"] = "Variants of containers",
        ["devideNicheByFiremode"] = "Separate niches by fire mode",
        ["devideNicheByCaliber"] = "Separate niches by caliber",
        ["devideNicheByBarterType"] = "Separate barters from purchases",
        ["devideNicheByQuestLock"] = "Separate quest locked offers",
        ["scoreRounding"] = "Score rounding",
        ["muteProgressOnServerLoad"] = "Hide the progress messages",
        ["showFullError"] = "Show full errors",
        ["logBartersAndQuestLocks"] = "List barter and quest locked offers",
        ["logAmmoLevels"] = "List the loyalty levels of ammo",
        ["logWeaponLevels"] = "List the loyalty levels of weapons",
        ["logMagazineLevels"] = "List the loyalty levels of magazines",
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
