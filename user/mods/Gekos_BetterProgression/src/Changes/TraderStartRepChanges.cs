using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Changes;

public static class TraderStartRepChanges
{ 
    public static bool Apply(Context context)
    {
        var config = context.config.overrideInitialStanding;

        foreach (KeyValuePair<string, ProfileSides> item in context.tables.Templates.Profiles)
        {
            foreach (var template in new TemplateSide[] { item.Value.Bear, item.Value.Usec })
            {
                if (config.changeDefault)
                {
                    template.Trader.InitialStanding["default"] = config.defaultOverride;

                    foreach (var traderId in context.tables.Traders.Keys)
                    {
                        template.Trader.InitialStanding[traderId] = config.defaultOverride;
                    }
                }

                foreach (var traderStanding in config.individualOverrides)
                {
                    template.Trader.InitialStanding[traderStanding.Key] = traderStanding.Value;
                }
            }
        }

        return true;
    }
}