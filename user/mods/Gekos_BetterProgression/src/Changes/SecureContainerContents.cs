using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

/// <summary>
/// Runs on every profile that the server loads. When a secure container got smaller, whatever is in the part that is gone would be lost.
/// It's moved to free space in the same container or, if there is none, to the sorting table
/// </summary>
[Injectable]
public class SecureContainerContents(Context context) : SaveLoadRouter
{
    private const int SORTING_TABLE_WIDTH = 10;
    private const int SORTING_TABLE_HEIGHT = 45;

    protected override IEnumerable<HandledRoute> GetHandledRoutes() => [new HandledRoute("gekos-secure-containers", false)];

    protected override SptProfile HandleLoadInternal(SptProfile profile)
    {
        if (!context.IsInitialized || !context.config.secureContainerProgression.enable) return profile;

        try
        {
            int moved = MoveWhatDoesNotFit(profile.CharacterData?.PmcData?.Inventory);
            if (moved > 0) context.logger.Info($"Moved {moved} items that no longer fit in the secure container of one of the profiles. If they aren't in it anymore, look in the sorting table");
        }
        catch (Exception ex)
        {
            context.logger.Error($"Failed to check the contents of a secure container: {ex.Message}");
        }
        return profile;
    }

    public int MoveWhatDoesNotFit(BotBaseInventory? inventory)
    {
        if (inventory?.Items is not { } items) return 0;

        var resized = context.config.secureContainerProgression.sizeChanges.Keys
            .SelectMany(id => Utils.WithVariants(id, context)).ToHashSet();

        int moved = 0;
        foreach (var container in items.Where(item => resized.Contains(item.Template.ToString())).ToList())
        {
            var grids = context.tables.Templates.Items.GetValueOrDefault(container.Template)?.Properties?.Grids?
                .Where(grid => grid.Name is not null && grid.Properties?.CellsH > 0 && grid.Properties?.CellsV > 0)
                .Select(grid => (name: grid.Name!, map: Map(grid.Properties!.CellsH!.Value, grid.Properties.CellsV!.Value))).ToList();
            if (grids is null || grids.Count == 0) continue;

            var homeless = new List<Item>();
            foreach (var item in items.Where(item => item.ParentId == container.Id.ToString()))
            {
                //Grids get new names when their size is changed. The first one takes over whatever was in one that doesn't exist anymore
                var grid = grids.FirstOrDefault(grid => grid.name == item.SlotId, grids[0]);
                if (TryStay(items, item, grid.map)) item.SlotId = grid.name;
                else homeless.Add(item);
            }

            foreach (var item in homeless)
            {
                if (grids.Any(grid => TryPut(items, item, grid.map, container.Id, grid.name)) || TryPutOnSortingTable(inventory, item)) moved++;
                else context.logger.Warning($"There's no space left for item {item.Id} from a secure container that got smaller");
            }
        }
        return moved;
    }

    private bool TryPutOnSortingTable(BotBaseInventory inventory, Item item)
    {
        if (inventory.SortingTable is not { } table) return false;

        var map = Map(SORTING_TABLE_WIDTH, SORTING_TABLE_HEIGHT);
        foreach (var other in inventory.Items!.Where(other => other.ParentId == table.ToString())) TryStay(inventory.Items!, other, map);
        return TryPut(inventory.Items!, item, map, table, "hideout");
    }

    //Rows first, like the ones that the server uses
    private static int[,] Map(int width, int height) => new int[height, width];

    //False if where the item is doesn't exist or is already taken
    private bool TryStay(List<Item> items, Item item, int[,] map)
    {
        if (item.GetParsedLocation() is not { X: { } x, Y: { } y } location) return false;

        var (width, height) = SizeOf(items, item);
        if (location.R == ItemRotation.Vertical) (width, height) = (height, width);
        if (x < 0 || y < 0 || x + width > map.GetLength(1) || y + height > map.GetLength(0)) return false;

        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                if (map[row, column] != 0) return false;
            }
        }
        Fill(map, x, y, width, height);
        return true;
    }

    private bool TryPut(List<Item> items, Item item, int[,] map, MongoId parent, string grid)
    {
        var (width, height) = SizeOf(items, item);
        var place = map.FindSlotForItem(width, height);
        if (place.Success != true) return false;

        bool rotated = place.Rotation == true;
        Fill(map, place.X!.Value, place.Y!.Value, rotated ? height : width, rotated ? width : height);

        item.ParentId = parent.ToString();
        item.SlotId = grid;
        item.Location = new ItemLocationOrIndex(new ItemLocation
        {
            X = place.X,
            Y = place.Y,
            R = rotated ? ItemRotation.Vertical : ItemRotation.Horizontal,
            Rotation = rotated
        });
        return true;
    }

    private static void Fill(int[,] map, int x, int y, int width, int height)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++) map[row, column] = 1;
        }
    }

    private (int width, int height) SizeOf(List<Item> items, Item item)
    {
        var size = context.itemHelper.GetItemSize(items.GetItemWithChildren(item.Id, true), item.Id);
        return size is null ? (1, 1) : (size.Width, size.Height);
    }
}
