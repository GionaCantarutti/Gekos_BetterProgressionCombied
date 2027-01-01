using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace GekosBetterProgression.Changes;

/// <summary>
/// The Athletics skill itself is made by the client. The server has to give it a name and existing characters their first levels
/// </summary>
public class AthleticsChanges
{
    //New skills and bonuses have to take over IDs that the game knows but doesn't use. Has to match AthleticsSkill.cs in the client
    private const SkillTypes ATHLETICS = SkillTypes.Taskperformance;

    private static readonly Dictionary<string, string> texts = new()
    {
        ["Taskperformance"] = "Athletics",
        ["TaskperformanceDescription"] = "Athletics allows you to walk and sprint faster, jump higher and keep better control of your movements under the weight of your gear.",
        ["TaskperformanceLevelingUpDescription"] = "The Athletics skill is improved by getting further and further away from where you started the raid, by moving to new positions while under fire, and by vaulting and climbing over obstacles.",
        ["MetabolismPhysicsForget2"] = "Reduces inertia by [{0:0.#%}]",
        ["PerceptionFov"] = "No inertia while you're not overweight. Past that point it gradually comes back"
    };

    //Only for English, the other languages keep the description of the game
    private const string STRENGTH_DESCRIPTION = "Increasing strength allows you to hit harder, throw farther, and carry more weight.";

    public static bool IsEnabled(GekoConfig config) => config.skillChanges.enable && config.skillChanges.athletics.enable;

    public static bool Apply(Context context)
    {
        foreach (var (language, texts) in context.tables.Locales.Global)
        {
            texts.AddTransformer(locale =>
            {
                if (locale is null) return locale;

                foreach (var (key, text) in AthleticsChanges.texts) locale[key] = text;
                if (language == "en") locale["StrengthDescription"] = STRENGTH_DESCRIPTION;

                return locale;
            });
        }

        //Some of the starting profiles come with levels in Strength
        foreach (var edition in context.tables.Templates.Profiles.Values)
        {
            StartFromStrength(edition.Usec?.Character?.Skills);
            StartFromStrength(edition.Bear?.Character?.Skills);
        }

        return true;
    }

    /// <summary>
    /// Speed and jump height used to come from Strength, so nobody should get slower when the two are split.
    /// Does nothing once there's any progress in Athletics
    /// </summary>
    public static bool StartFromStrength(Skills? skills)
    {
        var strength = skills?.Common?.FirstOrDefault(skill => skill.Id == SkillTypes.Strength);
        if (strength is null || strength.Progress <= 0) return false;

        var athletics = skills!.Common!.FirstOrDefault(skill => skill.Id == ATHLETICS);
        if (athletics?.Progress > 0) return false;

        skills.Common = skills.Common!
            .Where(skill => skill.Id != ATHLETICS)
            .Append(new CommonSkill { Id = ATHLETICS, Progress = strength.Progress, LastAccess = strength.LastAccess })
            .ToList();
        return true;
    }

    /// <summary>Season modifiers don't know about Athletics. Whatever they do to Strength, they also do to Athletics</summary>
    public static void AddToModifiers(SeasonTable seasons)
    {
        var skillLists = (seasons.Perks.Common ?? []).Concat(seasons.Perks.Personal ?? [])
            .SelectMany(modifier => modifier.Effects ?? [])
            .Select(effect => effect.SkillIds);

        foreach (var skills in skillLists)
        {
            if (skills is not null && skills.Contains(nameof(SkillTypes.Strength)) && !skills.Contains(ATHLETICS.ToString())) skills.Add(ATHLETICS.ToString());
        }
    }
}

/// <summary>
/// Has to run after Seasonal Character, that's when its season files have been read
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 2)]
public class AthleticsModifierLoader(Context context, SeasonTable seasons) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (context.IsInitialized && AthleticsChanges.IsEnabled(context.config)) AthleticsChanges.AddToModifiers(seasons);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Runs on every profile that the server loads
/// </summary>
[Injectable]
public class AthleticsProfileLoader(Context context) : SaveLoadRouter
{
    protected override IEnumerable<HandledRoute> GetHandledRoutes() => [new HandledRoute("gekos-athletics", false)];

    protected override SptProfile HandleLoadInternal(SptProfile profile)
    {
        if (!context.IsInitialized || !AthleticsChanges.IsEnabled(context.config)) return profile;

        if (AthleticsChanges.StartFromStrength(profile.CharacterData?.PmcData?.Skills))
        {
            context.logger.Info("Athletics now has as much progress as Strength in one of the profiles");
        }
        if (context.config.skillChanges.athletics.affectsPlayerScav) AthleticsChanges.StartFromStrength(profile.CharacterData?.ScavData?.Skills);
        return profile;
    }
}
