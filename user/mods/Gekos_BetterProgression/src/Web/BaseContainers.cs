using SPTarkov.DI.Annotations;

namespace GekosBetterProgression.Web;

/// <summary>
/// Remembers how big containers are in the base game, to compare the sizes in the settings with
/// </summary>
[Injectable(InjectionType.Singleton)]
public class BaseContainers
{
    private readonly Dictionary<string, int[][]> sizes = new();

    //Has to be called before the mod changes anything
    public void Capture(Context context)
    {
        foreach (var (id, item) in context.tables.Templates.Items)
        {
            var grids = item.Properties?.Grids?.Select(grid => new[] { grid.Properties?.CellsH ?? 0, grid.Properties?.CellsV ?? 0 }).ToArray();
            if (grids is { Length: > 0 }) sizes[id] = grids;
        }
    }

    public int[][] SizesOf(string container) => sizes.GetValueOrDefault(container, []);
}
