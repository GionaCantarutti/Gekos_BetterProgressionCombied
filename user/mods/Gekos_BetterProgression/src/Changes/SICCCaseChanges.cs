using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

public static class SICCCaseChanges
{
    public static void Apply(Context context)
    {
        var config = context.config.misc.siccBuffs;

        var allowed = FilterOf(ItemTpl.CONTAINER_SICC, context)?.Filter?.ToHashSet() ?? throw new Exception("the container has no list of what fits in it");
        if (config.canHoldWhatDocsCan) allowed.UnionWith(FilterOf(ItemTpl.CONTAINER_DOCUMENT_CASE, context)?.Filter ?? []);
        allowed.UnionWith(config.additionalWhitelistedItems.Select(item => new MongoId(item)));

        foreach (var containerId in Utils.WithVariants(ItemTpl.CONTAINER_SICC, context))
        {
            if (FilterOf(containerId, context) is { } filter) filter.Filter = [.. allowed];
        }
    }

    private static GridFilter? FilterOf(MongoId container, Context context)
    {
        return context.tables.Templates.Items.GetValueOrDefault(container)?.Properties?.Grids?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault();
    }
}
