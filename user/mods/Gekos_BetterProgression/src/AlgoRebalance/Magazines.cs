using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

//Places magazines based on the weapons that can use them, so that variants don't get left behind at their vanilla tier
public static class Magazines
{
    private const string MAGAZINE_SLOT = "mod_magazine";

    private record WeaponForSale(int Level, int DefaultCapacity, List<string> Accepts);

    public static void Rebalance(Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var rules = cfg.weaponRules.magazineRules;

        var magazineOffers = new List<(Item offer, Trader trader)>();
        var weaponOffers = new List<(Item offer, int level)>();

        foreach (var trader in context.tables.Traders.Values)
        {
            if (trader?.Base is null || trader.Assort?.Items is null || trader.Assort.LoyalLevelItems is null) continue;
            if (cfg.excludeTraders.Contains(trader.Base.Id)) continue;

            foreach (var offer in trader.Assort.Items)
            {
                if (!Utils.IsOffer(offer) || !context.tables.Templates.Items.ContainsKey(offer.Template)) continue;

                if (context.itemHelper.IsOfBaseclass(offer.Template, BaseClasses.MAGAZINE))
                {
                    magazineOffers.Add((offer, trader));
                }
                else if (context.itemHelper.IsOfBaseclass(offer.Template, BaseClasses.WEAPON)
                    && !context.itemHelper.IsOfBaseclass(offer.Template, BaseClasses.SPECIAL_WEAPON)
                    && trader.Assort.LoyalLevelItems.TryGetValue(offer.Id, out var level))
                {
                    weaponOffers.Add((offer, level));
                }
            }
        }

        var capacities = new Dictionary<string, int>();
        foreach (var (offer, _) in magazineOffers)
        {
            var capacity = Capacity(offer.Template, context);
            if (capacity > 0) capacities[offer.Template] = capacity;
        }

        //For every magazine the weapon that decides where it goes: the lowest tier one, with the largest default magazine on ties
        var anchors = new Dictionary<string, WeaponForSale>();

        foreach (var (offer, level) in weaponOffers)
        {
            var slot = context.tables.Templates.Items[offer.Template].Properties?.Slots?
                .FirstOrDefault(s => s.Name == MAGAZINE_SLOT);
            var allowed = slot?.Properties?.Filters?.SelectMany(f => f.Filter ?? []).ToHashSet();
            if (allowed is null) continue;

            var accepts = capacities.Keys.Where(m => allowed.Contains(m)).ToList();
            if (accepts.Count == 0) continue;

            var weapon = new WeaponForSale(level, DefaultCapacity(offer.Template, accepts, capacities, context), accepts);

            foreach (var magazine in accepts)
            {
                if (!anchors.TryGetValue(magazine, out var current)
                    || weapon.Level < current.Level
                    || (weapon.Level == current.Level && weapon.DefaultCapacity > current.DefaultCapacity))
                {
                    anchors[magazine] = weapon;
                }
            }
        }

        foreach (var (offer, trader) in magazineOffers)
        {
            if (Core.HasOverride(offer, context)) continue;
            if (!anchors.TryGetValue(offer.Template, out var anchor)) continue;

            int steps = CapacitySteps(
                capacities[offer.Template],
                anchor.DefaultCapacity,
                anchor.Accepts.Select(m => capacities[m]),
                rules.capacityTolerance);

            float score = (float)(anchor.Level + steps * rules.tierDelayPerStep) + Core.TradeAdjustments(offer, trader, context);

            bool clamp = cfg.clampToMaxLevel
                || (cfg.forceClampingOfQuestlockedItems && Utils.IsQuestLocked(offer, trader, context));

            if (rules.logChanges)
            {
                context.logger.Info($"Setting magazine {context.tables.Templates.Items[offer.Template].Name} at loyalty level {Utils.LoyaltyFromScore(score, clamp)} ({score})");
            }

            Utils.SetLoyalty(offer.Id, score, trader, clamp);
        }
    }

    //Going from the smallest to the largest capacity, a new step starts every time the capacity gets
    //bigger than the one that started the previous step by more than the tolerance
    public static int CapacitySteps(int capacity, int reference, IEnumerable<int> availableCapacities, double tolerance)
    {
        int steps = 0;
        double stepStart = reference;

        foreach (var size in availableCapacities.Where(c => c > reference && c <= capacity).Distinct().OrderBy(c => c))
        {
            //The small constant avoids floating point noise on exact boundaries, such as 33 against 30 plus 10%
            if (size > stepStart * (1 + tolerance) + 1e-9)
            {
                steps++;
                stepStart = size;
            }
        }

        return steps;
    }

    private static int Capacity(string magazineId, Context context)
    {
        var cartridges = context.tables.Templates.Items[magazineId].Properties?.Cartridges?.FirstOrDefault();
        return (int)(cartridges?.MaxCount ?? 0);
    }

    //Capacity of the magazine the weapon comes with. If it doesn't come with one the smallest it accepts is used
    private static int DefaultCapacity(string weaponId, List<string> accepts, Dictionary<string, int> capacities, Context context)
    {
        foreach (var part in Utils.GetDefaultAttachments(weaponId, context))
        {
            if (context.tables.Templates.Items.ContainsKey(part) && context.itemHelper.IsOfBaseclass(part, BaseClasses.MAGAZINE))
            {
                var capacity = Capacity(part, context);
                if (capacity > 0) return capacity;
            }
        }

        return accepts.Min(m => capacities[m]);
    }
}
