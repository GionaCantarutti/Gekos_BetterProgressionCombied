using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

public static class Weapon
{
    public static Score ScoreWeapon(TemplateItem itemTemplate, Context context)
    {
        var config = context.config.algorithmicalRebalancing.weaponRules;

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
    public static void FollowDefaultBuild(ChangesByLevel changedItems, Context context)
    {
        var changesById = changedItems.ById();

        //First find the lowest score among all the weapons that come with each part
        var partScores = new Dictionary<string, (double score, string weapon)>();

        foreach (var weaponChange in changesById.Values)
        {
            if (!weaponChange.isWeapon) continue;
            if (Utils.IsQuestLocked(weaponChange.trade, weaponChange.trader)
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
        foreach (var (offer, trader) in Core.Offers(context))
        {
            if (Core.HasOverride(offer, context) || !partScores.TryGetValue(offer.Template, out var partScore)) continue;

            var score = new Score();
            score.Add("Comes with", partScore.score, partScore.weapon);
            Core.AddTradeAdjustments(score, offer, trader, context);
            int level = Core.LevelOf(score, context);

            if (changesById.TryGetValue(offer.Id, out var oldChange))
            {
                int oldLevel = Core.LevelOf(oldChange.score, context);
                if (oldLevel <= level) continue;
                changedItems[oldLevel].Remove(oldChange);
            }

            changedItems.Add(level, new ChangedItem(offer, score, trader));
        }
    }

    public static void PenalizeAdvancedAttachments(ChangesByLevel changedItems, Context context)
    {
        var offers = new Offers(context);
        var changesById = changedItems.ById();

        var toPenalize = changedItems
            .SelectMany(level => level.Value.Select(change => (level: level.Key, change)))
            .Where(entry => entry.change.isWeapon && !offers.ArePartsSold(entry.change.trade, entry.level, changesById)).ToList();

        foreach (var (level, change) in toPenalize)
        {
            change.score.Add("Has parts that are only sold at a higher level", context.config.algorithmicalRebalancing.weaponRules.advancedAttachmentsDelta);
            Move(change, level, changedItems, context);
        }
    }

    private static void Move(ChangedItem change, int from, ChangesByLevel changedItems, Context context)
    {
        changedItems[from].Remove(change);
        changedItems.Add(Core.LevelOf(change.score, context), change);
    }

    public static void WeaponShifting(ChangesByLevel changedItems, Context context)
    {
        var rules = context.config.algorithmicalRebalancing.weaponRules.upshiftRules;
        bool reverse = rules.shiftDownInstead;
        int? level = null;

        //Looked up again every time because shifting can create levels that weren't there before and those need processing too
        while (changedItems.Keys.Where(key => level is null || (reverse ? key < level : key > level)).ToList() is { Count: > 0 } remaining)
        {
            level = reverse ? remaining.Max() : remaining.Min();

            var weapons = changedItems[level.Value].Where(change => change.isWeapon && rules.powerLevels.ContainsKey(change.trade.Template)).ToList();
            var toShift = new HashSet<ChangedItem>();

            for (int i = 0; i < weapons.Count; i++)
            {
                var a = weapons[i];
                if (toShift.Contains(a)) continue;

                foreach (var b in weapons.Skip(i + 1))
                {
                    int aPower = rules.powerLevels[a.trade.Template], bPower = rules.powerLevels[b.trade.Template];
                    if (toShift.Contains(b) || aPower == bPower || !Utils.ShareSameNiche(a.trade, b.trade, a.trader, b.trader, context)) continue;
                    toShift.Add(aPower < bPower == reverse ? a : b);
                }
            }

            foreach (var change in weapons.Where(toShift.Contains))
            {
                change.score.Add(reverse ? "Weaker than others in its niche" : "Better than others in its niche", reverse ? -rules.shiftAmount : rules.shiftAmount);
                Move(change, level.Value, changedItems, context);
            }
        }
    }
}
