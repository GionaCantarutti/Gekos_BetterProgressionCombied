using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Services.Locales;

namespace GekosBetterProgression.Web;

public record NamedId(string Id, string Name, string Type);

/// <summary>
/// Turns the IDs used all over the config into names
/// </summary>
[Injectable(InjectionType.Singleton)]
public class NameService(Context context, LocaleService localeService)
{
    private readonly Lazy<Dictionary<string, string>> texts = new(() => localeService.GetLocaleDb());
    private readonly Lazy<Dictionary<string, NamedId>> known = new(() => Collect(context, localeService.GetLocaleDb()));

    private static Dictionary<string, NamedId> Collect(Context context, Dictionary<string, string> texts)
    {
        var result = new Dictionary<string, NamedId>();
        void Add(string id, string? name, string type)
        {
            if (!string.IsNullOrWhiteSpace(name)) result.TryAdd(id, new NamedId(id, name, type));
        }

        foreach (var (id, trader) in context.tables.Traders) Add(id, texts.GetValueOrDefault($"{id} Nickname") ?? trader.Base.Nickname, "Trader");

        foreach (var (id, item) in context.tables.Templates.Items)
        {
            bool isCategory = item.Type == "Node";
            Add(id, isCategory ? item.Name : texts.GetValueOrDefault($"{id} Name") ?? item.Name, isCategory ? "Item category" : "Item");
        }

        foreach (var category in context.tables.Templates.Handbook.Categories) Add(category.Id, texts.GetValueOrDefault(category.Id), "Item category");

        foreach (var trader in context.tables.Traders.Values)
        {
            foreach (var offer in trader.Assort?.Items?.Where(Utils.IsOffer) ?? [])
            {
                if (result.TryGetValue(offer.Template, out var item)) Add(offer.Id, $"{item.Name} from {result.GetValueOrDefault(trader.Base.Id)?.Name}", "Offer");
            }
        }

        return result;
    }

    /// <summary>Null if it's not the ID of something</summary>
    public string? NameOf(string id) => known.Value.GetValueOrDefault(id)?.Name;

    public string ShortNameOf(MongoId item)
    {
        string? name = texts.Value.GetValueOrDefault($"{item} ShortName");
        return string.IsNullOrWhiteSpace(name) ? NameOf(item) ?? item : name;
    }

    public IEnumerable<NamedId> Search(string text, int limit)
    {
        text = text.Trim();
        if (text.Length < 2) return [];

        return known.Value.Values
            .Where(entry => entry.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || entry.Id == text)
            .OrderBy(entry => !entry.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            .ThenBy(entry => entry.Name.Length)
            .Take(limit);
    }
}
