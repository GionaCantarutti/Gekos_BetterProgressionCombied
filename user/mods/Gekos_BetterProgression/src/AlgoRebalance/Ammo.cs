using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace GekosBetterProgression.AlgoRebalance;

public static class Ammo
{
    /// <summary>The item itself if it's ammo, or what's inside if it's a box of it. Null for everything else</summary>
    public static TemplateItem? SoldAs(TemplateItem item, Context context)
    {
        if (context.itemHelper.IsOfBaseclass(item.Id, BaseClasses.AMMO)) return item;
        if (!context.itemHelper.IsOfBaseclass(item.Id, BaseClasses.AMMO_BOX)) return null;
        if (InBox(item.Properties) is { } inside && context.tables.Templates.Items.TryGetValue(inside, out var ammo)) return ammo;

        context.logger.Warning($"Could not tell what ammo is inside the ammo box {item.Id}, leaving it where it is");
        return null;
    }

    public static MongoId? InBox(TemplateItemProperties? box) => box?.StackSlots?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter?.FirstOrDefault();

    public static Score ScoreAmmo(TemplateItem itemTemplate, Context context)
    {
        var config = context.config.algorithmicalRebalancing.ammoRules;

        var props = itemTemplate.Properties;
        double baseLoyalty = config.defaultBaseLoyaltyByPen;
        var score = new Score();
        if (props != null)
        {
            // Base level from penetration
            foreach (var rule in config.ammoBaseLoyaltyByPen)
            {
                if (props.PenetrationPower >= rule.penInterval[0] && props.PenetrationPower < rule.penInterval[1])
                {
                    baseLoyalty = rule.baseLoyalty;
                }
            }

            score.Add($"Penetration {props.PenetrationPower}", baseLoyalty);

            // Modify by caliber
            foreach (var rule in config.caliberRules)
            {
                if (props.Caliber == rule.caliber)
                {
                    score.Add("Caliber", rule.loyaltyDelta, rule.caliber);
                }
            }

            // Modify by damage (accounting for projectile count)
            foreach (var rule in config.damageRules)
            {
                var totalDamage = props.Damage * props.ProjectileCount;
                if (totalDamage >= rule.damageInterval[0] && totalDamage < rule.damageInterval[1])
                {
                    score.Add($"Damage {totalDamage:0.#}", rule.loyaltyDelta);
                }
            }
        }
        else
        {
            score.Add("Default for ammo", baseLoyalty);
        }

        score.Add("Change for all ammo", config.globalDelta);

        return score;
    }

    public static void RebalanceAmmoCrafts(Context context)
    {
        List<HideoutProduction>? crafts = context.tables.Hideout.Production.Recipes;

        if (crafts == null)
        {
            context.logger.Warning("Failed to fetch hideout crafts");
            return;
        }

        foreach (var craft in crafts)
        {
            if (ScoreCraft(craft, context) is { } score && CraftRange(score, context) is { } range) Utils.SetAreaLevelRequirement(craft, range.level);
        }
    }

    /// <summary>Null if it's not a craft that these rules apply to</summary>
    public static Score? ScoreCraft(HideoutProduction craft, Context context)
    {
        if (!context.itemHelper.IsOfBaseclass(craft.EndProduct, BaseClasses.AMMO)) return null;
        if (!context.tables.Templates.Items.TryGetValue(craft.EndProduct, out var template)) return null;

        var caliber = template.Properties?.Caliber;
        if (caliber is null || context.config.algorithmicalRebalancing.ammoRules.ignoreCalibers.Contains(caliber)) return null;

        var score = ScoreAmmo(template, context);
        if (Utils.IsQuestLockedCraft(craft)) score.Add("Quest locked", context.config.algorithmicalRebalancing.questLockDelta);
        return score;
    }

    //The last one counts if there are several. Without any the craft stays where it is
    public static GekoConfig.AlgorithmicalRebalancing.AmmoRules.AmmoCraftSettings.LoyaltyRange? CraftRange(Score score, Context context)
    {
        return context.config.algorithmicalRebalancing.ammoRules.craftSettings.loyaltyToLevelRanges
            .LastOrDefault(map => score.Value >= map.range[0] && score.Value < map.range[1]);
    }
}
