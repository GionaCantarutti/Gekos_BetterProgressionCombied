using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace GekosBetterProgression.Loading;

/// <summary>
/// Mods that change the same things as this one, by their ID
/// </summary>
[Injectable(InjectionType.Singleton)]
public class KnownMods(IReadOnlyList<SptMod> mods)
{
    private const string SVM = "fika.ghostfenixx.svm";
    private const string BETTER_FLEA = "com.fums.betterflea";
    private const string SKILLS_EXTENDED = "com.cj.skillsextended";
    private const string CLASSIC_MOVEMENT = "com.boogle.classicmovement";

    public bool HasSvm => Find(SVM) is not null;
    public bool HasBetterFlea => Find(BETTER_FLEA) is not null;
    public bool HasClassicMovement => Find(CLASSIC_MOVEMENT) is not null;
    public SptMod? SkillsExtended => Find(SKILLS_EXTENDED);

    //SVM isn't a part of FIKA, even though its ID makes it look like it
    public bool HasFika => mods.Any(mod => mod.ModMetadata.ModGuid is var id && id != SVM && id.Contains("fika", StringComparison.OrdinalIgnoreCase));

    private SptMod? Find(string id) => mods.FirstOrDefault(mod => mod.ModMetadata.ModGuid == id);
}
