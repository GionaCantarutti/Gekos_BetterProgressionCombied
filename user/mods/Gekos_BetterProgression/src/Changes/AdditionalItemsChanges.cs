using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Changes;

public static class AdditionalItemsChanges 
{
    public static bool Apply(Context context)
    {
        Dictionary<string, List<StimulatorBuff>> buffDatabase = context.tables.Globals.Configuration.Health.Effects.Stimulator.Buffs;
        Dictionary<MongoId, TemplateItem> itemDatabase = context.tables.Templates.Items;

        foreach (var buff in context.advancedConfig.customBuffs)
        {
            buffDatabase[buff.Key] = buff.Value;
        }

        foreach (var item in context.advancedConfig.customItems)
        {
            itemDatabase[item.Key] = item.Value;
        }

        foreach (var item in context.advancedConfig.customLocales)
        {
            Utils.AddToLocale(context, item.Key, item.Value);
        }

        return true;
    }
}
