using gekos_api.Game.Trading;
using gekos_api.Helpers;
using gekos_api.Logic;

namespace gekos_api.Features
{
    //Multiplies what Ref pays for dogtags.
    //Relies on MinimumPrice having enabled the hook and added its own rule first, so that dogtags which were almost worthless are multiplied too
    static class DogtagPrice
    {
        public static void Enable(DogtagsConfig config)
        {
            SalePriceHook.Rules.Add(sale =>
            {
                if (!sale.HasPrice || sale.TraderId != config.traderId || !config.dogtags.Contains(sale.ItemTemplate)) return;
                sale.Price = PriceMath.Multiply(sale.Price, config.priceMultiplier);
            });
        }
    }
}
