using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

public static class Weapon
{
    public static float CalculateWeaponLoyalty(Item item, List<Item> assort, Context context)
    {
        var config = context.config.algorithmicalRebalancing.weaponRules;

        var itemTemplate = context.tables.Templates.Items[item.Template];
        var fireMode = Utils.BestFiremode(itemTemplate);
        var fireRate = itemTemplate.Properties.BFirerate;
        float loyalty = (float)config.defaultBaseLoyalty;

        // Base loyalty level based on caliber
        foreach (var byCaliber in config.weaponBaseLoyaltyByCaliber)
        {
            if (byCaliber.caliber == itemTemplate.Properties.AmmoCaliber) loyalty = (float)byCaliber.baseLoyalty;
        }

        // Account for best available fire mode
        foreach (var byMode in config.fireModeRules)
        {
            if (byMode.mode == fireMode) loyalty += (float)byMode.delta;
        }

        foreach (var byClass in config.weaponClassRules)
        {
            if (byClass.weaponClass == itemTemplate.Properties.WeapClass) loyalty += (float)byClass.delta;
        }

        // Account for fire rate if applicable
        if (fireMode == "fullauto" || fireMode == "burst")
        {
            foreach (var byRate in config.fireRateRules)
            {
                if (fireRate >= byRate.rateInterval[0] && fireRate < byRate.rateInterval[1]) loyalty += (float)byRate.delta;
            }
        }

        return loyalty + (float)config.globalDelta;
    }

    // Move attachments that are part of some default build to the same tier of the weapon they are part of the build for.
    // Quests and achievements only unlock the weapon and not its parts, so parts that only come with those weapons are left where they are
    public static void FollowDefaultBuild(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var changesById = Utils.IndexById(changedItems);

        //First find the lowest score among all the weapons that come with each part
        var partScores = new Dictionary<string, float>();

        foreach (var weaponChange in changesById.Values)
        {
            if (!weaponChange.isWeapon) continue;
            if (Utils.IsQuestLocked(weaponChange.trade, weaponChange.trader, context)
                || Utils.IsAchievementLocked(weaponChange.trade, weaponChange.trader)) continue;

            //A weapon being cheaper to get as a barter or from a certain trader says nothing about its parts
            float weaponScore = weaponChange.score - weaponChange.offerAdjustment;

            foreach (var part in Utils.GetDefaultAttachments(weaponChange.trade.Template, context))
            {
                //Weapons follow their own rules, the weapon itself is also listed among the parts of its preset
                if (part == weaponChange.trade.Template.ToString()) continue;
                if (context.itemHelper.IsOfBaseclass(part, BaseClasses.WEAPON)) continue;

                if (!partScores.TryGetValue(part, out var best) || weaponScore < best)
                {
                    partScores[part] = weaponScore;
                }
            }
        }

        //Then move every offer of those parts, keeping what's specific to each offer
        foreach (var trader in context.tables.Traders.Values)
        {
            if (trader?.Base is null || trader.Assort?.Items is null || trader.Assort.LoyalLevelItems is null) continue;
            if (cfg.excludeTraders.Contains(trader.Base.Id)) continue;

            foreach (var offer in trader.Assort.Items)
            {
                if (!Utils.IsOffer(offer) || Core.HasOverride(offer, context)) continue;
                if (!partScores.TryGetValue(offer.Template, out var partScore)) continue;

                float score = partScore + Core.TradeAdjustments(offer, trader, context);
                int level = Utils.LoyaltyFromScore(score, cfg.clampToMaxLevel);

                if (changesById.TryGetValue(offer.Id.ToString(), out var oldChange))
                {
                    int oldLevel = Utils.LoyaltyFromScore(oldChange.score, cfg.clampToMaxLevel);
                    if (oldLevel <= level) continue;

                    if (changedItems.TryGetValue(oldLevel, out var oldList)) oldList.Remove(oldChange);
                }

                if (!changedItems.ContainsKey(level)) changedItems[level] = new List<ChangedItem>();
                changedItems[level].Add(new ChangedItem(offer, score, trader, false, false));
            }
        }
    }

    public static void PenalizeAdvancedAttachments(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var config = context.config.algorithmicalRebalancing;
        var toPenalize = new List<(ChangedItem change, int tier)>();

        foreach (var kvp in changedItems)
        {
            var tier = kvp.Key;
            var changes = kvp.Value;
            if (changes == null) continue;

            for (int i = 0; i < changes.Count; i++)
            {
                var change = changes[i];
                if (!change.isWeapon) continue;

                if (!Utils.CanAllAttachmentsBePurchased(
                    change.trade,
                    change.trader.Assort.Items,
                    true,
                    true,
                    tier,
                    Utils.GetDefaultAttachments(change.trade.Template, context),
                    Utils.IndexById(changedItems),
                    context))
                {
                    toPenalize.Add((change, tier));
                }
            }
        }

        foreach (var entry in toPenalize)
        {
            var change = entry.change;
            var tier = entry.tier;

            if (changedItems.ContainsKey(tier))
            {
                changedItems[tier] = changedItems[tier].Where(item => item.trade.Id != change.trade.Id).ToList();
            }

            change.score += (float)config.weaponRules.advancedAttachmentsDelta;
            var newLevel = Utils.LoyaltyFromScore(change.score, config.clampToMaxLevel);
            if (!changedItems.ContainsKey(newLevel)) changedItems[newLevel] = new List<ChangedItem>();
            changedItems[newLevel].Add(change);
        }
    }

    public static void WeaponShifting(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var config = context.config.algorithmicalRebalancing;
        var reverse = config.weaponRules.upshiftRules.shiftDownInstead;

        int? previousLevel = null;

        while (true)
        {
            //Looked up again every time because shifting can create levels that weren't there before and those need processing too
            var remaining = changedItems.Keys
                .Where(k => previousLevel is null || (reverse ? k < previousLevel : k > previousLevel))
                .ToList();
            if (remaining.Count == 0) break;

            var levelKey = reverse ? remaining.Max() : remaining.Min();
            previousLevel = levelKey;
            var changesInLevel = changedItems[levelKey];

            if (changesInLevel == null || changesInLevel.Count == 0) continue;

            var toShift = new HashSet<int>();

            for (int i = 0; i < changesInLevel.Count; i++)
            {
                if (toShift.Contains(i)) continue;
                if (!changesInLevel[i].isWeapon) continue;
                for (int j = i + 1; j < changesInLevel.Count; j++)
                {
                    if (toShift.Contains(j)) continue;
                    if (!changesInLevel[j].isWeapon) continue;

                    var a = changesInLevel[i];
                    var b = changesInLevel[j];

                    if (Utils.ShareSameNiche(a.trade, b.trade, a.trader, b.trader, context))
                    {
                        if (!config.weaponRules.upshiftRules.powerLevels.TryGetValue(a.trade.Template, out var aPowerLevel)) continue;
                        if (!config.weaponRules.upshiftRules.powerLevels.TryGetValue(b.trade.Template, out var bPowerLevel)) continue;
                        if (aPowerLevel == bPowerLevel) continue;

                        if (aPowerLevel < bPowerLevel)
                        {
                            toShift.Add(reverse ? i : j);
                        }
                        else
                        {
                            toShift.Add(reverse ? j : i);
                        }
                    }
                }
            }

            foreach (var shiftIndex in toShift.OrderBy(x => x))
            {
                if (shiftIndex < 0 || shiftIndex >= changesInLevel.Count) continue;
                var change = changesInLevel[shiftIndex];
                change.score += config.weaponRules.upshiftRules.shiftAmount * (reverse ? -1 : 1);
                var newLevel = Utils.LoyaltyFromScore(change.score, config.clampToMaxLevel);
                changedItems[levelKey] = changedItems[levelKey].Where(item => item.trade.Id != change.trade.Id).ToList();
                if (!changedItems.ContainsKey(newLevel)) changedItems[newLevel] = new List<ChangedItem>();
                changedItems[newLevel].Add(change);
            }
        }
    }
}
