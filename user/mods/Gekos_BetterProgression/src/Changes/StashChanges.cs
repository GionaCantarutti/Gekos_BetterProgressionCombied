using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Hideout;

namespace GekosBetterProgression.Changes;

// NOTE: Most of this is just dumbly translated legacy code, apologies if this sucks!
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

    public static bool Apply(Context context)
    {
        int startingLevel = Math.Clamp(context.config.stashProgression.startingStashLevel, 1, STASHES.Length);
        MongoId startingStash = STASHES[startingLevel - 1];

        foreach (var profile in context.tables.Templates.Profiles)
        {
            foreach (var side in new TemplateSide[] { profile.Value.Bear, profile.Value.Usec })
            {
                BotHideoutArea? hideoutArea = side.Character.Hideout.Areas.Find((area) => area.Type == HideoutAreas.Stash);
                hideoutArea.Level = startingLevel;

                List<Item> startingStashItems = side.Character.Inventory.Items.FindAll((i) => STASHES.Contains(i.Template));
                foreach (var item in startingStashItems)
                {
                    item.Template = startingStash;
                }

                side.Character.Bonuses = side.Character.Bonuses.FindAll((bonus) => bonus.Type != BonusType.StashSize);
                side.Character.Bonuses.Add(new Bonus
                {
                    Id = STASH_BONUS_ID,
                    TemplateId = startingStash,
                    Type = BonusType.StashSize
                });
            }
        }

        Dictionary<MongoId, int> stashUpdates = new()
        {
            { ItemTpl.STASH_STANDARD_STASH_10X30, context.config.stashProgression.stashSizes[0] },
            { ItemTpl.STASH_LEFT_BEHIND_STASH_10X40, context.config.stashProgression.stashSizes[1] },
            { ItemTpl.STASH_PREPARE_FOR_ESCAPE_STASH_10X50, context.config.stashProgression.stashSizes[2] },
            { ItemTpl.STASH_EDGE_OF_DARKNESS_STASH_10X68, context.config.stashProgression.stashSizes[3] },
            { ItemTpl.STASH_THE_UNHEARD_EDITION_STASH_10X72, context.config.stashProgression.stashSizes[4] }
        };

        foreach (var stashUpdate in stashUpdates.Where(_ => context.config.stashProgression.changeStashSizes))
        {
            TemplateItem stashItem = context.tables.Templates.Items[stashUpdate.Key];
            GridProperties? stashProperties = stashItem.Properties.Grids.First().Properties;
            stashProperties.CellsV = stashUpdate.Value;
        }

        Dictionary<string, Stage>? hideoutStashStages = context.tables.Hideout.Areas.Find((area) => area.Type == HideoutAreas.Stash).Stages;
        foreach (var stage in hideoutStashStages.Values)
        {
            var currencyRequirements = stage.Requirements.FindAll((req) => Utils.IsCurrency(req.TemplateId) && req.Count != null);
            foreach (var currencyRequirement in currencyRequirements)
            {
                currencyRequirement.Count = ScaleCost(currencyRequirement.Count!.Value, context.config.stashProgression.stashUpgradeCostFactor);
            }

            var loyaltyReqs = stage.Requirements.FindAll((req) => req.LoyaltyLevel != null);
            foreach (var loyaltyReq in loyaltyReqs)
            {
                loyaltyReq.LoyaltyLevel = ShiftLoyalty(loyaltyReq.LoyaltyLevel!.Value, context.config.stashProgression.stashUpgradeLoyaltyDelta);
            }
        }

        return true;
    }

    public static int ShiftLoyalty(int level, int delta) => Math.Max(1, level + delta);

    //The multiplication has to happen before the rounding, otherwise factors below 0.5 make upgrades free
    public static int ScaleCost(int cost, double factor)
    {
        if (cost <= 0 || factor <= 0) return 0;
        return Math.Max(1, (int)Math.Round(cost * factor, MidpointRounding.AwayFromZero));
    }
}