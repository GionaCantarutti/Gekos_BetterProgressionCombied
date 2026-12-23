using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace GekosBetterProgression.AlgoRebalance;

public static class Ammo
{
    public static Score CalculateAmmoLoyalty(Item item, Context context)
    {
        var itemTemplate = context.tables.Templates.Items[item.Template];
        return ScoreAmmo(itemTemplate, context);
    }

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
        var config = context.config.algorithmicalRebalancing.ammoRules;

        List<HideoutProduction>? crafts = context.tables.Hideout.Production.Recipes;

        if (crafts == null)
        {
            context.logger.Warning("Failed to fetch hideout crafts");
            return;
        }

        foreach (var craft in crafts)
        {
            var ammoId = craft.EndProduct;
            if (!context.itemHelper.IsOfBaseclass(ammoId, BaseClasses.AMMO)) continue;
            if (!context.tables.Templates.Items.TryGetValue(ammoId, out var template)) continue;

            var caliber = template.Properties?.Caliber;
            if (caliber is null || config.ignoreCalibers.Contains(caliber)) continue;

            double score = ScoreAmmo(template, context).Value;

            if (Utils.IsQuestLockedCraft(craft)) score += context.config.algorithmicalRebalancing.questLockDelta;

            foreach (var map in config.craftSettings.loyaltyToLevelRanges)
            {
                if (score >= map.range[0] && score < map.range[1])
                {
                    Utils.SetAreaLevelRequirement(craft, map.level);
                }
            }
        }
    }
}
