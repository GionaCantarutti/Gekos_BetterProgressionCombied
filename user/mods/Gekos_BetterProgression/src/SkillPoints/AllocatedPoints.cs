using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;

namespace GekosBetterProgression.SkillPoints;

/// <summary>
/// The skill points that characters put into their skills. Those only exist in the client, which tells the server about them, because discounts, crafts,
/// repairs and a lot more are worked out by the server. The levels saved in the profile itself stay as they are
/// </summary>
[Injectable(InjectionType.Singleton)]
public class AllocatedPoints(Context context, SaveServer saves)
{
    private const string ALLOCATED = "gekosBetterProgressionAllocatedPoints";
    private const double ELITE = 5100;

    private record Saved(string character, Dictionary<string, int> points);

    //By ID of the character, points don't carry over to the next one
    private static readonly ConcurrentDictionary<string, Dictionary<SkillTypes, int>> known = new();

    public static bool IsEnabled(GekoConfig config) => config.skillChanges.enable && config.skillChanges.skillPointsSystem.enable;

    public void Set(MongoId session, Dictionary<string, int> points)
    {
        if (!IsEnabled(context.config) || !saves.ProfileExists(session)) return;

        var profile = saves.GetProfile(session);
        if (profile.SptData is null || profile.CharacterData?.PmcData?.Id?.ToString() is not { } character) return;

        profile.SptData.ExtensionData ??= [];
        profile.SptData.ExtensionData[ALLOCATED] = new Saved(character, points);
        Remember(character, points);
    }

    public static void Load(SptProfile profile)
    {
        if (profile.SptData?.ExtensionData?.TryGetValue(ALLOCATED, out var raw) != true || raw is null) return;
        var saved = raw as Saved ?? JsonSerializer.Deserialize<Saved>(raw is JsonElement json ? json.GetRawText() : raw.ToString()!);
        if (saved?.points is not null) Remember(saved.character, saved.points);
    }

    private static void Remember(string character, Dictionary<string, int> points)
    {
        //Skills of other mods that the server doesn't know aren't used by it either
        known[character] = points.Where(skill => skill.Value > 0 && Enum.TryParse<SkillTypes>(skill.Key, out _)).ToDictionary(skill => Enum.Parse<SkillTypes>(skill.Key), skill => skill.Value);
    }

    /// <summary>The same character with the levels it has in the game. Only meant for reading</summary>
    public static PmcData With(PmcData pmc)
    {
        if (pmc?.Skills?.Common is not { } skills || pmc.Id?.ToString() is not { } character || !known.TryGetValue(character, out var points) || points.Count == 0) return pmc!;

        var levels = skills.Select(skill => points.TryGetValue(skill.Id, out int added) ? skill with { Progress = Math.Min(ELITE, skill.Progress + 100 * added) } : skill).ToList();
        levels.AddRange(points.Where(skill => levels.All(known => known.Id != skill.Key)).Select(skill => new CommonSkill { Id = skill.Key, Progress = Math.Min(ELITE, 100 * skill.Value) }));
        return pmc with { Skills = pmc.Skills with { Common = levels } };
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 1001)]
public class AllocatedPointsLoader(Context context, Loading.KnownMods mods) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized || !AllocatedPoints.IsEnabled(context.config)) return Task.CompletedTask;

        try
        {
            new SkillLevelPatch().Enable();
            new EliteLevelPatch().Enable();
            new EliteSlotsPatch().Enable();
        }
        catch (Exception e)
        {
            context.logger.Error($"The server won't count skill points, because this version of SPT works differently than expected: {e.Message}. Everything else works as usual");
        }

        if (context.config.otherMods.skillsExtended.countSkillPoints && mods.SkillsExtended is { } skillsExtended) AddSkillsExtended(skillsExtended.Assemblies);
        return Task.CompletedTask;
    }

    private void AddSkillsExtended(IEnumerable<Assembly> assemblies)
    {
        try
        {
            SkillsExtendedLevelPatch.Target = assemblies.Select(assembly => assembly.GetType("SkillsExtended.Utils.SkillUtil")).OfType<Type>().FirstOrDefault()?.GetMethod("TryGetSkillLevel")
                ?? throw new Exception("its levels are read in another way");
            SkillsExtendedLevelPatch.Profiles = context.profileHelper;
            new SkillsExtendedLevelPatch().Enable();
        }
        catch (Exception e)
        {
            context.logger.Error($"Skill points won't count for what Skills Extended does on the server, because this version of it works differently than expected: {e.Message}");
        }
    }
}

[Injectable]
public class AllocatedPointsProfileLoader(Context context) : SaveLoadRouter
{
    protected override IEnumerable<HandledRoute> GetHandledRoutes() => [new HandledRoute("gekos-allocated-points", false)];

    protected override SptProfile HandleLoadInternal(SptProfile profile)
    {
        try
        {
            AllocatedPoints.Load(profile);
        }
        catch (Exception e)
        {
            //The game sends them again as soon as it starts
            if (context.IsInitialized) context.logger.Warning($"Couldn't read the skill points of a profile: {e.Message}");
        }
        return profile;
    }
}

public class SkillLevelPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(ProfileExtensions).GetMethod(nameof(ProfileExtensions.GetSkillFromProfile))!;

    [PatchPrefix]
    static void Prefix(ref PmcData __0) => __0 = AllocatedPoints.With(__0);
}

public class EliteLevelPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(ProfileHelper).GetMethod(nameof(ProfileHelper.HasEliteSkillLevel))!;

    [PatchPrefix]
    static void Prefix(ref PmcData __1) => __1 = AllocatedPoints.With(__1);
}

//More room for fuel and filters. The character is only used to look up its level here
public class EliteSlotsPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(HideoutHelper).GetMethod(nameof(HideoutHelper.UpdateAreaSlots))!;

    [PatchPrefix]
    static void Prefix(ref PmcData __0) => __0 = AllocatedPoints.With(__0);
}

public class SkillsExtendedLevelPatch : AbstractPatch
{
    public static MethodBase Target = null!;
    public static ProfileHelper Profiles = null!;

    protected override MethodBase GetTargetMethod() => Target;

    [PatchPostfix]
    static void Postfix(MongoId __0, SkillTypes __1, ref int __2, ref bool __result)
    {
        if (Profiles.GetPmcProfile(__0) is not { } pmc || AllocatedPoints.With(pmc).Skills?.Common?.FirstOrDefault(skill => skill.Id == __1) is not { } skill) return;
        __2 = (int)(skill.Progress / 100);
        __result = true;
    }
}
