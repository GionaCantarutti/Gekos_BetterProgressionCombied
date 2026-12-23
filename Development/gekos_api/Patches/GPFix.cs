using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System.Collections.Generic;
using System.Reflection;
using TMPro;

namespace gekos_api.Patches
{
    internal class GPFix : ModulePatch
    {
        private static TMP_SpriteAsset gpAsset;
        //Prices that were shown before the icon was found
        private static readonly List<TextMeshProUGUI> waiting = new List<TextMeshProUGUI>();

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TradingItemView), nameof(TradingItemView.SetPrice));
        }

        [PatchPostfix]
        static void Postfix(TradingItemView __instance)
        {
            TextMeshProUGUI currency = __instance._currency;
            if (currency == null) return;

            if (currency.spriteAsset == null)
            {
                if (gpAsset != null)
                {
                    currency.spriteAsset = gpAsset;
                    return;
                }
                waiting.RemoveAll(w => w == null || w.Pointer == currency.Pointer);
                waiting.Add(currency);
            }
            else if (gpAsset == null && currency.spriteAsset.name == "GP_for_trading_view")
            {
                gpAsset = currency.spriteAsset;
                foreach (TextMeshProUGUI text in waiting)
                {
                    if (text != null && text.spriteAsset == null) text.spriteAsset = gpAsset;
                }
                waiting.Clear();
            }
        }
    }
}
