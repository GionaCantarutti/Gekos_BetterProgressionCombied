using SPTarkov.Server.Core.Models.Enums;

namespace GekosBetterProgression.Changes;

public static class PriceChanges
{
    public static void Apply(Context context)
    {
        foreach (var (id, price) in context.config.misc.priceChanges)
        {
            if (context.tables.Templates.Handbook.Items.Find(item => item.Id == id) is not { } item) continue;
            item.Price = price;

            foreach (var assort in context.tables.Traders.Values.Select(trader => trader.Assort))
            {
                foreach (var offer in (assort?.Items ?? []).Where(offer => offer.Template == id))
                {
                    //Items that are only part of another offer don't have a price of their own
                    var cost = assort!.BarterScheme.GetValueOrDefault(offer.Id)?.FirstOrDefault()?.FirstOrDefault();
                    if (cost?.Template == Money.ROUBLES) cost.Count = price;
                }
            }
        }
    }
}
