using SPTarkov.Server.Core.Utils.Json;
using SPTarkov.Server.Core.Models.Spt.Tables;
using GekosBetterProgression.AlgoRebalance;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using static GekosBetterProgression.AdvancedConfig;
//using gekosbetterprogression.AlgoRebalancing.Types;

namespace GekosBetterProgression;

public static class Utils
{
    public static readonly HashSet<string> Currencies = new()
    {
        "5449016a4bdc2d6f028b456f", // Roubles
        "5696686a4bdc2da3298b456a", // Dollars
        "569668774bdc2da2298b4568", // Euros
        "5d235b4d86f7742e017bc88a", // GP Coin
        "6656560053eaaa7a23349c86"  // Lega Medal
    };

    // ---------------------------------------------
    // VARIANTS
    // ---------------------------------------------

    //The given container followed by all of its variants listed in the config
    public static IEnumerable<string> WithVariants(string containerId, Context context)
    {
        yield return containerId;

        if (context.config.containerVariants is not null
            && context.config.containerVariants.TryGetValue(containerId, out var variants))
        {
            foreach (var variant in variants)
            {
                if (variant != containerId) yield return variant;
            }
        }
    }

    // ---------------------------------------------
    // DOGTAGS
    // ---------------------------------------------

    public static HashSet<MongoId> GetDogtagsList(Context context)
    {
        HashSet<MongoId> list = new();

        foreach (var kvp in context.tables.Templates.Items)
        {
            // for some reason apollo and malboro cigs have dogtagqualities set, but false
            // nullables are good for programming yes yes
            if (kvp.Value.Properties?.DogTagQualities != null && kvp.Value.Properties.DogTagQualities == true)
            {
                list.Add(kvp.Key);
            }
        }

        return list;
    }

    // ---------------------------------------------
    // TRADES
    // ---------------------------------------------

    public static List<(Trader trader, Item trade)> FindTrades(string itemId, Context context)
    {
        List<(Trader, Item)> found = new();

        foreach (var trader in context.tables.Traders.Values)
        {
            if (trader.Assort == null)
                continue;

            foreach (var trade in trader.Assort.Items)
            {
                if (trade.Template == itemId)
                {
                    found.Add((trader, trade));
                }
            }
        }

        return found;
    }

    //True for items that are sold on their own, false for the parts that come along with them
    public static bool IsOffer(Item item)
    {
        return item.ParentId == "hideout";
    }

    public static bool IsCurrency(MongoId template)
    {
        return Currencies.Contains(template);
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
    // ATTACHMENTS
    // ---------------------------------------------

    public static List<Item> UnrollAttachments(Item item, List<Item> assort, Context context)
    {

        if (context.cache.attachments.TryGetValue(item.Id.ToString(), out var cached))
        {
            return cached;
        }

        List<Item> attachments = new();

        var children = assort
            .Where(x =>
            {
                var pid = x.ParentId.ToString();
                var iid = item.Id.ToString();
                return !string.IsNullOrEmpty(pid) && pid == iid && x.Template != item.Template;
            })
            .ToList();

        attachments.AddRange(children);

        foreach (var att in children)
        {
            attachments.AddRange(UnrollAttachments(att, assort, context));
        }

        context.cache.attachments[item.Id.ToString()] = attachments;
        return attachments;
    }

    public static bool ContainsAttachment(Item item, List<Item> assort, string attachmentId, Context context)
    {
        if (!context.tables.Templates.Items.TryGetValue(item.Template, out var template))
        {
            // Warn only once per missing template to avoid flooding logs when other mods reference
            // non-existent items repeatedly.
            if (!context.cache.missingTemplateWarned.Contains(item.Template))
            {
                context.cache.missingTemplateWarned.Add(item.Template);
                context.logger.Warning(
                    $"Trader item {item.Id} with table ID {item.Template} couldn't be found in the tables!"
                );
            }
        }
        else
        {
            if (template.Properties?.Slots == null || !template.Properties.Slots.Any())
            {
                return false;
            }
        }

        return UnrollAttachments(item, assort, context)
            .Any(x => x.Template == attachmentId);
    }

    // ---------------------------------------------
    // INDEXING
    // ---------------------------------------------

    
    public static Dictionary<string, ChangedItem> IndexById(
        Dictionary<int, List<ChangedItem>> byTier)
    {
        Dictionary<string, ChangedItem> byId = new();

        foreach (var items in byTier.Values)
        {
            foreach (var item in items)
            {
                byId[item.trade.Id.ToString()] = item;
            }
        }

        return byId;
    }
    

    // ---------------------------------------------
    // PURCHASABILITY
    // ---------------------------------------------

    
    public static bool CanBePurchased(
        string itemId,
        bool excludeBarters,
        bool excludeQuestlocks,
        int tierCutoff,
        List<string> skip,
        Dictionary<string, ChangedItem> tierOverrides,
        Context context)
    {
        //The offer that proved it might be one the caller wants to ignore, like the gun whose own parts are being checked
        if (context.cache.purchasability.TryGetValue(itemId, out var cached)
            && cached.loyalty <= tierCutoff
            && !skip.Contains(cached.offer))
        {
            return true;
        }

        foreach (var trader in context.tables.Traders.Values)
        {
            if (trader.Assort == null)
                continue;

            foreach (var trade in trader.Assort.Items)
            {
                int loyalty;
                var tradeKey = trade.Id.ToString();

                // Skip trades which reference table templates that don't exist.
                if (string.IsNullOrEmpty(trade.Template) || !context.tables.Templates.Items.ContainsKey(trade.Template))
                {
                    if (!context.cache.missingTemplateWarned.Contains(trade.Template))
                    {
                        context.cache.missingTemplateWarned.Add(trade.Template);
                        context.logger.Warning($"Trader item {trade.Id} from trader {trader.Base.Name} ({trader.Base.Id}) with table ID {trade.Template} couldn't be found in the tables!");
                    }
                    continue;
                }

                if (tierOverrides.ContainsKey(tradeKey))
                {
                    loyalty = LoyaltyFromScore(tierOverrides[tradeKey].score.Value, context.config.algorithmicalRebalancing.clampToMaxLevel, context);
                }
                else
                {
                    if (!trader.Assort.LoyalLevelItems.TryGetValue(tradeKey, out loyalty))
                    {
                        //ToDo: If loyalty mapping was not found directly it could be an attachment for an item for sale, check parent recursively.
                        //      For now we just consider the item as not for sale and continue.
                        //      Careful to also then change the whole infrastructure to account for the fact that this function might find the attachments on the very
                        //      gun we're dissecting to tell if it has any advanced attachments
                        continue;
                    }
                }

                if (LoyaltyFromScore(
                        loyalty,
                        context.config.algorithmicalRebalancing.clampToMaxLevel,
                        context)
                    > tierCutoff)
                {
                    continue;
                }

                bool match =
                    trade.Template == itemId &&
                    trader.Assort.BarterScheme.ContainsKey(trade.Id)
                    || ContainsAttachment(trade, trader.Assort.Items, itemId, context);

                if (!match)
                    continue;

                if (excludeBarters && IsBarterTrade(trade, trader)) continue;
                if (excludeQuestlocks && IsQuestLocked(trade, trader, context)) continue;
                if (skip.Contains(trade.Id)) continue;

                if (!context.cache.purchasability.TryGetValue(itemId, out var known) || loyalty < known.loyalty)
                {
                    context.cache.purchasability[itemId] = (loyalty, tradeKey);
                }

                return true;
            }
        }

        return false;
    }

    public static bool CanAllAttachmentsBePurchased(
        Item item,
        List<Item> assort,
        bool excludeBarters,
        bool excludeQuestlocks,
        int tierCutoff,
        List<string> skip,
        Dictionary<string, ChangedItem> tierOverrides,
        Context context)
    {
        var attachments = UnrollAttachments(item, assort, context);

        foreach (var att in attachments)
        {
            if (skip.Contains(att.Template)) continue;

            if (!CanBePurchased(
                    att.Template,
                    excludeBarters,
                    excludeQuestlocks,
                    tierCutoff,
                    new() { item.Id },
                    tierOverrides,
                    context))
            {
                return false;
            }
        }

        return true;
    }
    

    // ---------------------------------------------
    // QUEST / HIDEOUT
    // ---------------------------------------------

    public static void ApplyAdditionalQuestRewards(Context context, AdditionalQuestRewards additionalQuestRewards)
    {
        DatabaseTables tables = context.tables;
        var startedRewards = additionalQuestRewards.started;
        var successRewards = additionalQuestRewards.success;

        foreach (KeyValuePair<string, Reward> questIDToReward in startedRewards)
        {
            // this is not a typo, this one has a capitalized S
            tables.Templates.Quests[questIDToReward.Key].Rewards.TryGetValue("Started", out List<Reward>? rewardList);
            rewardList?.Add(questIDToReward.Value);
        }

        foreach (KeyValuePair<string, Reward> questIDToReward in successRewards)
        {
            // this is not a typo, this one has a capitalized S
            tables.Templates.Quests[questIDToReward.Key].Rewards.TryGetValue("Success", out List<Reward>? rewardList);
            rewardList?.Add(questIDToReward.Value);
        }
    }

    public static void LockBehindQuest(
        Context context,
        string traderId,
        string trade,
        string itemId,
        QuestLock questLock)
    {
        LockBehindQuest(context, traderId, trade, questLock.quest, itemId, questLock.rewardId, questLock.targetId);
    }

    public static void LockBehindQuest(
        Context context,
        string traderId,
        string trade,
        string lockQuest,
        string itemId,
        string rewardId,
        string targetId)
    {
        var trader = context.tables.Traders[traderId];

        if (trader.QuestAssort is null)
        {
            context.logger.Warning($"Trader {traderId} doesn't support quest locks, trade {trade} stays unlocked");
            return;
        }

        if (!trader.QuestAssort.TryGetValue("success", out var successLocks) || successLocks is null)
        {
            successLocks = new();
            trader.QuestAssort["success"] = successLocks;
        }
        successLocks[trade] = lockQuest;

        var rewards = context.tables.Templates.Quests[lockQuest].Rewards?["Success"];

        rewards?.Add(new Reward
        {
            Type = RewardType.AssortmentUnlock,
            Index = rewards.Count,
            TraderId = new StringOrInt(traderId),
            Target = targetId,
            Items = new()
            {
                new Item
                {
                    Id = targetId,
                    Template = itemId
                }
            },
            Id = rewardId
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

    public static void AddToLocale(Context context, string id, CustomLocale customLocale)
    {
        AddToLocale(context, id, customLocale.Name, customLocale.ShortName, customLocale.Description);
    }

    public static void AddToLocale(
        Context context,
        string id,
        string name,
        string shortname,
        string description)
    {
        var locales = context.tables.Locales.Global;

        // Same language GetLocaleDb() would pick, falling back to english
        if (!locales.TryGetValue(context.localeService.GetDesiredGameLocale(), out var lazyLocale))
        {
            lazyLocale = locales["en"];
        }

        lazyLocale.AddTransformer(locale =>
        {
            if (locale is null) return locale;

            locale[$"{id} Name"] = name;
            locale[$"{id} ShortName"] = shortname;
            locale[$"{id} Description"] = description;

            return locale;
        });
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
            IsQuestLocked(a, aTrader, context) != IsQuestLocked(b, bTrader, context))
            return false;

        return true;
    }

    // ---------------------------------------------
    // LOYALTY
    // ---------------------------------------------

    public static int LoyaltyFromScore(double score, bool capToMax, Context context)
    {
        int max = capToMax ? 4 : 999;
        return Math.Max(1, Math.Min(max, Round(score, context.config.algorithmicalRebalancing.scoreRounding)));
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
        if (!trader.Assort.BarterScheme.TryGetValue(trade.Id, out var schemes))
            return false;

        foreach (var group in schemes)
        {
            foreach (var ask in group)
            {
                if (!Currencies.Contains(ask.Template))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsQuestLocked(
        Item trade,
        Trader trader,
        Context context)
    {
        return IsLockedByAny(QuestLockStates, trade, trader);
    }

    //Some offers are locked behind an achievement instead of a quest, the game lists them together with the quest locks
    public static bool IsAchievementLocked(Item trade, Trader trader)
    {
        return IsLockedByAny(AchievementLockStates, trade, trader);
    }

    private static bool IsLockedByAny(string[] states, Item trade, Trader trader)
    {
        if (trader.QuestAssort is null) return false;

        //Some modded traders don't define all of these lists, each one has to be checked on its own
        foreach (var state in states)
        {
            if (trader.QuestAssort.TryGetValue(state, out var locks) && locks is not null && locks.ContainsKey(trade.Id))
            {
                return true;
            }
        }

        return false;
    }

    private static readonly string[] QuestLockStates = ["success", "started", "fail"];
    private static readonly string[] AchievementLockStates = ["achievement"];

    // ---------------------------------------------
    // PATHS
    // ---------------------------------------------

    public static string GetModFolder()
    {
        return System.IO.Path.Combine(AppContext.BaseDirectory, "..");
    }

    // ---------------------------------------------
    // FIREMODE
    // ---------------------------------------------

    public static string BestFiremode(TemplateItem item)
    {
        return PickBestFiremode(
            item.Properties.WeapFireType.ToArray<string>(),
            (item.Properties.BoltAction ?? false) || (!item.Properties.CanQueueSecondShot ?? false));
    }

    public static string PickBestFiremode(
        string[] modes,
        bool isManual)
    {
        if (modes == null)
            return "";

        Dictionary<string, int> ranks = new()
        {
            ["none"] = -9999,
            ["manual"] = 0,
            ["doublet"] = 1,
            ["semiauto"] = 1,
            ["doubleaction"] = 1,
            ["single"] = isManual ? -100 : 1,
            ["burst"] = 2,
            ["fullauto"] = 3
        };

        string best = "none";

        foreach (var mode in modes)
        {
            if (ranks[best] < ranks[mode])
            {
                best = mode;
            }
        }

        if (isManual && ranks[best] < ranks["manual"])
        {
            best = "manual";
        }

        if (best == "manual" || best == "pumpaction" || (isManual && best == "single"))
            return "manual";

        if (best == "single" || best == "doubleaction" || best == "doublet")
            return "semiauto";

        return best;
    }
}
