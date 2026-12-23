using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

public static class Weapon
{
    public static Score CalculateWeaponLoyalty(Item item, List<Item> assort, Context context)
    {
        var config = context.config.algorithmicalRebalancing.weaponRules;

        var itemTemplate = context.tables.Templates.Items[item.Template];
        var fireMode = Utils.BestFiremode(itemTemplate);
        var fireRate = itemTemplate.Properties.BFirerate;
        double baseLoyalty = config.defaultBaseLoyalty;
        var score = new Score();

        // Base loyalty level based on caliber
        foreach (var byCaliber in config.weaponBaseLoyaltyByCaliber)
        {
            if (byCaliber.caliber == itemTemplate.Properties.AmmoCaliber) baseLoyalty = byCaliber.baseLoyalty;
        }
        score.Add("Caliber", baseLoyalty, itemTemplate.Properties.AmmoCaliber ?? "");

        // Account for best available fire mode
        foreach (var byMode in config.fireModeRules)
        {
            if (byMode.mode == fireMode) score.Add($"Fire mode: {fireMode}", byMode.delta);
        }

        foreach (var byClass in config.weaponClassRules)
        {
            if (byClass.weaponClass == itemTemplate.Properties.WeapClass) score.Add($"Weapon class: {byClass.weaponClass}", byClass.delta);
        }

        // Account for fire rate if applicable
        if (fireMode == "fullauto" || fireMode == "burst")
        {
            foreach (var byRate in config.fireRateRules)
            {
                if (fireRate >= byRate.rateInterval[0] && fireRate < byRate.rateInterval[1]) score.Add($"Fire rate: {fireRate:0}", byRate.delta);
            }
        }

        score.Add("Change for all weapons", config.globalDelta);

        return score;
    }

    // Move attachments that are part of some default build to the same tier of the weapon they are part of the build for.
    // Quests and achievements only unlock the weapon and not its parts, so parts that only come with those weapons are left where they are
    public static void FollowDefaultBuild(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var changesById = Utils.IndexById(changedItems);

        //First find the lowest score among all the weapons that come with each part
        var partScores = new Dictionary<string, (double score, string weapon)>();

        foreach (var weaponChange in changesById.Values)
        {
            if (!weaponChange.isWeapon) continue;
            if (Utils.IsQuestLocked(weaponChange.trade, weaponChange.trader, context)
                || Utils.IsAchievementLocked(weaponChange.trade, weaponChange.trader)) continue;

            //A weapon being cheaper to get as a barter or from a certain trader says nothing about its parts
            double weaponScore = Math.Round(weaponChange.score.Value - weaponChange.offerAdjustment, 4);
            string weapon = weaponChange.trade.Template;

            foreach (var part in Utils.GetDefaultAttachments(weaponChange.trade.Template, context))
            {
                //Weapons follow their own rules, the weapon itself is also listed among the parts of its preset
                if (part == weaponChange.trade.Template.ToString()) continue;
                if (context.itemHelper.IsOfBaseclass(part, BaseClasses.WEAPON)) continue;

                if (!partScores.TryGetValue(part, out var best) || weaponScore < best.score
                    || (weaponScore == best.score && string.CompareOrdinal(weapon, best.weapon) < 0))
                {
                    partScores[part] = (weaponScore, weapon);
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

                var score = new Score();
                score.Add("Comes with", partScore.score, partScore.weapon);
                Core.AddTradeAdjustments(score, offer, trader, context);
                int level = Utils.LoyaltyFromScore(score.Value, cfg.clampToMaxLevel, context);

                if (changesById.TryGetValue(offer.Id.ToString(), out var oldChange))
                {
                    int oldLevel = Utils.LoyaltyFromScore(oldChange.score.Value, cfg.clampToMaxLevel, context);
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

            change.score.Add("Has parts that are only sold at a higher level", config.weaponRules.advancedAttachmentsDelta);
            var newLevel = Utils.LoyaltyFromScore(change.score.Value, config.clampToMaxLevel, context);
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
                change.score.Add(reverse ? "Weaker than others in its niche" : "Better than others in its niche", config.weaponRules.upshiftRules.shiftAmount * (reverse ? -1 : 1));
                var newLevel = Utils.LoyaltyFromScore(change.score.Value, config.clampToMaxLevel, context);
                changedItems[levelKey] = changedItems[levelKey].Where(item => item.trade.Id != change.trade.Id).ToList();
                if (!changedItems.ContainsKey(newLevel)) changedItems[newLevel] = new List<ChangedItem>();
                changedItems[newLevel].Add(change);
            }
        }
    }
}
