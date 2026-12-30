using System.Collections.Concurrent;
using System.Reflection;
using GekosBetterProgression.Changes;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Ragfair;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;

namespace GekosBetterProgression.Seasons;

/// <summary>
/// Under the Counter, Haggler and Cash Is Trash. They change what a single character gets to see from the traders and the flea market. What the server
/// itself keeps is shared by everyone and never changes. Everything is worked out again for each request, so buying a modifier has an effect right away
/// </summary>
[Injectable(InjectionType.Singleton)]
public class CharacterTrades(Context context, SaveServer saves, TradersTable traders, ItemHelper items, HandbookHelper handbook)
{
    private static readonly MongoId[] GUNS_AND_AMMO = [BaseClasses.WEAPON, BaseClasses.AMMO, BaseClasses.AMMO_BOX];

    /// <summary>What offers of other players ask for instead of money. An offer always has to ask for the same thing</summary>
    private readonly ConcurrentDictionary<MongoId, List<OfferRequirement>?> barters = new();
    private readonly ConcurrentDictionary<MongoId, bool> gunsAndAmmo = new();

    private GekoConfig.SeasonModifiers.OwnModifiers Settings => context.config.seasonModifiers.ownModifiers;

    public void Enable()
    {
        TradePatches.Trades = this;
        TradePatches.Logger = context.logger;
        new TraderLevelsPatch().Enable();
        new LockedTraderLevelsPatch().Enable();
        new FleaBuyLevelPatch().Enable();
        new FleaLockedOfferPatch().Enable();
        new FleaLockedOffersPatch().Enable();
        new FleaSearchPatch().Enable();
        new FleaSingleOfferPatch().Enable();
        new FleaSellPatch().Enable();
        new FleaSaleRollPatch().Enable();
    }

    public PmcData? Pmc(MongoId sessionId) => saves.ProfileExists(sessionId) ? saves.GetProfile(sessionId).CharacterData?.PmcData : null;

    // ---------------------------------------------
    // LOYALTY LEVELS
    // ---------------------------------------------

    private static bool ChangesLevels(PmcData? pmc) => OwnModifiers.Has(pmc, OwnModifiers.UnderTheCounter) || OwnModifiers.Has(pmc, OwnModifiers.Haggler);

    private bool IsGunOrAmmo(MongoId item) => gunsAndAmmo.GetOrAdd(item, id => items.IsOfBaseclasses(id, GUNS_AND_AMMO));

    private int LevelFor(PmcData pmc, MongoId trader, int level, MongoId item, bool isBarter)
    {
        int highest = traders.GetTrader(trader)?.Base.LoyaltyLevels?.Count ?? 4;
        if (level < 1 || !IsGunOrAmmo(item)) return level;

        int changed = level;
        if (OwnModifiers.Has(pmc, OwnModifiers.UnderTheCounter) && level < highest) changed = Math.Min(highest, changed + Settings.underTheCounter.loyaltyLevelsLater);
        if (OwnModifiers.Has(pmc, OwnModifiers.Haggler) && isBarter) changed -= Settings.haggler.loyaltyLevelsEarlier;
        return Math.Max(1, changed);
    }

    /// <summary>The offers have to be the character's own copy, which the server makes for each request</summary>
    public void FitLevels(PmcData? pmc, MongoId trader, TraderAssort? assort)
    {
        if (!ChangesLevels(pmc) || assort?.LoyalLevelItems is null || assort.Items is null) return;

        foreach (var offer in assort.Items.Where(Utils.IsOffer))
        {
            if (!assort.LoyalLevelItems.TryGetValue(offer.Id, out int level)) continue;
            bool isBarter = assort.BarterScheme?.GetValueOrDefault(offer.Id)?.FirstOrDefault()?.All(cost => !Utils.IsCurrency(cost.Template)) == true;
            assort.LoyalLevelItems[offer.Id] = LevelFor(pmc!, trader, level, offer.Template, isBarter);
        }
    }

    public int? LevelOf(PmcData? pmc, RagfairOffer offer)
    {
        if (!ChangesLevels(pmc) || !offer.IsTraderOffer() || offer.LoyaltyLevel is not { } level || offer.Items?.FirstOrDefault() is not { } item) return offer.LoyaltyLevel;
        bool isBarter = offer.Requirements?.All(cost => !Utils.IsCurrency(cost.TemplateId)) == true;
        return LevelFor(pmc!, offer.User.Id, level, item.Template, isBarter);
    }

    public bool IsLocked(PmcData pmc, RagfairOffer offer)
    {
        return pmc.TradersInfo?.TryGetValue(offer.User.Id, out var trader) == true && trader.LoyaltyLevel < LevelOf(pmc, offer);
    }

    // ---------------------------------------------
    // FLEA MARKET
    // ---------------------------------------------

    public static bool RefusesCash(PmcData? pmc) => OwnModifiers.Has(pmc, OwnModifiers.CashIsTrash);

    public static bool AsksForMoney(IEnumerable<OfferRequirement>? requirements) => requirements?.Any(cost => Utils.IsCurrency(cost.TemplateId)) == true;

    public List<RagfairOffer> Fit(PmcData? pmc, List<RagfairOffer> offers)
    {
        if (!ChangesLevels(pmc) && !RefusesCash(pmc)) return offers;
        return offers.Select(offer => Fit(pmc, offer)).OfType<RagfairOffer>().ToList();
    }

    /// <summary>What a character sees of an offer. Null if there's nothing it could ask for</summary>
    public RagfairOffer? Fit(PmcData? pmc, RagfairOffer offer)
    {
        if (offer.IsTraderOffer())
        {
            int? level = LevelOf(pmc, offer);
            return level == offer.LoyaltyLevel ? offer : offer with { LoyaltyLevel = level };
        }
        if (!RefusesCash(pmc) || offer.User.Id == pmc!.Id || !AsksForMoney(offer.Requirements)) return offer;

        if (barters.Count > 100000) barters.Clear(); //Offers expire, and there's no telling when the server has been running for weeks
        var barter = barters.GetOrAdd(offer.Id, _ => BarterFor(offer));
        return barter is null ? null : offer with { Requirements = barter };
    }

    private List<OfferRequirement>? BarterFor(RagfairOffer offer)
    {
        if (!BarterFlea.CanBarter || offer.Items is null) return null;
        double price = offer.Requirements!.Sum(cost => handbook.InRoubles(cost.Count ?? 0, cost.TemplateId));
        var barter = BarterFlea.CreateBarter(offer.Items, () => price);
        return barter.Count == 0 ? null : barter.Select(cost => new OfferRequirement { TemplateId = cost.Template, Count = cost.Count, OnlyFunctional = false }).ToList();
    }
}

public static class TradePatches
{
    public static CharacterTrades Trades = null!;
    public static ILoggerWrapper Logger = null!;

    //An error here would otherwise leave the player without any offers
    public static void Try(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Logger.Error($"Couldn't fit {what} to the character's modifiers: {e}");
        }
    }
}

public class TraderLevelsPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(AssortHelper).GetMethod(nameof(AssortHelper.StripLockedLoyaltyAssort))!;

    [PatchPrefix]
    static void Prefix(PmcData pmcProfile, MongoId traderId, TraderAssort assort) => TradePatches.Try("a trader's offers", () => TradePatches.Trades.FitLevels(pmcProfile, traderId, assort));
}

//When locked offers are wanted too the server doesn't call the method above
public class LockedTraderLevelsPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(TraderAssortHelper).GetMethod(nameof(TraderAssortHelper.GetAssort))!;

    [PatchPostfix]
    static void Postfix(MongoId sessionId, MongoId traderId, bool showLockedAssorts, TraderAssort __result)
    {
        if (showLockedAssorts) TradePatches.Try("a trader's offers", () => TradePatches.Trades.FitLevels(TradePatches.Trades.Pmc(sessionId), traderId, __result));
    }
}

public class FleaBuyLevelPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(ProfileExtensions).GetMethod(nameof(ProfileExtensions.ProfileMeetsTraderLoyaltyLevelToBuyOffer))!;

    [PatchPostfix]
    static void Postfix(PmcData pmcData, RagfairOffer fleaOffer, ref bool __result)
    {
        if (fleaOffer.LoyaltyLevel != TradePatches.Trades.LevelOf(pmcData, fleaOffer)) __result = !TradePatches.Trades.IsLocked(pmcData, fleaOffer);
    }
}

public class FleaLockedOfferPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RagfairOfferHelper).GetMethod("TraderOfferLockedBehindLoyaltyLevel", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPostfix]
    static void Postfix(RagfairOffer offer, PmcData pmcProfile, ref bool __result)
    {
        if (offer.LoyaltyLevel != TradePatches.Trades.LevelOf(pmcProfile, offer)) __result = TradePatches.Trades.IsLocked(pmcProfile, offer);
    }
}

public class FleaLockedOffersPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RagfairOfferHelper).GetMethod("GetLoyaltyLockedOffers", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPostfix]
    static void Postfix(IEnumerable<RagfairOffer> offers, PmcData pmcProfile, HashSet<MongoId> __result)
    {
        foreach (var offer in offers.Where(offer => offer.LoyaltyLevel != TradePatches.Trades.LevelOf(pmcProfile, offer)))
        {
            if (TradePatches.Trades.IsLocked(pmcProfile, offer)) __result.Add(offer.Id);
            else __result.Remove(offer.Id);
        }
    }
}

public class FleaSearchPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RagfairController).GetMethod("GetOffersForSearchType", BindingFlags.Instance | BindingFlags.NonPublic)!;

    //After other mods, they could change what the offers ask for
    [PatchPostfix]
    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    static void Postfix(PmcData pmcProfile, ref List<RagfairOffer> __result)
    {
        var offers = __result;
        TradePatches.Try("the flea market", () => offers = TradePatches.Trades.Fit(pmcProfile, offers));
        __result = offers;
    }
}

public class FleaSingleOfferPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RagfairController).GetMethod(nameof(RagfairController.GetOfferByInternalId))!;

    [PatchPostfix]
    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    static void Postfix(MongoId sessionId, ref RagfairOffer? __result)
    {
        if (__result is not { } offer) return;
        TradePatches.Try("an offer", () => offer = TradePatches.Trades.Fit(TradePatches.Trades.Pmc(sessionId), offer) ?? offer);
        __result = offer;
    }
}

//Other players don't have any money to pay with either. When the server decides if something gets sold it doesn't say whose it is, but it does so while the offer is being made
public class FleaSellPatch : AbstractPatch
{
    [ThreadStatic] public static bool NobodyPays;

    protected override MethodBase GetTargetMethod() => typeof(RagfairController).GetMethod(nameof(RagfairController.AddPlayerOffer))!;

    [PatchPrefix]
    static void Prefix(PmcData pmcData, AddOfferRequestData offerRequest)
    {
        NobodyPays = CharacterTrades.RefusesCash(pmcData) && offerRequest.Requirements?.Any(cost => Utils.IsCurrency(cost.Template)) == true;
    }

    [PatchFinalizer]
    static void Finalizer() => NobodyPays = false;
}

public class FleaSaleRollPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RagfairSellHelper).GetMethod(nameof(RagfairSellHelper.RollForSale))!;

    [PatchPostfix]
    static void Postfix(ref List<SellResult> __result)
    {
        if (FleaSellPatch.NobodyPays) __result = [];
    }
}
