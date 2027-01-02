using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

public static class StashChanges
{
    //Ordered by stash level, the first one being level 1
    public static readonly MongoId[] STASHES = [
        ItemTpl.STASH_STANDARD_STASH_10X30,
        ItemTpl.STASH_LEFT_BEHIND_STASH_10X40,
        ItemTpl.STASH_PREPARE_FOR_ESCAPE_STASH_10X50,
        ItemTpl.STASH_EDGE_OF_DARKNESS_STASH_10X68,
        ItemTpl.STASH_THE_UNHEARD_EDITION_STASH_10X72
    ];

    private const string STASH_BONUS_ID = "64f5b9e5fa34f11b380756c0";

    public static void Apply(Context context)
    {
        var config = context.config.stashProgression;
        int startingLevel = Math.Clamp(config.startingStashLevel, 1, STASHES.Length);
        var startingStash = STASHES[startingLevel - 1];

        foreach (var character in Utils.StartingSides(context).Select(side => side.Character!))
        {
            character.Hideout!.Areas!.Find(area => area.Type == HideoutAreas.Stash)!.Level = startingLevel;
            foreach (var stash in character.Inventory!.Items!.Where(item => STASHES.Contains(item.Template))) stash.Template = startingStash;

            character.Bonuses!.RemoveAll(bonus => bonus.Type == BonusType.StashSize);
            character.Bonuses.Add(new Bonus { Id = STASH_BONUS_ID, TemplateId = startingStash, Type = BonusType.StashSize });
        }

        if (config.changeStashSizes)
        {
            foreach (var (stash, rows) in STASHES.Zip(config.stashSizes)) context.tables.Templates.Items[stash].Properties!.Grids!.First().Properties!.CellsV = rows;
        }

        var upgrades = context.tables.Hideout.Areas.Find(area => area.Type == HideoutAreas.Stash)!.Stages!.Values;
        foreach (var needed in upgrades.SelectMany(stage => stage.Requirements))
        {
            if (needed.Count is { } cost && Utils.IsCurrency(needed.TemplateId)) needed.Count = ScaleCost(cost, config.stashUpgradeCostFactor);
            if (needed.LoyaltyLevel is { } level) needed.LoyaltyLevel = ShiftLoyalty(level, config.stashUpgradeLoyaltyDelta);
        }
    }

    public static int ShiftLoyalty(int level, int delta) => Math.Max(1, level + delta);

    //The multiplication has to happen before the rounding, otherwise factors below 0.5 make upgrades free
    public static int ScaleCost(int cost, double factor)
    {
        if (cost <= 0 || factor <= 0) return 0;
        return Math.Max(1, (int)Math.Round(cost * factor, MidpointRounding.AwayFromZero));
    }
}