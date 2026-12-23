using System.Globalization;
using System.Text.RegularExpressions;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Services.Locales;

namespace GekosBetterProgression.Web;

//Detail is what tells apart things with the same name
public record NamedId(string Id, string Name, string Detail);

/// <summary>
/// Knows everything that can be written in the options that refer to something in the game, and what it's called
/// </summary>
[Injectable(InjectionType.Singleton)]
public partial class NameService(Context context, LocaleService localeService)
{
    private const string SECURE_CONTAINER = "5448bf274bdc2dfc2f8b456a";
    private static readonly string[] FIRE_MODES = ["manual", "semiauto", "burst", "fullauto"];

    private readonly Lazy<Dictionary<string, string>> texts = new(() => localeService.GetLocaleDb());
    private Dictionary<IdKind, Dictionary<string, NamedId>>? known;

    private Dictionary<IdKind, Dictionary<string, NamedId>> Known => known ??= Collect();

    private Dictionary<IdKind, Dictionary<string, NamedId>> Collect()
    {
        var result = Enum.GetValues<IdKind>().ToDictionary(kind => kind, _ => new Dictionary<string, NamedId>());
        var items = context.tables.Templates.Items;

        void Add(string id, string? name, string detail, params IdKind[] kinds)
        {
            foreach (var kind in kinds) result[kind].TryAdd(id, new NamedId(id, string.IsNullOrWhiteSpace(name) ? id : name, detail));
        }

        foreach (var (id, trader) in context.tables.Traders) Add(id, Text($"{id} Nickname") ?? trader.Base.Nickname, "", IdKind.Trader);

        foreach (var (id, item) in items)
        {
            if (item.Type == "Node")
            {
                Add(id, Text($"{id} Name") ?? Words(item.Name ?? id), "category", IdKind.ItemCategory, IdKind.ItemOrCategory);
                continue;
            }

            string name = Text($"{id} Name") ?? item.Name ?? id;
            Add(id, name, id, IdKind.Item, IdKind.ItemOrCategory);
            if (item.Properties?.Grids?.Any() == true) Add(id, name, id, IdKind.Container);
            if (item.Parent == SECURE_CONTAINER) Add(id, name, id, IdKind.SecureContainer);

            if (item.Properties?.WeapClass is { Length: > 0 } weaponClass && context.itemHelper.IsOfBaseclass(id, BaseClasses.WEAPON))
            {
                Add(id, name, id, IdKind.Weapon);
                Add(weaponClass, null, "", IdKind.WeaponClass);
            }
            foreach (string? caliber in new[] { item.Properties?.AmmoCaliber, item.Properties?.Caliber })
            {
                if (!string.IsNullOrEmpty(caliber)) Add(caliber, CaliberName(caliber), caliber, IdKind.Caliber);
            }
        }

        foreach (var trader in context.tables.Traders.Values)
        {
            string? traderName = result[IdKind.Trader].GetValueOrDefault(trader.Base.Id)?.Name;
            foreach (var offer in trader.Assort?.Items?.Where(Utils.IsOffer) ?? [])
            {
                Add(offer.Id, $"{NameOf(result, IdKind.Item, offer.Template)} from {traderName}", Price(trader.Assort!.BarterScheme?.GetValueOrDefault(offer.Id)?.FirstOrDefault()), IdKind.Offer);
            }
        }

        foreach (string skill in Enum.GetNames<SkillTypes>()) Add(skill, Text(skill), skill, IdKind.Skill);
        foreach (string buff in SkillBuffs()) Add(buff, null, "", IdKind.SkillBuff);
        foreach (string mode in FIRE_MODES) Add(mode, null, "", IdKind.FireMode);
        foreach (string stat in AlgoRebalance.Magazines.HigherIsBetter.Keys) Add(stat, null, "", IdKind.MagazineStat);

        return result;
    }

    //The server doesn't know them, but the comments of the config have the complete list
    private static IEnumerable<string> SkillBuffs()
    {
        string config = ConfigLoader.DefaultsText;
        int start = config.IndexOf($"\"{nameof(GekoConfig.SkillChanges.CustomMultipliers.skillBuffMultipliers)}\"");
        string section = config[start..config.IndexOf('}', start)];
        return OnlyAName().Matches(section).Select(match => match.Groups[1].Value);
    }

    private string? Text(string key)
    {
        string? text = texts.Value.GetValueOrDefault(key);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static string? NameOf(Dictionary<IdKind, Dictionary<string, NamedId>> known, IdKind kind, string id) => known[kind].GetValueOrDefault(id)?.Name;

    public bool Exists(IdKind kind, string id) => Known[kind].ContainsKey(id);

    /// <summary>Null if there is no such thing</summary>
    public string? NameOf(IdKind kind, string id) => NameOf(Known, kind, id);

    public string ItemName(string id) => NameOf(IdKind.Item, id) ?? id;
    public string TraderName(string id) => NameOf(IdKind.Trader, id) ?? id;
    public string ShortNameOf(MongoId item) => Text($"{item} ShortName") ?? ItemName(item);

    public string Price(IEnumerable<BarterScheme>? price)
    {
        return string.Join(" + ", (price ?? []).Select(part => $"{part.Count?.ToString("#,0.##", CultureInfo.InvariantCulture)} {ShortNameOf(part.Template)}"));
    }

    public IEnumerable<string> All(IdKind kind) => Known[kind].Keys;

    public List<NamedId> Search(IdKind kind, string text, int limit)
    {
        text = text.Trim();
        return Known[kind].Values
            .Where(entry => entry.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || entry.Id.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => !entry.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            .ThenBy(entry => text.Length == 0 ? 0 : entry.Name.Length)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit).ToList();
    }

    /// <summary>What a weapon competes with, such as "5.45x39, fullauto"</summary>
    public string WeaponGroup(string weapon)
    {
        if (!Exists(IdKind.Weapon, weapon)) return "Not found";
        var item = context.tables.Templates.Items[weapon];
        return $"{CaliberName(item.Properties?.AmmoCaliber ?? "")}, {Utils.BestFiremode(item)}";
    }

    //Caliber556x45NATO becomes "5.56x45 NATO"
    public static string CaliberName(string caliber)
    {
        var match = CaliberParts().Match(caliber);
        if (!match.Success) return caliber.Replace("Caliber", "");

        string size = match.Groups[1].Value;
        int number = int.Parse(size);
        if (number == 366) size = ".366";
        else if (number == 127) size = "12.7";
        else if (number is > 40 and < 100) size = $"{size[0]}.{size[1]}";
        else if (number > 100 && match.Groups[2].Length > 0) size = $"{size[..^2]}.{size[^2..]}";

        string rest = match.Groups[3].Value;
        return size + match.Groups[2].Value + (rest == "g" ? " gauge" : rest.Length > 1 ? " " + rest : rest);
    }

    //BarterItem becomes "Barter item"
    private static string Words(string name)
    {
        string text = string.Join(' ', Capitals().Split(name).Where(word => word.Length > 0).Select(word => word.ToLowerInvariant()));
        return text.Length == 0 ? name : char.ToUpperInvariant(text[0]) + text[1..];
    }

    [GeneratedRegex(@"^Caliber(\d+)(x\d+)?(.*)$")]
    private static partial Regex CaliberParts();

    [GeneratedRegex("(?=[A-Z][a-z])")]
    private static partial Regex Capitals();

    [GeneratedRegex(@"^\s*//([A-Z][A-Za-z0-9]+)\s*$", RegexOptions.Multiline)]
    private static partial Regex OnlyAName();
}
