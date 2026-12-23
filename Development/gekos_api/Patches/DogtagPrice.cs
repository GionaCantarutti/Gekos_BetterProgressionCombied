using EFT.InventoryLogic;
using EFT.Trading;
using gekos_api.Helpers;
using gekos_api.Logic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Patches
{
    //Multiplies what Ref pays for dogtags. The server pays whatever price the client asks for, so this is the only place that has to change.
    //Has to be enabled after MinPriceFix, so that dogtags which were almost worthless are multiplied too
    internal class DogtagPrice : ModulePatch
    {
        private static DogtagsConfig config;

        public DogtagPrice(DogtagsConfig dogtags)
        {
            config = dogtags;
        }

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Trader), nameof(Trader.GetUserItemPrice));
        }

        [PatchPostfix]
        static void Postfix(ref Il2CppSystem.Nullable<Trader.ItemPrice> __result, Trader __instance, Item item)
        {
            try
            {
                if (__result == null || !__result.HasValue) return;
                if (__instance.Id != config.traderId || !config.dogtags.Contains(item.TemplateId.ToString())) return;

                Trader.ItemPrice price = __result.Value;
                int amount = PriceMath.Multiply(price.Amount, config.priceMultiplier);
                __result = new Il2CppSystem.Nullable<Trader.ItemPrice>(new Trader.ItemPrice(price.CurrencyId, amount));
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to change the price of a dogtag: {e}");
            }
        }
    }
}
