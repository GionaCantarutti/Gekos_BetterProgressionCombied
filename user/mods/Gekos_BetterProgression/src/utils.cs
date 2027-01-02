using SPTarkov.Server.Core.Utils.Json;
using GekosBetterProgression.AlgoRebalance;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using static GekosBetterProgression.AdvancedConfig;

namespace GekosBetterProgression;

public static class Utils
{
    //GP coins and Lega medals count as money here, even though the game doesn't see them that way
    private static readonly HashSet<MongoId> CURRENCIES = [Money.ROUBLES, Money.DOLLARS, Money.EUROS, Money.GP, ItemTpl.BARTER_LEGA_MEDAL];

    // ---------------------------------------------
    // VARIANTS
    // ---------------------------------------------

    //The given container followed by all of its variants listed in the config
    public static IEnumerable<string> WithVariants(string containerId, Context context)
    {
        return context.config.containerVariants?.GetValueOrDefault(containerId) is { } variants ? variants.Prepend(containerId).Distinct() : [containerId];
    }

    // ---------------------------------------------
    // DOGTAGS
    // ---------------------------------------------

    //A few items that aren't dogtags have this set as well, but to false
    public static HashSet<MongoId> GetDogtagsList(Context context)
    {
        return context.tables.Templates.Items.Where(item => item.Value.Properties?.DogTagQualities == true).Select(item => item.Key).ToHashSet();
    }

    // ---------------------------------------------
    // TRADES
    // ---------------------------------------------

    //True for items that are sold on their own, false for the parts that come along with them
    public static bool IsOffer(Item item)
    {
        return item.ParentId == "hideout";
    }

    public static bool IsCurrency(MongoId template)
    {
        return CURRENCIES.Contains(template);
    }

    public static List<string> GetDefaultAttachments(string weaponId, Context context)
    {
        if (context.cache.defaultBuilds is null)
        {
            //SPT keys these presets by their own ID, so they have to be indexed by the weapon they belong to
            context.cache.defaultBuilds = new();
            foreach (var preset in context.presetHelper.GetDefaultWeaponPresets().Values)
            {
                if (preset?.Encyclopedia is not { } weapon) continue;
                context.cache.defaultBuilds[weapon.ToString()] = preset.Items.Select(x => (string)x.Template).ToList();
            }
        }

        return context.cache.defaultBuilds.TryGetValue(weaponId, out var parts) ? parts : new();
    }

    // ---------------------------------------------
    // QUEST / HIDEOUT
    // ---------------------------------------------

    public static void ApplyAdditionalQuestRewards(Context context, AdditionalQuestRewards additionalQuestRewards)
    {
        AddQuestRewards(context, additionalQuestRewards.started, "Started");
        AddQuestRewards(context, additionalQuestRewards.success, "Success");
    }

    private static void AddQuestRewards(Context context, Dictionary<string, Reward> rewardsByQuest, string state)
    {
        foreach (var (questId, reward) in rewardsByQuest)
        {
            if (!context.tables.Templates.Quests.TryGetValue(questId, out var quest) || quest.Rewards is null)
            {
                context.logger.Warning($"Quest {questId} doesn't exist, so its additional reward can't be given");
                continue;
            }

            if (!quest.Rewards.TryGetValue(state, out var rewards) || rewards is null) quest.Rewards[state] = rewards = [];
            rewards.Add(reward);
        }
    }

    public static void LockBehindQuest(Context context, string traderId, string trade, string itemId, QuestLock questLock)
    {
        var trader = context.tables.Traders[traderId];

        if (trader.QuestAssort is null)
        {
            context.logger.Warning($"Trader {traderId} doesn't support quest locks, trade {trade} stays unlocked");
            return;
        }

        if (trader.QuestAssort.GetValueOrDefault("success") is not { } successLocks) trader.QuestAssort["success"] = successLocks = new();
        successLocks[trade] = questLock.quest;

        var rewards = context.tables.Templates.Quests[questLock.quest].Rewards?["Success"];
        rewards?.Add(new Reward
        {
            Type = RewardType.AssortmentUnlock,
            Index = rewards.Count,
            TraderId = new StringOrInt(traderId),
            Target = questLock.targetId,
            Items = [new Item { Id = questLock.targetId, Template = itemId }],
            Id = questLock.rewardId
        });
    }

    public static void SetAreaLevelRequirement(HideoutProduction craft, int level)
    {
        foreach (var req in craft.Requirements)
        {
            if (req.Type == "Area") req.RequiredLevel = level;
        }
    }

    public static bool IsQuestLockedCraft(HideoutProduction craft)
    {
        return craft.Requirements.Any(x => x.QuestId != null);
    }

    // ---------------------------------------------
    // LOCALES
    // ---------------------------------------------

    /// <summary>
    /// Changes the texts of every language, the one the game is set to can be different from the one of the server.
    /// They're only loaded when needed and can be loaded again at any time, so this is called for each of them whenever that happens
    /// </summary>
    public static void ChangeTexts(Context context, Action<string, Dictionary<string, string>> change)
    {
        foreach (var (language, lazyTexts) in context.tables.Locales.Global)
        {
            lazyTexts.AddTransformer(texts =>
            {
                if (texts is not null) change(language, texts);
                return texts;
            });
        }
    }

    public static void AddToLocale(Context context, string id, string name, string shortName, string description)
    {
        ChangeTexts(context, (_, texts) =>
        {
            texts[$"{id} Name"] = name;
            texts[$"{id} ShortName"] = shortName;
            texts[$"{id} Description"] = description;
        });
    }

    // ---------------------------------------------
    // STARTING PROFILES
    // ---------------------------------------------

    /// <summary>What new characters start with, for both sides of every edition of the game</summary>
    public static IEnumerable<TemplateSide> StartingSides(Context context)
    {
        return context.tables.Templates.Profiles.Values.SelectMany(edition => new[] { edition.Bear, edition.Usec }).OfType<TemplateSide>();
    }

    // ---------------------------------------------
    // NICHE CHECK
    // ---------------------------------------------

    public static bool ShareSameNiche(
        Item a,
        Item b,
        Trader aTrader,
        Trader bTrader,
        Context context)
    {
        var c = context.config.algorithmicalRebalancing.weaponRules.upshiftRules;

        var aTempl = context.tables.Templates.Items[a.Template];
        var bTempl = context.tables.Templates.Items[b.Template];

        if (c.devideNicheByFiremode &&
            BestFiremode(aTempl) != BestFiremode(bTempl))
            return false;

        if (c.devideNicheByCaliber &&
            aTempl.Properties?.AmmoCaliber != bTempl.Properties?.AmmoCaliber)
            return false;

        if (c.devideNicheByBarterType &&
            IsBarterTrade(a, aTrader) != IsBarterTrade(b, bTrader))
            return false;

        if (c.devideNicheByQuestLock &&
            IsQuestLocked(a, aTrader) != IsQuestLocked(b, bTrader))
            return false;

        return true;
    }

    // ---------------------------------------------
    // LOYALTY
    // ---------------------------------------------

    public static int LoyaltyFromScore(double score, bool capToMax, Context context)
    {
        return Math.Clamp(Round(score, context.config.algorithmicalRebalancing.scoreRounding), 1, capToMax ? 4 : 999);
    }

    private static int Round(double score, ScoreRounding rounding)
    {
        return (int)(rounding switch
        {
            ScoreRounding.up => Math.Ceiling(score),
            ScoreRounding.nearest => Math.Floor(score + 0.5),
            _ => Math.Floor(score)
        });
    }

    public static void SetLoyalty(
        string itemId,
        ScoredOffer scored,
        Trader trader,
        bool capToMax,
        Context context)
    {
        context.cache.scores[itemId] = scored;
        trader.Assort.LoyalLevelItems[itemId] =
            LoyaltyFromScore(scored.Score.Value, capToMax, context);
    }

    // ---------------------------------------------
    // BARTER / QUEST LOCK
    // ---------------------------------------------

    public static bool IsBarterTrade(Item trade, Trader trader)
    {
        return trader.Assort.BarterScheme.TryGetValue(trade.Id, out var schemes) && schemes.Any(asks => asks.Any(ask => !IsCurrency(ask.Template)));
    }

    public static bool IsQuestLocked(Item trade, Trader trader) => IsLockedByAny(QuestLockStates, trade, trader);

    //Some offers are locked behind an achievement instead of a quest, the game lists them together with the quest locks
    public static bool IsAchievementLocked(Item trade, Trader trader) => IsLockedByAny(AchievementLockStates, trade, trader);

    //Some modded traders don't define all of these lists
    private static bool IsLockedByAny(string[] states, Item trade, Trader trader)
    {
        return trader.QuestAssort is { } locks && states.Any(state => locks.GetValueOrDefault(state)?.ContainsKey(trade.Id) == true);
    }

    private static readonly string[] QuestLockStates = ["success", "started", "fail"];
    private static readonly string[] AchievementLockStates = ["achievement"];

    // ---------------------------------------------
    // FIREMODE
    // ---------------------------------------------

    public static string BestFiremode(TemplateItem item)
    {
        var modes = item.Properties!.WeapFireType ?? [];
        bool isManual = item.Properties.BoltAction == true || item.Properties.CanQueueSecondShot == false;

        if (modes.Contains("fullauto")) return "fullauto";
        if (modes.Contains("burst")) return "burst";
        if (modes.Any(mode => mode is "semiauto" or "doublet" or "doubleaction" || (mode == "single" && !isManual))) return "semiauto";
        return isManual || modes.Contains("manual") ? "manual" : "none";
    }
}
