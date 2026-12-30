using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace GekosBetterProgression.Web;

public record CompanionMod(string Name, string TextId, string Link, Func<string, bool> Is);

/// <summary>
/// Mods that this one works together with, but doesn't need
/// </summary>
[Injectable(InjectionType.Singleton)]
public class CompanionMods(IReadOnlyList<SptMod> mods)
{
    public static readonly CompanionMod SeasonalCharacter = new("Seasonal Character", "mods.seasonalCharacter",
        "https://sp-mod.com/mod/3674/seasonal-character", text => text.Contains("seasonalcharacter"));

    private static readonly CompanionMod[] ALL =
    [
        SeasonalCharacter,
        new("Season Backport", "mods.seasonBackport", "https://github.com/SP-Tushonka/SeasonBackport", text => text.Contains("seasonbackport")),
        new("Bosses Have Lega Medals", "mods.legaMedals", "https://sp-mod.com/mod/1539/bosses-have-lega-medals", text => text.Contains("legamedal")),
        new("RefExtraQuests", "mods.refExtraQuests", "https://sp-mod.com/mod/3307/refextraquests-arena-quest-rework-16-languages", text => text.Contains("refextraquests"))
    ];

    //Their IDs could change, what they're called is just as good for a hint
    private readonly List<string> installed = mods.Select(mod => new string($"{mod.ModMetadata.ModGuid} {mod.ModMetadata.Name}".Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant()).ToList();

    public List<CompanionMod> Missing => ALL.Where(mod => !installed.Any(mod.Is)).ToList();

    public bool Has(CompanionMod mod) => installed.Any(mod.Is);
}
