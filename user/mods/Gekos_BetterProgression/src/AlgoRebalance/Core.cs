using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

public static class Core
{
    //Main entrypoint
    public static void AlgorithmicallyRebalance(Context context)
    {
        var rules = context.config.algorithmicalRebalancing;
        var changedItems = new ChangesByLevel();

        foreach (var (offer, trader) in Offers(context))
        {
            if (!HasOverride(offer, context) && ScoreOffer(offer, trader, context) is { } change) changedItems.Add(LevelOf(change.score, context), change);
        }

        if (rules.weaponRules.upshiftRules.enable) Weapon.WeaponShifting(changedItems, context);
        if (rules.weaponRules.attachmentsFollowDefaultBuild) Weapon.FollowDefaultBuild(changedItems, context);
        if (rules.weaponRules.advancedAttachmentsDelta != 0) Weapon.PenalizeAdvancedAttachments(changedItems, context);

        ApplyChanges(changedItems, context);
        ApplyOverrides(context);

        //Needs the final loyalty level of every weapon, so it has to come after everything that can move one
        if (rules.weaponRules.enable && rules.weaponRules.magazineRules.enable) Magazines.Rebalance(context);

        if (rules.ammoRules.craftSettings.enable) Ammo.RebalanceAmmoCrafts(context);
    }

    /// <summary>Everything that is sold by the traders that get rebalanced. Parts that come with an offer, such as the attachments of a gun, aren't offers themselves</summary>
    public static IEnumerable<(Item offer, Trader trader)> Offers(Context context)
    {
        return context.tables.Traders.Values
            .Where(trader => trader?.Base is not null && trader.Assort?.Items is not null && trader.Assort.LoyalLevelItems is not null)
            .Where(trader => !context.config.algorithmicalRebalancing.excludeTraders.Contains(trader.Base.Id))
            .SelectMany(trader => trader.Assort.Items.Where(Utils.IsOffer).Select(offer => (offer, trader)))
            .Where(entry => context.tables.Templates.Items.ContainsKey(entry.offer.Template));
    }

    public static bool IsWeapon(MongoId template, Context context)
    {
        return context.itemHelper.IsOfBaseclass(template, BaseClasses.WEAPON) && !context.itemHelper.IsOfBaseclass(template, BaseClasses.SPECIAL_WEAPON);
    }

    public static int LevelOf(Score score, Context context) => Utils.LoyaltyFromScore(score.Value, context.config.algorithmicalRebalancing.clampToMaxLevel, context);

    //Offers behind a quest can be kept within the levels that exist even if the other ones aren't
    public static bool IsCapped(Item offer, Trader trader, Context context)
    {
        var rules = context.config.algorithmicalRebalancing;
        return rules.clampToMaxLevel || (rules.forceClampingOfQuestlockedItems && Utils.IsQuestLocked(offer, trader));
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

        if (Utils.IsQuestLocked(trade, trader)) Adjust("Quest locked", cfg.questLockDelta, "quest-locked");
        if (Utils.IsBarterTrade(trade, trader)) Adjust("Barter", cfg.barterDelta, "bartered");

        void Adjust(string reason, double delta, string kind)
        {
            score.Add(reason, delta);
            if (context.config.dev.logBartersAndQuestLocks) context.logger.Info($"{context.tables.Templates.Items[trade.Template].Name} is a {kind} item\t(Trade ID: {trade.Id})");
        }

        if (cfg.deltaByTrader.TryGetValue(trader.Base.Id, out var traderD)) score.Add("Sold by", traderD, trader.Base.Id);

        if (cfg.explicitLoyaltyDelta.trades.TryGetValue(trade.Id, out var tradeD)) score.Add("Exception for this offer", tradeD);
    }

    //Null for everything that the rules aren't about
    private static ChangedItem? ScoreOffer(Item offer, Trader trader, Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var template = context.tables.Templates.Items[offer.Template];
        ChangedItem change;

        if (cfg.ammoRules.enable && Ammo.SoldAs(template, context) is { Properties.Caliber: { } caliber } ammo && !cfg.ammoRules.ignoreCalibers.Contains(caliber))
        {
            change = new ChangedItem(offer, Ammo.ScoreAmmo(ammo, context), trader, false, context.config.dev.logAmmoLevels);
        }
        else if (cfg.weaponRules.enable && IsWeapon(offer.Template, context) && !cfg.weaponRules.ignoreCalibers.Contains(template.Properties?.AmmoCaliber ?? ""))
        {
            change = new ChangedItem(offer, Weapon.ScoreWeapon(template, context), trader, true, context.config.dev.logWeaponLevels);
        }
        else return null;

        double before = change.score.Value;
        AddOfferAdjustments(change.score, offer, trader, context);
        change.offerAdjustment = change.score.Value - before;
        AddItemAdjustment(change.score, offer, context);
        return change;
    }

    private static void ApplyChanges(ChangesByLevel changedItems, Context context)
    {
        foreach (var change in changedItems.Values.SelectMany(changes => changes))
        {
            bool isCapped = IsCapped(change.trade, change.trader, context);
            if (change.logChange) context.logger.Info($"Setting {context.tables.Templates.Items[change.trade.Template].Name} at loyalty level {Utils.LoyaltyFromScore(change.score.Value, isCapped, context)} ({change.score.Value})");
            Utils.SetLoyalty(change.trade.Id, new ScoredOffer(change.score, false), change.trader, isCapped, context);
        }
    }

    private static void ApplyOverrides(Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;

        foreach (var (offer, trader) in Offers(context))
        {
            if (!cfg.explicitLoyaltyOverride.trades.TryGetValue(offer.Id, out int level) && !cfg.explicitLoyaltyOverride.items.TryGetValue(offer.Template, out level)) continue;

            var score = new Score();
            score.Add("Level set by hand", level);
            Utils.SetLoyalty(offer.Id, new ScoredOffer(score, true), trader, cfg.clampToMaxLevel, context);
        }
    }
}
