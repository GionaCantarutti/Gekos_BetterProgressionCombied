using gekos_api.Game;
using gekos_api.Game.Trading;
using System.Collections.Generic;
using TMPro;

namespace gekos_api.Features
{
    //Some prices in GP coins are missing their icon. Copies it from the first one that has it
    static class GpIcon
    {
        private const string ICON_NAME = "GP_for_trading_view";

        private static TMP_SpriteAsset icon;
        //Prices that were shown before the icon was found
        private static readonly List<TextMeshProUGUI> waiting = new List<TextMeshProUGUI>();

        public static void Enable()
        {
            PriceLabelHook.Shown += Fix;
            Hooks.Enable(new PriceLabelHook());
        }

        private static void Fix(TextMeshProUGUI currency)
        {
            if (currency.spriteAsset == null)
            {
                if (icon != null)
                {
                    currency.spriteAsset = icon;
                    return;
                }
                waiting.RemoveAll(w => w == null || w.Pointer == currency.Pointer);
                waiting.Add(currency);
            }
            else if (icon == null && currency.spriteAsset.name == ICON_NAME)
            {
                icon = currency.spriteAsset;
                foreach (TextMeshProUGUI text in waiting)
                {
                    if (text != null && text.spriteAsset == null) text.spriteAsset = icon;
                }
                waiting.Clear();
            }
        }
    }
}
