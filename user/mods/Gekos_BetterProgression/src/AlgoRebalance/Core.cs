using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

public static class Core
{
    //Main entrypoint
    public static bool AlgorithmicallyRebalance(Context context)
    {
        var traders = context.tables.Traders.Values;

        var changedItems = new Dictionary<int, List<ChangedItem>>();

        foreach (var trader in traders)
        {
            ProcessTrader(trader, context, changedItems);
        }

        PostProcessChangedItems(changedItems, context);

        ApplyChanges(changedItems, context);

        ApplyOverrides(context);

        //Needs the final loyalty level of every weapon, so it has to come after everything that can move one
        if (context.config.algorithmicalRebalancing.weaponRules.enable
            && context.config.algorithmicalRebalancing.weaponRules.magazineRules.enable)
        {
            Magazines.Rebalance(context);
        }

        if (context.config.algorithmicalRebalancing.ammoRules.craftSettings.enable) Ammo.RebalanceAmmoCrafts(context);

        return true;
    }

    private static void ProcessTrader(Trader trader, Context context, Dictionary<int, List<ChangedItem>> changedItems)
    {
        var cfg = context.config.algorithmicalRebalancing;

        if (trader is null || trader.Base is null) return;
        var loyaltyLevels = trader.Assort?.LoyalLevelItems;
        if (loyaltyLevels is null) return;

        var itemsForSale = trader.Assort?.Items;
        if (itemsForSale is null) return;

        if (cfg.excludeTraders.Contains(trader.Base.Id)) return;

        foreach (var item in itemsForSale)
        {
            //Parts that come with an offer (such as the attachments of a gun) aren't offers themselves
            if (!Utils.IsOffer(item)) continue;
            if (!context.tables.Templates.Items.ContainsKey(item.Template)) continue;
            if (HasOverride(item, context)) continue;

            var changed = CreateChangedItemForItem(item, trader, itemsForSale, context);
            if (changed is null) continue;

            // Final modifications
            changed.offerAdjustment = OfferAdjustments(changed.trade, changed.trader, context);
            changed.score += changed.offerAdjustment + ItemAdjustment(changed.trade, context);

            var level = Utils.LoyaltyFromScore(changed.score, cfg.clampToMaxLevel);
            if (!changedItems.ContainsKey(level)) changedItems[level] = new List<ChangedItem>();
            changedItems[level].Add(changed);
        }
    }

    public static bool HasOverride(Item item, Context context)
    {
        var overrides = context.config.algorithmicalRebalancing.explicitLoyaltyOverride;
        return overrides.trades.ContainsKey(item.Id) || overrides.items.ContainsKey(item.Template);
    }

    //Every score change that isn't decided by the rules for the type of item
    public static float TradeAdjustments(Item trade, Trader trader, Context context)
    {
        return OfferAdjustments(trade, trader, context) + ItemAdjustment(trade, context);
    }

    //Score change set in the config for the item being sold, no matter who sells it and how
    private static float ItemAdjustment(Item trade, Context context)
    {
        return context.config.algorithmicalRebalancing.explicitLoyaltyDelta.items.TryGetValue(trade.Template, out var delta)
            ? (float)delta
            : 0;
    }

    //Score changes that depend on how a specific offer is sold rather than on the item being sold
    private static float OfferAdjustments(Item trade, Trader trader, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        float delta = 0;

        if (Utils.IsQuestLocked(trade, trader, context))
        {
            delta += (float)cfg.questLockDelta;
            if (cfg.logBartersAndLocks) context.logger.Info(context.tables.Templates.Items[trade.Template].Name + " is a quest-locked item\t(Trade ID: " + trade.Id + ")");
        }

        if (Utils.IsBarterTrade(trade, trader))
        {
            delta += (float)cfg.barterDelta;
            if (cfg.logBartersAndLocks) context.logger.Info(context.tables.Templates.Items[trade.Template].Name + " is a bartered item\t(Trade ID: " + trade.Id + ")");
        }

        if (cfg.deltaByTrader.TryGetValue(trader.Base.Id, out var traderD)) delta += (float)traderD;

        if (cfg.explicitLoyaltyDelta.trades.TryGetValue(trade.Id, out var tradeD)) delta += (float)tradeD;

        return delta;
    }

    private static ChangedItem? CreateChangedItemForItem(Item item, Trader trader, IEnumerable<Item> itemsForSale, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var itemHelper = context.itemHelper;

        ChangedItem? thisItem = null;

        // AMMO
        if (cfg.ammoRules.enable)
        {
            bool ammoOrBox = false;
            string? ammo = null;
            float loyaltyScore = 0f;

            if (itemHelper.IsOfBaseclass(item.Template, BaseClasses.AMMO))
            {
                loyaltyScore = Ammo.CalculateAmmoLoyalty(item, context);
                ammo = item.Template;
                ammoOrBox = true;
            }
            else if (itemHelper.IsOfBaseclass(item.Template, BaseClasses.AMMO_BOX))
            {
                var content = context.tables.Templates.Items[item.Template].Properties?
                    .StackSlots?.FirstOrDefault()?.Properties?
                    .Filters?.FirstOrDefault()?.Filter?.FirstOrDefault();

                if (content is { } boxedAmmo && context.tables.Templates.Items.TryGetValue(boxedAmmo, out var boxedTemplate))
                {
                    ammo = boxedAmmo;
                    loyaltyScore = Ammo.ScoreAmmo(boxedTemplate, context);
                    ammoOrBox = true;
                }
                else
                {
                    context.logger.Warning($"Could not tell what ammo is inside the ammo box {item.Template}, leaving it where it is");
                }
            }

            if (ammoOrBox && ammo != null)
            {
                if (context.tables.Templates.Items.TryGetValue(ammo, out var tpl) && tpl.Properties != null)
                {
                    if (tpl.Properties.Caliber != null && !cfg.ammoRules.ignoreCalibers.Contains(tpl.Properties.Caliber))
                    {
                        thisItem = new ChangedItem(item, loyaltyScore, trader, cfg.ammoRules.logChanges, false);
                    }
                }
            }
        }

        // WEAPONS
        if (cfg.weaponRules.enable
            && itemHelper.IsOfBaseclass(item.Template, BaseClasses.WEAPON)
            && !itemHelper.IsOfBaseclass(item.Template, BaseClasses.SPECIAL_WEAPON))
        {
            var loyaltyScore = Weapon.CalculateWeaponLoyalty(item, itemsForSale.ToList(), context);
            thisItem = new ChangedItem(item, loyaltyScore, trader, cfg.weaponRules.logChanges, true);
        }

        return thisItem;
    }

    private static void PostProcessChangedItems(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;

        if (cfg.weaponRules.upshiftRules.enable) Weapon.WeaponShifting(changedItems, context);
        if (cfg.weaponRules.attachmentsFollowDefaultBuild) Weapon.FollowDefaultBuild(changedItems, context);
        if (cfg.weaponRules.advancedAttachmentsDelta != 0) Weapon.PenalizeAdvancedAttachments(changedItems, context);
    }

    private static void ApplyChanges(Dictionary<int, List<ChangedItem>> changedItems, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;

        foreach (var changesInLevel in changedItems.Values)
        {
            if (changesInLevel == null || changesInLevel.Count == 0) continue;
            foreach (var changedItem in changesInLevel)
            {
                bool doClamp = cfg.clampToMaxLevel;
                if (cfg.forceClampingOfQuestlockedItems && Utils.IsQuestLocked(changedItem.trade, changedItem.trader, context)) doClamp = true;
                if (changedItem.logChange) context.logger.Info($"Setting {context.tables.Templates.Items[changedItem.trade.Template].Name} at loyalty level {Utils.LoyaltyFromScore(changedItem.score, doClamp)} ({changedItem.score})");
                Utils.SetLoyalty(changedItem.trade.Id, changedItem.score, changedItem.trader, doClamp);
            }
        }
    }

    private static void ApplyOverrides(Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var traders = context.tables.Traders.Values;

        foreach (var trader in traders)
        {
            if (trader == null || trader.Base == null) continue;
            var loyaltyLevels = trader.Assort?.LoyalLevelItems;
            if (loyaltyLevels == null) continue;

            var itemsForSale = trader.Assort?.Items;
            if (itemsForSale == null) continue;

            if (cfg.excludeTraders.Contains(trader.Base.Id)) continue;

            foreach (var item in itemsForSale)
            {
                int? overrideVal = null;
                if (cfg.explicitLoyaltyOverride.trades.TryGetValue(item.Id, out var t)) overrideVal = t;
                if (overrideVal == null && cfg.explicitLoyaltyOverride.items.TryGetValue(item.Template, out var it)) overrideVal = it;
                if (overrideVal == null) continue;

                Utils.SetLoyalty(item.Id, overrideVal.Value, trader, cfg.clampToMaxLevel);
            }
        }
    }
}
