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
            double before = changed.score.Value;
            AddOfferAdjustments(changed.score, changed.trade, changed.trader, context);
            changed.offerAdjustment = changed.score.Value - before;
            AddItemAdjustment(changed.score, changed.trade, context);

            var level = Utils.LoyaltyFromScore(changed.score.Value, cfg.clampToMaxLevel, context);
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
    public static void AddTradeAdjustments(Score score, Item trade, Trader trader, Context context)
    {
        AddOfferAdjustments(score, trade, trader, context);
        AddItemAdjustment(score, trade, context);
    }

    //Score change set in the config for the item being sold, no matter who sells it and how
    private static void AddItemAdjustment(Score score, Item trade, Context context)
    {
        if (context.config.algorithmicalRebalancing.explicitLoyaltyDelta.items.TryGetValue(trade.Template, out var delta)) score.Add("Exception for this item", delta);
    }

    //Score changes that depend on how a specific offer is sold rather than on the item being sold
    private static void AddOfferAdjustments(Score score, Item trade, Trader trader, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        bool log = context.config.dev.logBartersAndQuestLocks;

        if (Utils.IsQuestLocked(trade, trader, context))
        {
            score.Add("Quest locked", cfg.questLockDelta);
            if (log) context.logger.Info(context.tables.Templates.Items[trade.Template].Name + " is a quest-locked item\t(Trade ID: " + trade.Id + ")");
        }

        if (Utils.IsBarterTrade(trade, trader))
        {
            score.Add("Barter", cfg.barterDelta);
            if (log) context.logger.Info(context.tables.Templates.Items[trade.Template].Name + " is a bartered item\t(Trade ID: " + trade.Id + ")");
        }

        if (cfg.deltaByTrader.TryGetValue(trader.Base.Id, out var traderD)) score.Add("Sold by", traderD, trader.Base.Id);

        if (cfg.explicitLoyaltyDelta.trades.TryGetValue(trade.Id, out var tradeD)) score.Add("Exception for this offer", tradeD);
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
            var loyaltyScore = new Score();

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
                        thisItem = new ChangedItem(item, loyaltyScore, trader, context.config.dev.logAmmoLevels, false);
                    }
                }
            }
        }

        // WEAPONS
        if (cfg.weaponRules.enable
            && itemHelper.IsOfBaseclass(item.Template, BaseClasses.WEAPON)
            && !itemHelper.IsOfBaseclass(item.Template, BaseClasses.SPECIAL_WEAPON)
            && !cfg.weaponRules.ignoreCalibers.Contains(context.tables.Templates.Items[item.Template].Properties?.AmmoCaliber ?? ""))
        {
            var loyaltyScore = Weapon.CalculateWeaponLoyalty(item, itemsForSale.ToList(), context);
            thisItem = new ChangedItem(item, loyaltyScore, trader, context.config.dev.logWeaponLevels, true);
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
                if (changedItem.logChange) context.logger.Info($"Setting {context.tables.Templates.Items[changedItem.trade.Template].Name} at loyalty level {Utils.LoyaltyFromScore(changedItem.score.Value, doClamp, context)} ({changedItem.score.Value})");
                Utils.SetLoyalty(changedItem.trade.Id, new ScoredOffer(changedItem.score, false), changedItem.trader, doClamp, context);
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

                var score = new Score();
                score.Add("Level set by hand", overrideVal.Value);
                Utils.SetLoyalty(item.Id, new ScoredOffer(score, true), trader, cfg.clampToMaxLevel, context);
            }
        }
    }
}
