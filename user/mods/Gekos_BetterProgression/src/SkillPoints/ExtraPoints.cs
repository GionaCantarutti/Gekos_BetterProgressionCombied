using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;

namespace GekosBetterProgression.SkillPoints;

/// <summary>
/// Skill points that don't come from levels. The ones from coins are written down when they're used and start over with a new character,
/// the ones from achievements are counted each time, so they stay as long as the achievements do
/// </summary>
[Injectable(InjectionType.Singleton)]
public class ExtraPoints(Context context, SaveServer saves)
{
    private const string FROM_COINS = "gekosBetterProgressionCoinPoints";

    public int Of(MongoId session)
    {
        if (!SkillCoins.IsEnabled(context.config) || !saves.ProfileExists(session)) return 0;

        var profile = saves.GetProfile(session);
        return FromCoins(profile) + FromAchievements(profile.CharacterData?.PmcData);
    }

    private static int FromCoins(SptProfile profile)
    {
        return profile.SptData?.ExtensionData?.TryGetValue(FROM_COINS, out var points) == true && int.TryParse(points?.ToString(), out int known) ? known : 0;
    }

    public static void AddFromCoin(SptProfile profile, int points)
    {
        int total = FromCoins(profile) + points;
        profile.SptData!.ExtensionData ??= [];
        profile.SptData.ExtensionData[FROM_COINS] = total;
    }

    private int FromAchievements(PmcData? pmc)
    {
        var rarities = context.config.skillChanges.skillPointSources.achievements;
        if (!rarities.enable || pmc?.Achievements is not { } earned) return 0;

        //Prestiges give one too, but those aren't something extra to go for
        return context.tables.Templates.Achievements
            .Where(achievement => earned.ContainsKey(achievement.Id) && !PrestigeHelper.PrestigeLevelAchievements.Contains(achievement.Id))
            .Sum(achievement => achievement.Rarity.ToLowerInvariant() switch
            {
                "common" => rarities.common,
                "rare" => rarities.rare,
                "legendary" => rarities.legendary,
                _ => 0
            });
    }
}
