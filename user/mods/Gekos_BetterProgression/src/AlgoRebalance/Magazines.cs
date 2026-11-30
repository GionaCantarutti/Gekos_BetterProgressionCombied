using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

//Places magazines based on the weapons that can use them, so that variants don't get left behind at their vanilla tier.
//Magazines that hold more, or that are just plain better than others of the same size, get pushed back
public static class Magazines
{
    private const string MAGAZINE_SLOT = "mod_magazine";

    private record WeaponForSale(int Level, int DefaultCapacity, string? DefaultMagazine, List<string> Accepts);

    //True for the stats where a higher number is the better one
    private static readonly Dictionary<string, bool> HigherIsBetter = new()
    {
        ["LoadUnloadModifier"] = false,
        ["CheckTimeModifier"] = false,
        ["Ergonomics"] = true,
        ["MalfunctionChance"] = false,
        ["Weight"] = false
    };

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

        foreach (var stat in rules.comparedStats.Keys.Where(stat => !HigherIsBetter.ContainsKey(stat)))
        {
            context.logger.Warning($"Unknown magazine stat \"{stat}\" in the config, it will be ignored");
        }

        var weapons = new List<WeaponForSale>();
        //Lowest tier each magazine is needed at as the default magazine of a weapon on sale
        var shippedAt = new Dictionary<string, int>();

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

            var defaultMagazine = DefaultMagazine(offer.Template, context);
            var defaultCapacity = defaultMagazine is null ? 0 : Capacity(defaultMagazine, context);
            //Without a default magazine the smallest one it accepts is used as the reference size
            if (defaultCapacity <= 0) defaultCapacity = accepts.Min(m => capacities[m]);

            var weapon = new WeaponForSale(level, defaultCapacity, defaultMagazine, accepts);
            weapons.Add(weapon);

            if (defaultMagazine is not null && (!shippedAt.TryGetValue(defaultMagazine, out var lowest) || level < lowest))
            {
                shippedAt[defaultMagazine] = level;
            }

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

            double baseLevel = anchor.Level + steps * rules.tierDelayPerStep;

            if (rules.betterStatsDelay != 0 && IsBetterThanPeers(offer.Template, anchor, weapons, capacities, context))
            {
                double delayed = baseLevel + rules.betterStatsDelay;
                //Never push the magazine a gun comes with out of reach of that gun just for being a good one
                if (shippedAt.TryGetValue(offer.Template, out var gunLevel))
                {
                    delayed = Math.Max(baseLevel, Math.Min(delayed, gunLevel));
                }
                baseLevel = delayed;
            }

            float score = (float)baseLevel + Core.TradeAdjustments(offer, trader, context);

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

    //Whether a magazine beats the plainest one of its size among those that fit the same weapon
    private static bool IsBetterThanPeers(
        string magazine,
        WeaponForSale anchor,
        List<WeaponForSale> weapons,
        Dictionary<string, int> capacities,
        Context context)
    {
        var rules = context.config.algorithmicalRebalancing.weaponRules.magazineRules;
        var size = SizeGroup(capacities[magazine], anchor, capacities, rules.capacityTolerance);

        var peers = anchor.Accepts
            .Where(m => SizeGroup(capacities[m], anchor, capacities, rules.capacityTolerance) == size)
            .OrderBy(m => m, StringComparer.Ordinal)
            .ToList();
        if (peers.Count < 2) return false;

        //For the default size the magazines that come with the deciding weapons are what the others get compared to
        var defaults = weapons
            .Where(w => w.Level == anchor.Level && w.DefaultCapacity == anchor.DefaultCapacity && w.Accepts.Contains(magazine))
            .Select(w => w.DefaultMagazine)
            .ToHashSet();
        var candidates = peers.Where(m => defaults.Contains(m)).ToList();
        if (candidates.Count == 0) candidates = peers;

        var plainest = candidates.MinBy(c => peers.Sum(other => CompareStats(c, other, context)))!;

        return CompareStats(magazine, plainest, context) > 0;
    }

    //Magazines with the same value here count as being the same size
    private static string SizeGroup(int capacity, WeaponForSale anchor, Dictionary<string, int> capacities, double tolerance)
    {
        //Anything smaller than the default is only comparable to magazines holding exactly as much
        if (capacity < anchor.DefaultCapacity) return $"exactly {capacity}";

        return $"step {CapacitySteps(capacity, anchor.DefaultCapacity, anchor.Accepts.Select(m => capacities[m]), tolerance)}";
    }

    //Number of compared stats on which the first magazine beats the second, minus the ones on which it loses
    private static int CompareStats(string first, string second, Context context)
    {
        int result = 0;

        foreach (var (stat, minimumDifference) in context.config.algorithmicalRebalancing.weaponRules.magazineRules.comparedStats)
        {
            if (!HigherIsBetter.TryGetValue(stat, out var higherIsBetter)) continue;

            double difference = Stat(first, stat, context) - Stat(second, stat, context);
            if (!higherIsBetter) difference = -difference;

            //The small constant avoids floating point noise on differences that are exactly the minimum
            if (Math.Abs(difference) + 1e-9 < minimumDifference || difference == 0) continue;
            result += Math.Sign(difference);
        }

        return result;
    }

    private static double Stat(string magazineId, string stat, Context context)
    {
        var properties = context.tables.Templates.Items[magazineId].Properties!;

        return Convert.ToDouble(stat switch
        {
            "LoadUnloadModifier" => (object?)properties.LoadUnloadModifier,
            "CheckTimeModifier" => properties.CheckTimeModifier,
            "Ergonomics" => properties.Ergonomics,
            "MalfunctionChance" => properties.MalfunctionChance,
            "Weight" => properties.Weight,
            _ => null
        });
    }

    private static int Capacity(string magazineId, Context context)
    {
        var cartridges = context.tables.Templates.Items[magazineId].Properties?.Cartridges?.FirstOrDefault();
        return (int)(cartridges?.MaxCount ?? 0);
    }

    //The magazine the weapon comes with, if it comes with one
    private static string? DefaultMagazine(string weaponId, Context context)
    {
        return Utils.GetDefaultAttachments(weaponId, context).FirstOrDefault(part =>
            context.tables.Templates.Items.ContainsKey(part) && context.itemHelper.IsOfBaseclass(part, BaseClasses.MAGAZINE));
    }
}
