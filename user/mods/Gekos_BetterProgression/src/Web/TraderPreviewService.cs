using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

using GekosBetterProgression.Changes;

namespace GekosBetterProgression.Web;

public enum OfferKind { Weapon, Ammo, Magazine, Part, Other }

//Scored tells how the level was decided, it's null for offers that the rebalancing leaves alone. Level is where the settings put the offer, BaseLevel where it is without this mod. Offers added by a mod don't have the second one
public record PreviewOffer(
    string Id, string Trader, MongoId Item, OfferKind Kind, int Level, int? BaseLevel, bool IsBarter, bool IsQuestLocked, IReadOnlyList<BarterScheme> Price,
    AlgoRebalance.ScoredOffer? Scored,
    PreviewCraft? Craft = null);

/// <summary>What a craft has more than an offer. Range is the scores that end up at its level, null if none of the ranges fit</summary>
public record PreviewCraft(int Count, double Seconds, IReadOnlyList<(MongoId item, int count)> Items, IReadOnlyList<MongoId> Tools, double[]? Range);

/// <summary>
/// Runs the rebalancing on a copy of the traders, to show what some settings would do without touching the real ones
/// </summary>
[Injectable(InjectionType.Singleton)]
public class TraderPreviewService
{
    /// <summary>Stands in for the ID of a trader in the crafts</summary>
    public const string CRAFTS = "crafts";

    private const string FENCE = "579dc571d53a0658a154fbec";

    private readonly Lock running = new();
    private Context live = null!;
    private Context copy = null!;
    private readonly Dictionary<MongoId, Dictionary<MongoId, int>> baseLevels = new();
    private List<(HideoutProduction recipe, int level, int count, double seconds)> baseCrafts = [];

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

        baseCrafts = (context.tables.Hideout.Production.Recipes ?? [])
            .Where(craft => context.itemHelper.IsOfBaseclass(craft.EndProduct, BaseClasses.AMMO))
            .Select(craft => (craft, craft.Requirements.FirstOrDefault(needed => needed.Type == "Area")?.RequiredLevel ?? 1, craft.Count, craft.ProductionTime)).ToList();

        copy = new Context
        {
            itemHelper = context.itemHelper,
            presetHelper = context.presetHelper,
            profileHelper = context.profileHelper,
            questConfig = context.questConfig,
            tables = context.tables with { Traders = traders },
            config = context.config,
            advancedConfig = context.advancedConfig,
            logger = new Silent()
        };
    }

    public List<PreviewOffer> Preview(GekoConfig config)
    {
        lock (running)
        {
            foreach (var (id, levels) in baseLevels) copy.tables.Traders[id].Assort.LoyalLevelItems = new(levels);
            copy.cache.scores.Clear();

            var rules = config.algorithmicalRebalancing;
            //There's no copy of the crafts, those are worked out separately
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

            copy.config = config;
            offers.AddRange(baseCrafts.Select(craft => Describe(craft.recipe, craft.level, craft.count, craft.seconds)));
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
            Utils.IsQuestLocked(offer, trader) || Utils.IsAchievementLocked(offer, trader),
            trader.Assort.BarterScheme.GetValueOrDefault(offer.Id)?.FirstOrDefault() ?? [],
            baseLevel is null ? null : copy.cache.scores.GetValueOrDefault(offer.Id));
    }

    private PreviewOffer Describe(HideoutProduction craft, int baseLevel, int count, double seconds)
    {
        var rules = copy.config.algorithmicalRebalancing;
        var score = rules.enable && rules.ammoRules.craftSettings.enable ? AlgoRebalance.Ammo.ScoreCraft(craft, copy) : null;
        var range = score is null ? null : AlgoRebalance.Ammo.CraftRange(score, copy);

        var needed = craft.Requirements.Where(part => part.Type == "Item").Select(part => (part.TemplateId!.Value, (int)(part.Count ?? 1))).ToList();
        var tools = craft.Requirements.Where(part => part.Type == "Tool").Select(part => part.TemplateId!.Value).ToList();

        var multipliers = copy.config.misc.craftMultipliers;
        bool multiplied = CraftingChanges.IsMultiplied(craft, multipliers, live);

        return new PreviewOffer(craft.Id, CRAFTS, craft.EndProduct, OfferKind.Ammo, range?.level ?? baseLevel, baseLevel, false, Utils.IsQuestLockedCraft(craft), [],
            score is null ? null : new AlgoRebalance.ScoredOffer(score, false),
            new PreviewCraft(
                multiplied ? CraftingChanges.ScaleCount(count, (float)multipliers.amount) : count,
                multiplied ? seconds * multipliers.time : seconds, needed, tools, range?.range));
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
