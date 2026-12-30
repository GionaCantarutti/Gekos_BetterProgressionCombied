using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

/// <summary>
/// Takes items out of what new profiles start with
/// </summary>
public static class StartingItemChanges
{
    //A character doesn't work without these, no matter which categories are picked
    private static readonly MongoId[] ALWAYS_KEPT =
    [
        "55d720f24bdc2d88028b456d", //Inventory
        "566abbb64bdc2d144c8b457d", //Stash
        "557596e64bdc2dc2118b4571", //Pockets
        "5448bf274bdc2dfc2f8b456a", //Secure containers
        "63da6da4784a55176c018dba", //Hideout containers
        "6a96adbd3d3dd4f0d102a724"  //Quest items
    ];

    public static bool Apply(Context context)
    {
        var removed = context.config.stashProgression.removeStartingItems.Where(id => MongoId.IsValidMongoId(id)).Select(id => new MongoId(id)).ToArray();
        if (removed.Length == 0) return true;

        foreach (var edition in context.tables.Templates.Profiles.Values)
        {
            foreach (var side in new[] { edition.Bear, edition.Usec })
            {
                if (side?.Character?.Inventory?.Items is { } items) Remove(items, removed, context);
            }
        }
        return true;
    }

    private static void Remove(List<Item> items, MongoId[] removed, Context context)
    {
        //Some of the profiles that come with the game have the same item twice
        var byId = items.DistinctBy(item => item.Id).ToDictionary(item => item.Id.ToString());

        var gone = items.Where(item =>
                Is(item, removed, context)
                && !Is(item, ALWAYS_KEPT, context)
                && context.tables.Templates.Items.GetValueOrDefault(item.Template)?.Properties?.QuestItem != true
                && !IsInstalled(item, byId, context))
            .Select(item => item.Id.ToString()).ToHashSet();

        //Whatever is inside of an item or installed on it goes with it
        bool found = true;
        while (found)
        {
            found = false;
            foreach (var item in items)
            {
                if (item.ParentId is not null && gone.Contains(item.ParentId) && gone.Add(item.Id.ToString())) found = true;
            }
        }

        items.RemoveAll(item => gone.Contains(item.Id.ToString()));
    }

    private static bool Is(Item item, MongoId[] ids, Context context)
    {
        return ids.Contains(item.Template) || context.itemHelper.IsOfBaseclasses(item.Template, ids);
    }

    //Parts of a weapon, plates of an armor and ammo in a magazine are only removed together with what they belong to
    private static bool IsInstalled(Item item, Dictionary<string, Item> byId, Context context)
    {
        if (item.ParentId is null || !byId.TryGetValue(item.ParentId, out var parent)) return false;
        if (context.itemHelper.IsOfBaseclasses(parent.Template, [ALWAYS_KEPT[0], ALWAYS_KEPT[1], ALWAYS_KEPT[2]])) return false;

        var grids = context.tables.Templates.Items.GetValueOrDefault(parent.Template)?.Properties?.Grids;
        return grids?.Any(grid => grid.Name == item.SlotId) != true;
    }
}
