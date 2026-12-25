using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace gekos_api.Game.Trading
{
    //What a trader pays for an item. The server pays whatever price the client asks for, so this is the only place that has to change
    class SalePriceHook : ModulePatch
    {
        //Applied one after the other, in the order they're in
        public static readonly List<Action<Sale>> Rules = new List<Action<Sale>>();

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Trader), nameof(Trader.GetUserItemPrice));
        }

        [PatchPostfix]
        private static void Postfix(ref Il2CppSystem.Nullable<Trader.ItemPrice> __result, Trader __instance, Item item)
        {
            var sale = new Sale(__instance, item, __result);
            foreach (Action<Sale> rule in Rules)
            {
                try
                {
                    rule(sale);
                }
                catch (Exception e)
                {
                    Hooks.Failed("change the price of an item", e);
                }
            }
            if (sale.Changed) __result = sale.Result;
        }
    }

    class Sale(Trader trader, Item item, Il2CppSystem.Nullable<Trader.ItemPrice> price)
    {
        public bool Changed { get; private set; }
        public Il2CppSystem.Nullable<Trader.ItemPrice> Result { get; private set; } = price;

        public string TraderId => trader.Id;
        public string ItemTemplate => item.TemplateId.ToString();

        //False if the trader doesn't want the item, or if it's worth so little that the price got rounded to nothing
        public bool HasPrice => Result != null && Result.HasValue;
        public bool TraderWantsItem => trader._supplyData != null && trader.Info.CanBuyItem(item);

        //Only valid if there's a price. Setting it when there isn't one uses the currency of the trader
        public int Price
        {
            get => Result.Value.Amount;
            set
            {
                Il2CppSystem.Nullable<MongoID> currency = HasPrice
                    ? Result.Value.CurrencyId
                    : new Il2CppSystem.Nullable<MongoID>(CurrencyUtil.GetCurrencyId(trader.Settings.Currency));
                Result = new Il2CppSystem.Nullable<Trader.ItemPrice>(new Trader.ItemPrice(currency, value));
                Changed = true;
            }
        }
    }
}
