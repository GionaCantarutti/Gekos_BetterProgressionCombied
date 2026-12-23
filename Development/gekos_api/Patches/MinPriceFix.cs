using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Patches
{
    internal class MinPriceFix : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Trader), nameof(Trader.GetUserItemPrice));
        }

        [PatchPostfix]
        static void Postfix(ref Il2CppSystem.Nullable<Trader.ItemPrice> __result, Trader __instance, Item item)
        {
            try
            {
                //Only bother doing the Postfix if necessary
                if (__result != null && __result.HasValue) return;

                if (__instance._supplyData == null) return;
                if (!__instance.Info.CanBuyItem(item)) return;

                //If we've safely gotten to this point then the original logic must have returned NULL because value was close to 0
                //Let us return a value of 1 instead of NULL
                MongoID currencyId = CurrencyUtil.GetCurrencyId(__instance.Settings.Currency);
                __result = new Il2CppSystem.Nullable<Trader.ItemPrice>(new Trader.ItemPrice(new Il2CppSystem.Nullable<MongoID>(currencyId), 1));
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to give a price to a nearly worthless item: {e}");
            }
        }
    }
}
