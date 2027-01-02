using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace GekosBetterProgression.Changes;

public class FleaChanges()
{
    public static bool Apply(Context context, RagfairConfig ragfairConfig)
    {
        Dictionary<MongoId, TemplateItem> allItems = context.tables.Templates.Items;

        bool allowKeys = context.config.fleaMarketChanges.stillAllowKeys;

        foreach (KeyValuePair<MongoId, TemplateItem> item in allItems)
        {
            bool allowed = context.config.fleaMarketChanges.fleaWhitelist.Contains(item.Key);
            
            bool isAKey = context.itemHelper.IsOfBaseclass(item.Key, BaseClasses.KEY);
            bool isSoldOnFleaByDefault = item.Value.Properties.CanSellOnRagfair.Equals(true); //ToDo: config option to ignore this?

            if (allowKeys && isAKey && isSoldOnFleaByDefault)
            {
                allowed = true;
            }

            item.Value.Properties.CanRequireOnRagfair = allowed && item.Value.Properties.CanRequireOnRagfair.Equals(true);
            item.Value.Properties.CanSellOnRagfair = allowed;
        }

        //The server only honours the per item flea restrictions while this list is enabled
        if (!ragfairConfig.Dynamic.Blacklist.EnableBsgList)
        {
            context.logger.Warning("The flea market can't be disabled because another mod turned off the BSG flea blacklist. If you use SVM, check the \"Disable BSG Flea market blacklist\" option in its Flea Market section");
        }

        return true;

    }
}
