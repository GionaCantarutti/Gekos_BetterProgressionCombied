using SPTarkov.Server.Core.Models.Spt.Config;
using System.Globalization;
using System.Text.RegularExpressions;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Services.Locales;

namespace GekosBetterProgression.Web;

//Detail is what tells apart things with the same name
public record NamedId(string Id, string Name, string Detail);

/// <summary>
/// Knows everything that can be written in the options that refer to something in the game, and what it's called
/// </summary>
[Injectable(InjectionType.Singleton)]
public partial class NameService(Context context, LocaleService localeService, Seasons.SeasonalCharacterMod seasonalCharacter, SPTarkov.Server.Core.Models.Spt.Tables.SeasonTable seasons, IReadOnlyList<SPTarkov.Server.Core.Models.Spt.Mod.SptMod> mods, BotConfig bots)
{
    private const string SECURE_CONTAINER = "5448bf274bdc2dfc2f8b456a";
    private static readonly string[] FIRE_MODES = ["manual", "semiauto", "burst", "fullauto"];

    //The ones that are known by something else than their size
    private static readonly Dictionary<string, string> CALIBERS = new()
    {
        ["Caliber1143x23ACP"] = ".45 ACP",
        ["Caliber127x33"] = ".50 AE",
        ["Caliber127x99"] = ".50 BMG",
        ["Caliber762x25TT"] = "7.62x25 TT",
        ["Caliber762x35"] = ".300 Blackout",
        ["Caliber784x49"] = ".308 ME",
        ["Caliber86x70"] = ".338 LM",
        ["Caliber9x33R"] = ".357 Magnum",
        ["Caliber9x18PM"] = "9x18 PM",
        ["Caliber9x18PMM"] = "9x18 PMM",
        ["Caliber9x19PARA"] = "9x19",
        ["Caliber40mmRU"] = "40mm VOG-25",
        ["Caliber725"] = "72.5mm rocket",
        ["Caliber20x1mm"] = "20x1mm"
    };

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

        foreach (var (id, quest) in context.tables.Templates.Quests) Add(id, Text($"{id} name") ?? id, Text($"{quest.TraderId} Nickname") ?? "", IdKind.Quest);
        foreach (string role in bots.Bosses) Add(role, Text($"QuestCondition/Elimination/Kill/BotRole/{role}"), role, IdKind.Boss);
        foreach (string skill in Enum.GetNames<SkillTypes>()) Add(skill, Text(skill), skill, IdKind.Skill);
        foreach (var buff in SkillBuffs.All) Add(buff.Id, null, buff.Description, IdKind.SkillBuff);
        foreach (string mode in FIRE_MODES) Add(mode, null, "", IdKind.FireMode);
        foreach (string stat in AlgoRebalance.Magazines.HigherIsBetter.Keys) Add(stat, null, "", IdKind.MagazineStat);

        foreach (var mod in mods) Add(mod.ModMetadata.ModGuid, mod.ModMetadata.Name, mod.ModMetadata.ModGuid, IdKind.Mod);

        if (seasonalCharacter.IsConnected)
        {
            foreach (var modifier in seasons.Perks.Personal) Add(modifier.Id, seasonalCharacter.NameOf(modifier.Id), $"{seasonalCharacter.SeasonOf(modifier.Id)}, {modifier.Points:+0;-0} points", IdKind.Modifier);
        }

        return result;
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

    /// <summary>What a season modifier does, the way the game says it</summary>
    public string? ModifierDescription(string id) => Text($"{id} description") is { } text ? System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "").Trim() : null;

    public string Price(IEnumerable<BarterScheme>? price)
    {
        return string.Join(" + ", (price ?? []).Select(part => $"{part.Count?.ToString("#,0.##", CultureInfo.InvariantCulture)} {ShortNameOf(part.Template)}"));
    }

    public IEnumerable<string> All(IdKind kind) => Known[kind].Keys;

    public List<NamedId> Search(IdKind kind, string text)
    {
        text = text.Trim();
        return Known[kind].Values
            .Where(entry => entry.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || entry.Id.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => !entry.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            .ThenBy(entry => text.Length == 0 ? 0 : entry.Name.Length)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>What a weapon competes with, such as "5.45x39, fullauto". What tells the groups apart is up to the settings</summary>
    public string WeaponGroup(string weapon, bool byCaliber, bool byFireMode)
    {
        if (!Exists(IdKind.Weapon, weapon)) return "Not in the game";
        var item = context.tables.Templates.Items[weapon];

        var parts = new List<string>();
        if (byCaliber) parts.Add(CaliberName(item.Properties?.AmmoCaliber ?? ""));
        if (byFireMode) parts.Add(Utils.BestFiremode(item));
        return parts.Count == 0 ? "All weapons" : string.Join(", ", parts);
    }

    /// <summary>What kind of item something is, such as "Foregrip"</summary>
    public string? CategoryOf(MongoId item)
    {
        return context.tables.Templates.Items.TryGetValue(item, out var template) ? NameOf(IdKind.ItemCategory, template.Parent) : null;
    }

    /// <summary>The name of whatever a step of the score is about</summary>
    public string SubjectName(string subject)
    {
        if (subject.StartsWith("Caliber")) return CaliberName(subject);
        return NameOf(IdKind.Trader, subject) ?? (Exists(IdKind.Item, subject) ? ShortNameOf(subject) : subject);
    }

    public string AreaName(HideoutAreas area) => Text($"hideout_area_{(int)area}_name") ?? area.ToString();
    public string FleaCategoryName(string category) => Text(category) ?? "";

    public static string FireModeName(string mode) => mode switch
    {
        "fullauto" => "full auto",
        "single" or "semiauto" => "semi-auto",
        "doubleaction" => "double action",
        "doublet" => "double tap",
        _ => mode
    };

    //Caliber556x45NATO becomes "5.56x45 NATO"
    public static string CaliberName(string caliber)
    {
        if (CALIBERS.TryGetValue(caliber, out var name)) return name;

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
}
