using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using TMPro;

namespace gekos_api.Game.Trading
{
    //The price of an item is being shown in the trading screen. Passes on the text with the currency icon
    class PriceLabelHook : ModulePatch
    {
        public static event Action<TextMeshProUGUI> Shown;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.SetPrice));
        }

        [PatchPostfix]
        private static void Postfix(TradingItemView __instance)
        {
            try
            {
                TextMeshProUGUI currency = __instance._currency;
                if (currency != null) Shown?.Invoke(currency);
            }
            catch (Exception e)
            {
                Hooks.Failed("fix the currency icon of a price", e);
            }
        }
    }
}
