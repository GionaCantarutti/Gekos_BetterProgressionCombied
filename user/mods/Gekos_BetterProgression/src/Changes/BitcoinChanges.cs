using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

public static class BitcoinChanges
{
    public static void ApplyValue(Context context)
    {
        if (!context.config.bitcoinChanges.overrideValue) return;
        context.tables.Templates.Handbook.Items.First(item => item.Id == ItemTpl.BARTER_PHYSICAL_BITCOIN).Price = context.config.bitcoinChanges.value;
    }

    public static void ApplyFarm(Context context)
    {
        var config = context.config.bitcoinChanges;
        if (!config.changeProduction) return;

        foreach (var craft in (context.tables.Hideout.Production.Recipes ?? []).Where(craft => craft.EndProduct == ItemTpl.BARTER_PHYSICAL_BITCOIN))
        {
            craft.ProductionTime = Math.Round((double)craft.ProductionTime / config.btcFarmSpeedMult);
            craft.ProductionLimitCount = config.btcCapacity;
        }

        context.tables.Hideout.Settings.GpuBoostRate = config.gpuBoostRate;
    }

    public static void ApplyTrades(Context context)
    {
        if (!context.config.bitcoinChanges.cannotBuyGPU) return;

        foreach (var trader in context.tables.Traders.Values)
        {
            trader.Assort?.Items.RemoveAll(item => item.Template == ItemTpl.BARTER_GRAPHICS_CARD && !Utils.IsBarterTrade(item, trader));
        }
    }
}
