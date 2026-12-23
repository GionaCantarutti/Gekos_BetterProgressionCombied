using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using GekosBetterProgression.Changes;

namespace GekosBetterProgression.Web;

public record BaseRequirement(string Item, int Count);
public record BaseLoyalty(string Trader, int Level);
public record BaseStage(int Level, List<BaseRequirement> Items, List<BaseLoyalty> Loyalty);
public record BaseArea(HideoutAreas Type, List<BaseStage> Stages);

/// <summary>
/// Remembers how things were before the mod changed them, to compare the settings with
/// </summary>
[Injectable(InjectionType.Singleton)]
public class BaseGame
{
    private const string ALL_KEYS = "5b47574386f77428ca22b342";

    private readonly Dictionary<string, int[][]> sizes = new();

    public List<BaseArea> Areas { get; } = [];

    /// <summary>How many lines each level of the stash has</summary>
    public int[] StashSizes { get; private set; } = [];

    public double BitcoinSeconds { get; private set; }
    public double GpuBoostRate { get; private set; }
    public int BitcoinCapacity { get; private set; }
    public double BitcoinValue { get; private set; }

    public int FleaLevel { get; private set; }

    /// <summary>The level each category of the flea market unlocks at, by ID of the category</summary>
    public Dictionary<string, int> FleaCategories { get; } = new();

    /// <summary>The categories above that are made of keys</summary>
    public HashSet<string> KeyCategories { get; } = [];

    /// <summary>What a new profile of the standard edition starts with, for each trader</summary>
    public Dictionary<string, double> Standing { get; } = new();

    //Has to be called before the mod changes anything
    public void Capture(Context context)
    {
        var tables = context.tables;

        foreach (var (id, item) in tables.Templates.Items)
        {
            var grids = item.Properties?.Grids?.Select(grid => new[] { grid.Properties?.CellsH ?? 0, grid.Properties?.CellsV ?? 0 }).ToArray();
            if (grids is { Length: > 0 }) sizes[id] = grids;
        }
        StashSizes = StashChanges.STASHES.Select(stash => SizesOf(stash).FirstOrDefault()?[1] ?? 0).ToArray();

        foreach (var area in tables.Hideout.Areas)
        {
            var stages = (area.Stages ?? []).Select(stage => new BaseStage(
                int.TryParse(stage.Key, out int level) ? level : 0,
                stage.Value.Requirements.Where(needed => needed.Count is > 0 && needed.Type == "Item").Select(needed => new BaseRequirement(needed.TemplateId, needed.Count!.Value)).ToList(),
                stage.Value.Requirements.Where(needed => needed.LoyaltyLevel is not null).Select(needed => new BaseLoyalty(needed.TraderId, needed.LoyaltyLevel!.Value)).ToList()));
            Areas.Add(new BaseArea(area.Type, stages.OrderBy(stage => stage.Level).ToList()));
        }

        var bitcoin = tables.Hideout.Production.Recipes?.FirstOrDefault(recipe => recipe.EndProduct == ItemTpl.BARTER_PHYSICAL_BITCOIN);
        BitcoinSeconds = bitcoin?.ProductionTime ?? 0;
        BitcoinCapacity = (int)(bitcoin?.ProductionLimitCount ?? 0);
        BitcoinValue = tables.Templates.Handbook.Items.FirstOrDefault(item => item.Id == ItemTpl.BARTER_PHYSICAL_BITCOIN)?.Price ?? 0;
        GpuBoostRate = tables.Hideout.Settings.GpuBoostRate ?? 0;

        FleaLevel = (int)tables.Globals.Configuration.RagFair.MinUserLevel;
        foreach (var category in tables.Templates.Handbook.Categories)
        {
            if (category.RagfairLevelToTrade is { } level) FleaCategories[category.Id] = level;
        }

        var parents = tables.Templates.Handbook.Categories.ToDictionary(category => (string)category.Id, category => category.ParentId?.ToString());
        foreach (string category in FleaCategories.Keys)
        {
            string? parent = category;
            while (parent is not null && parent != ALL_KEYS) parent = parents.GetValueOrDefault(parent);
            if (parent is not null) KeyCategories.Add(category);
        }

        var starting = tables.Templates.Profiles.GetValueOrDefault("Standard")?.Bear?.Trader?.InitialStanding ?? [];
        foreach (string trader in tables.Traders.Keys) Standing[trader] = starting.GetValueOrDefault(trader) ?? starting.GetValueOrDefault("default") ?? 0;
    }

    public int[][] SizesOf(string container) => sizes.GetValueOrDefault(container, []);
}
