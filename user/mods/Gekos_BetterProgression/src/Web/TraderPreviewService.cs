using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace GekosBetterProgression.Web;

public enum OfferKind { Weapon, Ammo, Magazine, Part, Other }

//Scored tells how the level was decided, it's null for offers that the rebalancing leaves alone. Level is where the settings put the offer, BaseLevel where it is without this mod. Offers added by a mod don't have the second one
public record PreviewOffer(
    string Id, string Trader, MongoId Item, OfferKind Kind, int Level, int? BaseLevel, bool IsBarter, bool IsQuestLocked, IReadOnlyList<BarterScheme> Price,
    AlgoRebalance.ScoredOffer? Scored);

/// <summary>
/// Runs the rebalancing on a copy of the traders, to show what some settings would do without touching the real ones
/// </summary>
[Injectable(InjectionType.Singleton)]
public class TraderPreviewService
{
    private const string FENCE = "579dc571d53a0658a154fbec";

    private readonly Lock running = new();
    private Context live = null!;
    private Context copy = null!;
    private Dictionary<MongoId, Dictionary<MongoId, int>> baseLevels = new();

    //Has to be called before the mod changes anything
    public void Capture(Context context)
    {
        live = context;
        var traders = new TradersTable();

        foreach (var (id, trader) in context.tables.Traders)
        {
            if (trader?.Base is null || trader.Assort?.Items is null || trader.Assort.LoyalLevelItems is null || trader.Assort.BarterScheme is null) continue;
            if (id == FENCE) continue; //Sells random things

            baseLevels[id] = new(trader.Assort.LoyalLevelItems);
            traders[id] = trader with
            {
                Assort = new TraderAssort
                {
                    Items = [.. trader.Assort.Items],
                    BarterScheme = new(trader.Assort.BarterScheme),
                    LoyalLevelItems = new(trader.Assort.LoyalLevelItems)
                },
                QuestAssort = trader.QuestAssort?.ToDictionary(state => state.Key, state => state.Value is null ? null! : new Dictionary<MongoId, MongoId>(state.Value))!
            };
        }

        copy = new Context();
        copy.PreInitialize(context.itemHelper, context.presetHelper, context.profileHelper, context.hashUtil, context.config, context.advancedConfig, new Silent());
        copy.PostInitialize(context.tables with { Traders = traders }, context.questConfig, new Silent(), context.localeService);
    }

    public List<PreviewOffer> Preview(GekoConfig config)
    {
        lock (running)
        {
            foreach (var (id, levels) in baseLevels) copy.tables.Traders[id].Assort.LoyalLevelItems = new(levels);
            copy.cache.purchasability.Clear();
            copy.cache.scores.Clear();

            var rules = config.algorithmicalRebalancing;
            //Crafts don't belong to a trader, and there's no copy of those
            copy.config = config with { algorithmicalRebalancing = rules with { ammoRules = rules.ammoRules with { craftSettings = rules.ammoRules.craftSettings with { enable = false } } } };

            if (rules.enable) AlgoRebalance.Core.AlgorithmicallyRebalance(copy);

            var offers = new List<PreviewOffer>();
            foreach (var (id, levels) in baseLevels)
            {
                var trader = copy.tables.Traders[id];
                offers.AddRange(trader.Assort.Items.Where(Utils.IsOffer).Select(offer => Describe(offer, trader, levels.TryGetValue(offer.Id, out int level) ? level : null)).OfType<PreviewOffer>());

                //Added after the copy was made, by this mod or by others
                if (!live.tables.Traders.TryGetValue(id, out var current) || current.Assort?.Items is null) continue;
                var known = trader.Assort.Items.Select(item => item.Id).ToHashSet();
                offers.AddRange(current.Assort.Items.ToList().Where(item => Utils.IsOffer(item) && !known.Contains(item.Id)).Select(offer => Describe(offer, current, null)).OfType<PreviewOffer>());
            }
            return offers;
        }
    }

    private PreviewOffer? Describe(Item offer, Trader trader, int? baseLevel)
    {
        if (!trader.Assort.LoyalLevelItems.TryGetValue(offer.Id, out int level)) return null;

        return new PreviewOffer(
            offer.Id,
            trader.Base.Id,
            offer.Template,
            KindOf(offer.Template),
            level,
            baseLevel,
            Utils.IsBarterTrade(offer, trader),
            Utils.IsQuestLocked(offer, trader, live) || Utils.IsAchievementLocked(offer, trader),
            trader.Assort.BarterScheme.GetValueOrDefault(offer.Id)?.FirstOrDefault() ?? [],
            baseLevel is null ? null : copy.cache.scores.GetValueOrDefault(offer.Id));
    }

    private OfferKind KindOf(MongoId item)
    {
        bool Is(MongoId category) => live.itemHelper.IsOfBaseclass(item, category);

        if (Is(BaseClasses.WEAPON)) return OfferKind.Weapon;
        if (Is(BaseClasses.AMMO) || Is(BaseClasses.AMMO_BOX)) return OfferKind.Ammo;
        if (Is(BaseClasses.MAGAZINE)) return OfferKind.Magazine;
        if (Is(BaseClasses.MOD)) return OfferKind.Part;
        return OfferKind.Other;
    }

    private class Silent : ILoggerWrapper
    {
        public void Success(string message) { }
        public void Error(string message, Exception? ex = null) { }
        public void Warning(string message) { }
        public void Info(string message) { }
        public void Debug(string message) { }
    }
}
