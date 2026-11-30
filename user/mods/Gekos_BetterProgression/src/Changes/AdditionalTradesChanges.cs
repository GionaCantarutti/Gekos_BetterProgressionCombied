using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Changes;

public static class AdditionalTradesChanges 
{
    public static bool Apply(Context context)
    {
        foreach (var (traderId, trades) in context.advancedConfig.customTrades)
        {
            foreach (var trade in trades)
            {
                try
                {
                    AddTrade(context, traderId, trade);
                }
                catch (Exception ex)
                {
                    context.logger.Warning($"Skipping a custom trade of trader {traderId}: {ex.Message}");
                }
            }
        }

        return true;
    }

    private static void AddTrade(Context context, string traderId, AdvancedConfig.CustomTrade trade)
    {
        if (!context.tables.Traders.TryGetValue(traderId, out var trader))
        {
            context.logger.Warning($"Skipping a custom trade: trader {traderId} doesn't exist");
            return;
        }

        //Check for clashes up front so that a bad trade doesn't end up added only in part
        if (trade.barterScheme.Keys.Any(id => trader.Assort.BarterScheme.ContainsKey(id))
            || trade.loyalLevelItems.Keys.Any(id => trader.Assort.LoyalLevelItems.ContainsKey(id)))
        {
            context.logger.Warning($"Skipping a custom trade of trader {traderId}: its trade ID is already in use");
            return;
        }

        trader.Assort.Items.AddRange(trade.items);

        foreach (var barter in trade.barterScheme)
        {
            trader.Assort.BarterScheme.Add(barter.Key, barter.Value);
        }

        foreach (var loyalty in trade.loyalLevelItems)
        {
            trader.Assort.LoyalLevelItems.Add(loyalty.Key, loyalty.Value);
        }

        foreach (var (lockKey, questLock) in trade.questLocks)
        {
            //The key of a quest lock is the ID of the trade it locks
            var item = trade.items.FirstOrDefault(i => i.Id == lockKey);
            string tradeId = lockKey;

            if (item is null)
            {
                tradeId = trade.barterScheme.First().Key;
                item = trade.items.First();
            }

            Utils.LockBehindQuest(context, traderId, tradeId, item.Template, questLock);
        }
    }
}
