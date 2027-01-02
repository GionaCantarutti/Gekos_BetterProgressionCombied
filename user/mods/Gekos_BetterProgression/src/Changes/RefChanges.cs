using SPTarkov.Server.Core.Services.InRaid;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using System.Reflection;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Constants;

namespace GekosBetterProgression.Changes;

public static class RefChanges
{
    public const string REF_TRADER_ID = "6617beeaa9cfa777ca915b7c";

    public static void Apply(Context context)
    {
        var config = context.config.refChanges;
        var refTrader = context.tables.Traders[REF_TRADER_ID].Base;

        if (config.refBuysInGPCoins) refTrader.Currency = CurrencyType.GP;
        if (config.refOnlyBuysDogtags)
        {
            refTrader.ItemsBuy!.Category = [];
            refTrader.ItemsBuy.IdList = Utils.GetDogtagsList(context);
        }
        if (config.refAlsoBuysLegaMedals) refTrader.ItemsBuy!.IdList!.Add(ItemTpl.BARTER_LEGA_MEDAL);

        if (config.refStandingOnKill.enable)
        {
            GainRefRepOnKillPatch.Context = context;
            new GainRefRepOnKillPatch().Enable();
        }
        new AddSupportForGPTradersPatch().Enable();
    }
}

public class AddSupportForGPTradersPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(TraderController).GetMethod(nameof(TraderController.GetItemPrices))!;

    [PatchPostfix]
    static void Postfix(ref GetItemPricesResponse __result)
    {
        __result.CurrencyCourses![Money.GP] = 7500; // ToDo from Legacy: Configurable?
    }
}

public class GainRefRepOnKillPatch : AbstractPatch
{
    public static Context Context = null!;

    protected override MethodBase GetTargetMethod() => typeof(LocationLifecycleService).GetMethod(nameof(LocationLifecycleService.EndLocalRaidAsync))!;

    [PatchPostfix]
    static void Postfix(ref Task __result, MongoId sessionId, EndLocalRaidRequestData request)
    {
        // The patched method is async, so the postfix runs before it has necessarily finished
        __result = ApplyAfter(__result, sessionId, request);
    }

    private static async Task ApplyAfter(Task original, MongoId sessionId, EndLocalRaidRequestData request)
    {
        await original;

        if (!Context.profileHelper.GetFullProfile(sessionId).CharacterData!.PmcData!.TradersInfo!.TryGetValue(RefChanges.REF_TRADER_ID, out var refInfo)) return;

        refInfo.Standing += request.Results!.Profile!.Stats!.Eft!.Victims!
            .Where(victim => victim.Role is Sides.PmcUsec or Sides.PmcBear)
            .Sum(victim => RepForKill(victim.Level ?? 0, Context.config.refChanges.refStandingOnKill));
    }

    //Neighbouring ranges share their bounds, each kill only counts once and in the highest range it fits
    public static double RepForKill(double level, GekoConfig.RefChanges.RefStandingOnKill config)
    {
        return config.repByKillLevel
            .Where(range => level >= range.levelRange[0] && level <= range.levelRange[1])
            .MaxBy(range => range.levelRange[0])?.rep ?? 0;
    }
}