using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

//Places magazines based on the weapons that can use them, so that variants don't get left behind at their vanilla tier.
//Magazines that hold more get a delta for it, and among magazines of the same size the better ones get upshifted
public static class Magazines
{
    private const string MAGAZINE_SLOT = "mod_magazine";

    private record WeaponForSale(string Id, int Level, int DefaultCapacity, string? DefaultMagazine, List<string> Accepts);

    //True for the stats where a higher number is the better one
    public static readonly Dictionary<string, bool> HigherIsBetter = new()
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

        foreach (var stat in rules.upshiftRules.comparedStats.Keys.Where(stat => !HigherIsBetter.ContainsKey(stat)))
        {
            context.logger.Warning($"Unknown magazine stat \"{stat}\" in the config, it will be ignored");
        }

        var weapons = new List<WeaponForSale>();
        //Lowest tier each magazine is needed at as the default magazine of a weapon on sale
        var shippedAt = new Dictionary<string, int>();

        //For every magazine the weapons that decide where it goes: the ones at the lowest tier
        var anchors = new Dictionary<string, List<WeaponForSale>>();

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

            var weapon = new WeaponForSale(offer.Template, level, defaultCapacity, defaultMagazine, accepts);
            weapons.Add(weapon);

            if (defaultMagazine is not null && (!shippedAt.TryGetValue(defaultMagazine, out var lowest) || level < lowest))
            {
                shippedAt[defaultMagazine] = level;
            }

            foreach (var magazine in accepts)
            {
                if (!anchors.TryGetValue(magazine, out var current) || weapon.Level < current[0].Level) anchors[magazine] = [weapon];
                else if (weapon.Level == current[0].Level) current.Add(weapon);
            }
        }

        //Where each magazine starts from, before upshifting and before what's specific to each offer
        var initialScores = new Dictionary<string, (double score, WeaponForSale anchor, int steps)>();

        foreach (var (magazine, weaponsAtLevel) in anchors)
        {
            //The weapon it's the smallest step up for counts. Can't be the first one found, traders get loaded in a different order every time
            var (steps, weapon) = weaponsAtLevel
                .Select(anchor => (steps: CapacitySteps(
                    capacities[magazine],
                    anchor.DefaultCapacity,
                    anchor.Accepts.Select(m => capacities[m]),
                    rules.capacityTolerance), anchor))
                .OrderBy(option => option.steps).ThenBy(option => option.anchor.Id, StringComparer.Ordinal).First();

            initialScores[magazine] = (weapon.Level + steps * rules.capacityStepDelta, weapon, steps);
        }

        //Overridden magazines don't count for the shifting. One that still has an offer without an override does,
        //since that offer is placed by these rules
        var rankable = magazineOffers
            .Where(m => !Core.HasOverride(m.offer, context))
            .Select(m => (string)m.offer.Template)
            .ToHashSet();

        var shifts = rules.upshiftRules.enable
            ? Upshifts(initialScores.Where(s => rankable.Contains(s.Key)).ToDictionary(s => s.Key, s => s.Value.score), weapons, capacities, context)
            : new Dictionary<string, int>();

        foreach (var (offer, trader) in magazineOffers)
        {
            if (Core.HasOverride(offer, context)) continue;
            if (!initialScores.TryGetValue(offer.Template, out var initial)) continue;
            double initialScore = initial.score;

            var score = new Score();
            score.Add("Lowest level of a weapon that takes it", initial.anchor.Level, initial.anchor.Id);
            score.Add("Holds more than what that weapon comes with", initial.steps * rules.capacityStepDelta);

            double shifted = initialScore + shifts.GetValueOrDefault(offer.Template) * rules.upshiftRules.shiftAmount;

            //Never shift the magazine a gun comes with out of reach of that gun just for being a good one
            if (shippedAt.TryGetValue(offer.Template, out var gunLevel))
            {
                shifted = Math.Max(initialScore, Math.Min(shifted, gunLevel));
            }

            score.Add("Better than others of its size", shifted - initialScore);
            Core.AddTradeAdjustments(score, offer, trader, context);

            bool clamp = cfg.clampToMaxLevel
                || (cfg.forceClampingOfQuestlockedItems && Utils.IsQuestLocked(offer, trader, context));

            if (context.config.dev.logMagazineLevels)
            {
                context.logger.Info($"Setting magazine {context.tables.Templates.Items[offer.Template].Name} at loyalty level {Utils.LoyaltyFromScore(score.Value, clamp, context)} ({score.Value})");
            }

            Utils.SetLoyalty(offer.Id, new ScoredOffer(score, false), trader, clamp, context);
        }
    }

    //Ranks the magazines that start at the same loyalty level from worst to best and returns how many times each one gets shifted.
    //Two magazines are only compared if they hold the same amount, within the tolerance, and at least one weapon on sale takes both
    private static Dictionary<string, int> Upshifts(
        Dictionary<string, double> initialScores,
        List<WeaponForSale> weapons,
        Dictionary<string, int> capacities,
        Context context)
    {
        var cfg = context.config.algorithmicalRebalancing;
        var tolerance = cfg.weaponRules.magazineRules.capacityTolerance;

        var fittingWeapons = initialScores.Keys.ToDictionary(
            magazine => magazine,
            magazine => Enumerable.Range(0, weapons.Count).Where(i => weapons[i].Accepts.Contains(magazine)).ToHashSet());

        bool SameNiche(string a, string b) =>
            Math.Max(capacities[a], capacities[b]) <= Math.Min(capacities[a], capacities[b]) * (1 + tolerance) + 1e-9
            && fittingWeapons[a].Overlaps(fittingWeapons[b]);

        var shifts = new Dictionary<string, int>();

        var byLevel = initialScores.Keys
            .GroupBy(magazine => Utils.LoyaltyFromScore(initialScores[magazine], cfg.clampToMaxLevel, context));

        foreach (var level in byLevel)
        {
            var magazines = level.OrderBy(m => m, StringComparer.Ordinal).ToList();
            var ranks = Ranking.Rank(magazines, (a, b) => SameNiche(a, b) && IsBetter(a, b, context));

            foreach (var (magazine, rank) in ranks) shifts[magazine] = rank;
        }

        return shifts;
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

    //The first magazine is better if it wins on at least one of the compared stats and is worse on none of them.
    //Differences smaller than the minimum set for a stat are ignored both ways
    private static bool IsBetter(string first, string second, Context context)
    {
        bool winsAny = false;

        foreach (var (stat, minimumDifference) in context.config.algorithmicalRebalancing.weaponRules.magazineRules.upshiftRules.comparedStats)
        {
            if (!HigherIsBetter.TryGetValue(stat, out var higherIsBetter)) continue;

            double difference = Stat(first, stat, context) - Stat(second, stat, context);
            if (!higherIsBetter) difference = -difference;

            //The small constant avoids floating point noise on differences that are exactly the minimum
            if (Math.Abs(difference) + 1e-9 < minimumDifference || difference == 0) continue;

            if (difference < 0) return false;
            winsAny = true;
        }

        return winsAny;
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
