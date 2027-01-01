using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Eft.Seasons;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;

namespace GekosBetterProgression.Seasons;

/// <summary>How the skill points of a character differ from the usual ones</summary>
/// <param name="sinceLevel">pointsPerLevel only counts the levels after this one, because a modifier that's bought later on doesn't change the past</param>
public record PointRules(int flatPoints, double pointsPerLevel, int sinceLevel, int firstLevel, double pointsPerLevelAfterFirst, bool limitToPlayerLevel);

/// <param name="level">The level of the character at the time</param>
public record Purchase(int price, int level);

public record ModifierOffer(string id, int price, bool canUndo);

public record ModifierState(
    bool enable,
    bool buying,
    bool undoing,
    int spentPoints,
    PointRules points,
    List<string> blockedSkills,
    Dictionary<string, int> cappedSkills,
    List<ModifierOffer> offers,
    Dictionary<string, int> bought,
    List<string> notLater,
    List<string> notPickable,
    int freePoints,
    List<List<string>> versionOrder
)
{
    //Filled in by the router, these don't need Seasonal Character
    public int extraPoints { get; init; }
    public Dictionary<string, int> coins { get; init; } = [];
}

/// <summary>
/// Sells modifiers to characters that already exist. The skill points themselves are kept by the client, the server only remembers what was paid
/// </summary>
[Injectable(InjectionType.Singleton)]
public class ModifierShop(Context context, SeasonalCharacterMod mod, SeasonTable seasons, SaveServer saves, TraderHelper traders)
{
    private const string BOUGHT = "gekosBetterProgressionBoughtModifiers";
    private const string ONLY_SLOWS_DOWN = "Incompetent";

    private readonly Lock changing = new();

    private GekoConfig Config => context.config;
    private bool IsOn => context.IsInitialized && Config.seasonModifiers.enable && mod.IsConnected;

    private List<SeasonalPerk> Known => seasons.Perks.Personal;

    /// <summary>What the character paid for each modifier. The ones that something else took away don't count anymore</summary>
    private static Dictionary<string, Purchase> Bought(SptProfile profile)
    {
        if (profile.SptData?.ExtensionData?.TryGetValue(BOUGHT, out var note) != true || note?.ToString() is not { Length: > 0 } text) return [];
        var has = (profile.CharacterData?.PmcData?.SeasonalPerks ?? []).Select(id => id.ToString()).ToHashSet();
        return JsonSerializer.Deserialize<Dictionary<string, Purchase>>(text)!.Where(entry => has.Contains(entry.Key)).ToDictionary();
    }

    public ModifierState Describe(MongoId sessionId)
    {
        if (!IsOn || !saves.ProfileExists(sessionId)) return new(false, false, false, 0, RulesOf(null, []), [], [], [], [], [], [], 0, []);

        var profile = saves.GetProfile(sessionId);
        var pmc = profile.CharacterData?.PmcData;
        var bought = Bought(profile);
        var buying = Config.seasonModifiers.buying;
        var skillPoints = Config.skillChanges.enable && Config.skillChanges.skillPointsSystem.enable;

        var mine = seasons.Perks.Common.Concat(Known).Where(modifier => pmc?.SeasonalPerks?.Contains(modifier.Id) == true).ToList();
        var limiting = Config.seasonModifiers.limitPointsToSkillCaps ? mine : [];
        var effects = limiting.SelectMany(modifier => modifier.Effects ?? []).ToList();
        //In the data they all stop the skill, but by its text this one is only about how fast skills level up
        var stopping = limiting.Where(modifier => mod.NameOf(modifier.Id) != ONLY_SLOWS_DOWN).SelectMany(modifier => modifier.Effects ?? []);

        return new(
            true,
            buying.enable && skillPoints,
            buying.enable && skillPoints && buying.allowUndoing,
            bought.Values.Sum(purchase => purchase.price),
            RulesOf(pmc, bought),
            stopping.Where(effect => effect.EffectId == "skill_not_growing").SelectMany(effect => effect.SkillIds ?? []).Distinct().ToList(),
            effects.Where(effect => effect.EffectId == "skill_max_level_cap" && effect.IntValue is not null)
                .SelectMany(effect => (effect.SkillIds ?? []).Select(skill => (skill, level: effect.IntValue!.Value)))
                .GroupBy(cap => cap.skill).ToDictionary(caps => caps.Key, caps => caps.Min(cap => cap.level)),
            Known.Where(modifier => WhyNotBuy(profile, pmc, modifier) is null).Select(modifier => new ModifierOffer(modifier.Id.ToString(), ModifierRules.PriceOf(Config, modifier), mod.CanUndo(modifier))).ToList(),
            bought.ToDictionary(entry => entry.Key, entry => entry.Value.price),
            Known.Where(modifier => ModifierRules.WhyNot(Config, modifier, mod, true) is not null).Select(modifier => modifier.Id.ToString()).ToList(),
            Known.Where(modifier => ModifierRules.WhyNot(Config, modifier, mod, false) is not null).Select(modifier => modifier.Id.ToString()).ToList(),
            FreePoints,
            Config.seasonModifiers.sameModifierInSeveralSeasons == SeasonVersion.letMeChoose ? [] : mod.AllVersions.Select(versions => InOrder(versions, false)).ToList()
        );
    }

    /// <summary>Versions of the same modifier from different seasons, starting with the one that counts. Leaves out the ones that aren't offered</summary>
    private List<string> InOrder(IEnumerable<string> versions, bool later)
    {
        var newestFirst = versions.Reverse().Select(id => (id, modifier: Known.Concat(seasons.Perks.Common).FirstOrDefault(modifier => modifier.Id.ToString() == id)))
            .Where(version => version.modifier is not null && (!Known.Contains(version.modifier) || ModifierRules.WhyNot(Config, version.modifier, mod, later) is null));

        //Benefits have negative points, so in both cases fewer points are better for the player
        return (Config.seasonModifiers.sameModifierInSeveralSeasons switch
        {
            SeasonVersion.best => newestFirst.OrderBy(version => version.modifier!.Points ?? 0),
            SeasonVersion.worst => newestFirst.OrderByDescending(version => version.modifier!.Points ?? 0),
            _ => newestFirst
        }).Select(version => version.id).ToList();
    }

    /// <summary>The ID of the version that's offered instead of this one, if there is one</summary>
    private string? OfferedInstead(SptProfile profile, SeasonalPerk modifier)
    {
        if (Config.seasonModifiers.sameModifierInSeveralSeasons == SeasonVersion.letMeChoose) return null;
        string? offered = InOrder(mod.VersionsOf(modifier.Id), true).FirstOrDefault(id => mod.IsInSeasonsOf(profile, id));
        return offered == modifier.Id.ToString() ? null : offered;
    }

    /// <summary>Modifier points that a new character has before picking anything</summary>
    public int FreePoints => IsOn && HasFreePoints ? Math.Max(0, Config.seasonModifiers.freePoints) : 0;

    /// <summary>False if Seasonal Character would refuse them</summary>
    public bool HasFreePoints { get; set; }

    private PointRules RulesOf(PmcData? pmc, Dictionary<string, Purchase> bought)
    {
        var own = Config.seasonModifiers.ownModifiers;
        double perLevel = 0, afterFirst = 0;
        int flat = 0, first = 1;

        if (OwnModifiers.Has(pmc, OwnModifiers.HeadStart)) flat += own.headStart.extraSkillPoints;
        if (OwnModifiers.Has(pmc, OwnModifiers.QuickLearner)) perLevel += PerLevel(own.quickLearner.levelsPerExtraPoint);
        if (OwnModifiers.Has(pmc, OwnModifiers.SlowLearner)) perLevel -= PerLevel(own.slowLearner.levelsPerLostPoint);
        if (OwnModifiers.Has(pmc, OwnModifiers.LateBloomer))
        {
            first = Math.Max(1, own.lateBloomer.firstLevelWithPoints);
            afterFirst = PerLevel(own.lateBloomer.levelsPerExtraPoint);
        }
        var pace = OwnModifiers.Paces.Select(modifier => bought.GetValueOrDefault(modifier.Id.ToString())).FirstOrDefault(purchase => purchase is not null);
        return new(flat, perLevel, pace?.level ?? 0, first, afterFirst, OwnModifiers.Has(pmc, OwnModifiers.MasterOfNone));
    }

    private static double PerLevel(int levels) => 1.0 / Math.Max(1, levels);

    /// <summary>What the game gets to know about. Everything that the character has, could pick or could buy, so that nothing has to wait for a restart</summary>
    public SeasonalPerksResponse ListFor(MongoId sessionId, SeasonalPerksResponse all)
    {
        if (!IsOn) return all;

        var pmc = saves.ProfileExists(sessionId) ? saves.GetProfile(sessionId).CharacterData?.PmcData : null;
        var shown = all.Personal.Where(modifier => pmc?.SeasonalPerks?.Contains(modifier.Id) == true
            || ModifierRules.WhyNot(Config, modifier, mod, false) is null
            || ModifierRules.WhyNot(Config, modifier, mod, true) is null).ToList();
        var ids = shown.Select(modifier => modifier.Id).ToHashSet();

        return new SeasonalPerksResponse
        {
            Common = all.Common,
            Personal = shown.Select(modifier => modifier with { MutuallyExclusiveSeasonalPerkIds = (modifier.MutuallyExclusiveSeasonalPerkIds ?? []).Where(ids.Contains).ToList() }).ToList()
        };
    }

    /// <summary>True for modifiers that can't be picked for a new character</summary>
    public bool IsForbiddenAtCreation(string id)
    {
        return IsOn && Known.FirstOrDefault(modifier => modifier.Id.ToString() == id) is { } modifier && ModifierRules.WhyNot(Config, modifier, mod, false) is not null;
    }

    private string? WhyNotBuy(SptProfile profile, PmcData? pmc, SeasonalPerk modifier)
    {
        if (pmc?.Info is null) return "This profile has no character yet.";
        var has = pmc.SeasonalPerks ?? [];
        string name = mod.NameOf(modifier.Id);

        if (has.Contains(modifier.Id)) return $"Your character already has {name}.";
        if (ModifierRules.WhyNot(Config, modifier, mod, true) is { } hidden) return $"{name} can't be bought because {hidden}.";
        if (!mod.IsInSeasonsOf(profile, modifier.Id)) return $"{name} is from a season that your character doesn't have.";
        if (mod.VersionsOf(modifier.Id).Any(version => has.Any(id => id.ToString() == version))) return $"Your character already has another version of {name}.";

        if (OfferedInstead(profile, modifier) is { } instead) return $"{name} is only offered the way it is in {mod.SeasonOf(instead)}.";

        var conflict = Known.FirstOrDefault(other => has.Contains(other.Id) && Excludes(modifier, other));
        return conflict is null ? null : $"{name} can't be combined with {mod.NameOf(conflict.Id)}.";
    }

    private static bool Excludes(SeasonalPerk one, SeasonalPerk other)
    {
        return one.MutuallyExclusiveSeasonalPerkIds?.Contains(other.Id) == true || other.MutuallyExclusiveSeasonalPerkIds?.Contains(one.Id) == true;
    }

    /// <param name="price">What the player was shown. Settings can't change while playing, but this makes sure that nobody pays something else</param>
    public Task<JsonObject> Buy(MongoId sessionId, string? id, int price, int availablePoints)
    {
        return Change(sessionId, id, (profile, pmc, modifier) =>
        {
            if (WhyNotBuy(profile, pmc, modifier) is { } why) return why;
            if (ModifierRules.PriceOf(Config, modifier) != price) return "The price has changed. Restart the game to see the new one.";
            if (price > availablePoints) return "You don't have enough skill points.";

            mod.Apply(sessionId, profile, pmc, [], [modifier]);
            var bought = Bought(profile);
            bought[modifier.Id.ToString()] = new(price, pmc.Info!.Level ?? 1);
            Note(profile, bought);
            context.logger.Info($"{pmc.Info!.Nickname} bought {mod.NameOf(modifier.Id)} for {price} skill points");
            return null;
        });
    }

    public Task<JsonObject> Undo(MongoId sessionId, string? id, int availablePoints)
    {
        return Change(sessionId, id, (profile, pmc, modifier) =>
        {
            var bought = Bought(profile);
            string name = mod.NameOf(modifier.Id);
            if (!Config.seasonModifiers.buying.allowUndoing) return "Removing modifiers is turned off.";
            if (!bought.TryGetValue(modifier.Id.ToString(), out var purchase)) return $"{name} wasn't bought with skill points.";
            if (!mod.CanUndo(modifier)) return $"{name} can't be removed.";
            int paid = purchase.price;
            if (-paid > availablePoints) return $"You need {-paid} skill points to remove {name}.";

            mod.Apply(sessionId, profile, pmc, [modifier], []);
            bought.Remove(modifier.Id.ToString());
            Note(profile, bought);
            context.logger.Info($"{pmc.Info!.Nickname} removed {name} and got {paid} skill points back");
            return null;
        });
    }

    private async Task<JsonObject> Change(MongoId sessionId, string? id, Func<SptProfile, PmcData, SeasonalPerk, string?> change)
    {
        if (!IsOn || !Config.seasonModifiers.buying.enable) return Error("Buying modifiers is turned off.");
        if (Known.FirstOrDefault(modifier => modifier.Id.ToString() == id) is not { } modifier) return Error("The server doesn't have this modifier. Restart the game.");

        var profile = saves.GetProfile(sessionId);
        if (profile.CharacterData?.PmcData is not { Info: not null } pmc) return Error("This profile has no character yet.");

        JsonObject reply;
        lock (changing)
        {
            var skills = SkillsOf(pmc);
            var standing = StandingOf(pmc);
            if (change(profile, pmc, modifier) is { } why) return Error(why);

            //The same as what Seasonal Character answers after an edit, its client part knows how to apply it to the running game
            reply = new JsonObject
            {
                ["modifiers"] = Ids(pmc.SeasonalPerks ?? []),
                ["skills"] = Differences(skills, SkillsOf(pmc)),
                ["standing"] = Differences(standing, StandingOf(pmc)),
                ["allergy"] = new JsonObject((pmc.SeasonalPerkEffectParameters?.Allergy ?? []).Select(allergy => KeyValuePair.Create(allergy.Key.ToString(), (JsonNode?)Ids(allergy.Value.TargetItems ?? [])))),
                //The game only asks for these when it starts, but some modifiers change them
                ["traders"] = new JsonObject(traders.GetAllTraders(sessionId).Select(trader => KeyValuePair.Create(trader.Id.ToString(), (JsonNode?)new JsonObject
                {
                    ["repairs"] = trader.Repair?.Availability ?? false,
                    ["insures"] = trader.Insurance?.Availability ?? false
                })))
            };
        }
        await saves.SaveProfileAsync(sessionId);
        return reply;
    }

    private static void Note(SptProfile profile, Dictionary<string, Purchase> bought)
    {
        profile.SptData!.ExtensionData ??= [];
        profile.SptData.ExtensionData[BOUGHT] = JsonSerializer.Serialize(bought);
    }

    private static JsonObject Error(string why) => new() { ["error"] = why };

    private static JsonArray Ids(IEnumerable<MongoId> ids) => new(ids.Select(id => (JsonNode)id.ToString()).ToArray());

    private static Dictionary<string, double> SkillsOf(PmcData pmc) => (pmc.Skills?.Common ?? []).GroupBy(skill => skill.Id.ToString()).ToDictionary(same => same.Key, same => same.First().Progress);

    private static Dictionary<string, double> StandingOf(PmcData pmc) => (pmc.TradersInfo ?? []).ToDictionary(trader => trader.Key.ToString(), trader => trader.Value.Standing ?? 0);

    private static JsonObject Differences(Dictionary<string, double> before, Dictionary<string, double> after)
    {
        return new(after.Where(value => before.GetValueOrDefault(value.Key) != value.Value).Select(value => KeyValuePair.Create(value.Key, (JsonNode?)value.Value)));
    }
}
