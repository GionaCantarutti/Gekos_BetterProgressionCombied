using System.Security.Cryptography;
using System.Text;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Changes;

public class SecureContainerChanges()
{
    public static bool Apply(Context context)
    {
        if (context.config.secureContainerProgression.changeSizes) ApplySizeChanges(context);
        ApplyAdditionalQuestRewards(context);
        ApplyStarterContainer(context);

        return true;
    }

    public static void ApplyAdditionalQuestRewards(Context context)
    {
        Utils.ApplyAdditionalQuestRewards(context, context.advancedConfig.advancedSecureContainerChanges.additionalQuestRewards);
    }

    public static void ApplySizeChanges(Context context)
    {
        foreach (KeyValuePair<string, int[][]> item in context.config.secureContainerProgression.sizeChanges)
        {
            foreach (var containerId in Utils.WithVariants(item.Key, context))
            {
                ApplyGrids(context, containerId, item.Value, containerId != item.Key);
            }
        }
    }

    private static void ApplyGrids(Context context, string containerId, int[][] gridSizes, bool isVariant)
    {
        if (!context.tables.Templates.Items.TryGetValue(containerId, out var containerItem))
        {
            context.logger.Warning($"Skipping container {containerId}: it doesn't exist");
            return;
        }

        List<Grid>? oldGrids = containerItem.Properties?.Grids?.ToList();

        if (containerItem.Properties is null || oldGrids is null || oldGrids.Count == 0)
        {
            context.logger.Warning($"Skipping container {containerId}: it has no grids");
            return;
        }

        //The grids get replaced, so it can't be undone afterwards
        if (oldGrids.Any(grid => context.svm?.Owns(grid.Properties) == true)) return;

        if (gridSizes is null || gridSizes.Length == 0 || gridSizes.Any((size) => size is not { Length: >= 2 }))
        {
            context.logger.Warning($"Skipping container {containerId}: sizes must look like [[width, height], ...]");
            return;
        }

        Grid gridTemplate = oldGrids[0];
        List<Grid> newGrids = new();

        for (int i = 0; i < gridSizes.Length; i++)
        {
            //Saved items remember the name of the grid they're in. Variants keep the name of their first grid
            //so that anything already stored in them doesn't get lost
            string name = (i + 1).ToString();
            if (isVariant && i == 0 && gridTemplate.Name is not null) name = gridTemplate.Name;

            newGrids.Add(new Grid
            {
                Name = name,
                Id = GridId(containerId, i),
                Parent = containerId,
                Properties = new GridProperties
                {
                    Filters = gridTemplate.Properties?.Filters,
                    CellsH = gridSizes[i][0],
                    CellsV = gridSizes[i][1],
                    MinCount = 0,
                    MaxCount = 0,
                    MaxWeight = 0,
                    IsSortingTable = false
                },
                Prototype = "55d329c24bdc2d892f8b4567"
            });
        }

        containerItem.Properties.Grids = newGrids;
    }

    //Unique for every grid and identical between server restarts
    private static string GridId(string containerId, int index)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"geko-grid:{containerId}:{index}"));
        return Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }

    public static void ApplyStarterContainer(Context context)
    {
        Dictionary<string, ProfileSides> profileTemplates = context.tables.Templates.Profiles;
        foreach (KeyValuePair<string, ProfileSides> item in profileTemplates)
        {
            Item? bearContainer = item.Value.Bear?.Character?.Inventory?.Items?.Find((Item x) => (x.SlotId == "SecuredContainer"));
            if (bearContainer is not null)
            {
                bearContainer.Template = context.config.secureContainerProgression.starterContainer;
            }

            Item? usecContainer = item.Value.Usec?.Character?.Inventory?.Items?.Find((Item x) => (x.SlotId == "SecuredContainer"));
            if (usecContainer is not null)
            {
                usecContainer.Template = context.config.secureContainerProgression.starterContainer;
            }
        }
    }
}
