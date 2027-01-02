using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace GekosBetterProgression.Web;

public record CompanionMod(string Name, string TextId, string? Link, string? GitHub, Func<string, bool> Is);

/// <summary>
/// Mods that this one works together with, but doesn't need
/// </summary>
[Injectable(InjectionType.Singleton)]
public class CompanionMods(IReadOnlyList<SptMod> mods)
{
    public static readonly CompanionMod SeasonalCharacter = new("Seasonal Character", "mods.seasonalCharacter",
        "https://sp-mod.com/mod/3674/seasonal-character", "https://github.com/HomelessGinger/SeasonalCharacter_SPT", text => text.Contains("seasonalcharacter"));

    private static readonly CompanionMod[] ALL =
    [
        SeasonalCharacter,
        new("Season Backport", "mods.seasonBackport", null, "https://github.com/SP-Tushonka/SeasonBackport", text => text.Contains("seasonbackport")),
        new("Bosses Have Lega Medals", "mods.legaMedals", "https://sp-mod.com/mod/1539/bosses-have-lega-medals", "https://github.com/acidphantasm/bosseshavelegamedals-csharp", text => text.Contains("legamedal")),
        new("RefExtraQuests", "mods.refExtraQuests", "https://sp-mod.com/mod/3307/refextraquests-arena-quest-rework-16-languages", "https://github.com/PraED-lab/RefExtraQuests", text => text.Contains("refextraquests"))
    ];

    /// <summary>Mods that change the same things as this one, or that it has options for</summary>
    public static readonly CompanionMod[] Known =
    [
        new("SVM", "knownMods.svm", "https://sp-mod.com/mod/236/server-value-modifier-svm", "https://github.com/GhostFenixx", text => text.Contains("ghostfenixxsvm")),
        new("Better Flea", "knownMods.betterFlea", "https://sp-mod.com/mod/3177/better-flea", "https://github.com/MrFums/BetterFlea", text => text.Contains("betterflea")),
        new("Skills Extended", "knownMods.skillsExtended", "https://sp-mod.com/mod/2383/skills-extended", "https://github.com/CJ-SPT/Skills-Extended", text => text.Contains("skillsextended")),
        new("Classic Movement", "knownMods.classicMovement", "https://sp-mod.com/mod/1860/classic-movement", null, text => text.Contains("classicmovement")),
        new("Geko's Better Malfunctions", "knownMods.betterMalfunctions", null, "https://github.com/GionaCantarutti/Gekos_Better_Malfunctions", text => text.Contains("bettermalfunctions")),
        SeasonalCharacter
    ];

    //Their IDs could change, what they're called is just as good for a hint
    private readonly List<string> installed = mods.Select(mod => new string($"{mod.ModMetadata.ModGuid} {mod.ModMetadata.Name}".Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant()).ToList();

    public List<CompanionMod> Missing => ALL.Where(mod => !installed.Any(mod.Is)).ToList();

    public bool Has(CompanionMod mod) => installed.Any(mod.Is);
}
