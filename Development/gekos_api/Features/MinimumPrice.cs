using gekos_api.Game.Trading;

namespace gekos_api.Features
{
    //Makes it so that items whose sale price is close to 0 are sold for 1 instead of being unsellable
    static class MinimumPrice
    {
        public static void Enable()
        {
            SalePriceHook.Rules.Add(sale =>
            {
                //If the trader wants the item then the only reason for it not to have a price is that its value was close to 0
                if (!sale.HasPrice && sale.TraderWantsItem) sale.Price = 1;
            });
        }
    }
}
