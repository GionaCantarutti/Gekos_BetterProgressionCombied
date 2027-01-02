using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace GekosBetterProgression.Changes;

/// <summary>Runs before any mod had a chance to add crafts, to know which ones belong to the game. The server skips anything with a lower priority than this</summary>
[Injectable(TypePriority = OnLoadOrder.Watermark)]
public class BaseCraftsLoader(Context context, HideoutTable hideout, HideoutConfig hideoutConfig) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        context.baseCrafts.UnionWith((hideout.Production.Recipes ?? []).Select(craft => craft.Id));
        //The server only adds these later on, but they're crafts of the game as well
        context.baseCrafts.UnionWith(hideoutConfig.HideoutCraftsToAdd.Select(craft => craft.NewId));
        return Task.CompletedTask;
    }
}

internal class CraftingChanges()
{
    /// <summary>If the multipliers for amounts and times apply to a craft</summary>
    public static bool IsMultiplied(HideoutProduction craft, GekoConfig.Misc.CraftMultipliers config, Context context)
    {
        if (!config.enable) return false;
        if (config.ignoreModdedCrafts && !context.baseCrafts.Contains(craft.Id)) return false;

        return !config.exceptions.Contains(craft.EndProduct) && !ArenaCrateChanges.UNLOCKED.ContainsValue(craft.EndProduct);
    }

    public static bool Apply(Context context)
    {
        List<HideoutProduction>? crafts = context.tables.Hideout.Production.Recipes?.FindAll(craft => IsMultiplied(craft, context.config.misc.craftMultipliers, context));

        if (crafts is null)
        {
            context.logger.Error("Failed to fetch hideout crafts");
            return false;
        }

        var multipliers = context.config.misc.craftMultipliers;

        foreach (var craft in crafts.Where(context.IsFirstChange))
        {
            if (craft.Count > 0)
            {
                craft.Count = ScaleCount(craft.Count, (float)multipliers.amount);
            }
            craft.ProductionTime *= (float)multipliers.time;
        }

        return true;
        
    }

    //Rounds the final amount rather than the multiplier, and never goes below a single item
    public static int ScaleCount(int count, float multiplier) => Math.Max(1, (int)Math.Round(count * multiplier, MidpointRounding.AwayFromZero));
}
