using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

/// <summary>
/// Knows which offers of the traders an item comes with, on its own or as a part of something else
/// </summary>
public class Offers
{
    private readonly Context context;
    private readonly Dictionary<string, List<string>> parts = new();
    private readonly Dictionary<string, List<(Item offer, Trader trader)>> offersWith = new();

    public Offers(Context context)
    {
        this.context = context;
        var missing = new HashSet<string>();

        foreach (var trader in context.tables.Traders.Values)
        {
            if (trader.Assort is null) continue;
            var children = trader.Assort.Items.Where(item => !string.IsNullOrEmpty(item.ParentId)).ToLookup(item => item.ParentId!);

            foreach (var item in trader.Assort.Items)
            {
                if (!context.tables.Templates.Items.TryGetValue(item.Template, out var template))
                {
                    if (missing.Add(item.Template)) context.logger.Warning($"Trader item {item.Id} from trader {trader.Base.Name} ({trader.Base.Id}) with table ID {item.Template} couldn't be found in the tables!");
                    continue;
                }

                var inside = parts[item.Id] = PartsOf(item, children).ToList();
                IEnumerable<string> gives =
                [
                    .. trader.Assort.BarterScheme.ContainsKey(item.Id) ? [item.Template] : Array.Empty<string>(),
                    .. template.Properties?.Slots?.Any() == true ? inside : []
                ];

                foreach (var given in gives.Distinct())
                {
                    if (!offersWith.TryGetValue(given, out var offers)) offersWith[given] = offers = [];
                    offers.Add((item, trader));
                }
            }
        }
    }

    private static IEnumerable<string> PartsOf(Item item, ILookup<string, Item> children)
    {
        foreach (var child in children[item.Id].Where(child => child.Template != item.Template))
        {
            yield return child.Template;
            foreach (string part in PartsOf(child, children)) yield return part;
        }
    }

    /// <summary>True if everything that comes with a weapon is also sold for money at the same level or earlier, and without a quest. The weapon itself doesn't count</summary>
    /// <param name="rebalanced">Offers that are about to get another level, by their ID</param>
    public bool ArePartsSold(Item weapon, int level, Dictionary<string, ChangedItem> rebalanced)
    {
        var usual = Utils.GetDefaultAttachments(weapon.Template, context);
        return parts.GetValueOrDefault(weapon.Id, []).Except(usual).All(part => IsSold(part, level, weapon, rebalanced));
    }

    private bool IsSold(string item, int level, Item except, Dictionary<string, ChangedItem> rebalanced)
    {
        bool capToMax = context.config.algorithmicalRebalancing.clampToMaxLevel;

        return offersWith.GetValueOrDefault(item, []).Any(entry =>
        {
            var (offer, trader) = entry;
            //ToDo: offers without a level could be attachments of an item for sale, check their parents.
            //      Careful not to count the attachments on the very gun that's being checked
            double? score = rebalanced.TryGetValue(offer.Id, out var change) ? change.score.Value
                : trader.Assort.LoyalLevelItems.TryGetValue(offer.Id, out int current) ? current : null;

            return score is not null && Utils.LoyaltyFromScore(score.Value, capToMax, context) <= level
                && offer.Id != except.Id && !Utils.IsBarterTrade(offer, trader) && !Utils.IsQuestLocked(offer, trader);
        });
    }
}
