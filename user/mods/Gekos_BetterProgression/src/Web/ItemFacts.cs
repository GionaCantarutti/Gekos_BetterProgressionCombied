using System.Globalization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Web;

/// <summary>
/// What's worth knowing about an item to judge if it's sold at the right level
/// </summary>
[Injectable(InjectionType.Singleton)]
public class ItemFacts(Context context, NameService names)
{
    private readonly Dictionary<(MongoId, OfferKind), string> summaries = new();

    /// <summary>One short line that tells similar items apart, such as "30 rounds · 5.45x39"</summary>
    public string Summary(MongoId item, OfferKind kind)
    {
        lock (summaries)
        {
            if (!summaries.TryGetValue((item, kind), out var known)) summaries[(item, kind)] = known = string.Join(" · ", Describe(item, kind).Where(fact => !string.IsNullOrEmpty(fact)));
            return known;
        }
    }

    private IEnumerable<string?> Describe(MongoId item, OfferKind kind)
    {
        if (PropertiesOf(item) is not { } properties) yield break;

        switch (kind)
        {
            case OfferKind.Weapon:
                yield return NameService.CaliberName(properties.AmmoCaliber ?? "");
                yield return NameService.FireModeName(Utils.BestFiremode(context.tables.Templates.Items[item]));
                break;
            case OfferKind.Ammo:
                var (ammo, count) = AmmoOf(item);
                yield return (count > 1 ? $"{count}x " : "") + NameService.CaliberName(ammo?.Caliber ?? "");
                yield return $"{ammo?.PenetrationPower} pen";
                yield return $"{DamageOf(ammo)} dmg";
                break;
            case OfferKind.Magazine:
                yield return $"{Capacity(properties)} rounds";
                var calibers = CalibersOfMagazine(properties);
                yield return calibers.FirstOrDefault() + (calibers.Count > 1 ? $" +{calibers.Count - 1}" : "");
                break;
            default:
                yield return names.CategoryOf(item);
                break;
        }
    }

    /// <summary>The stats that say how good the item is</summary>
    public IEnumerable<(string name, string value)> Stats(MongoId item, OfferKind kind)
    {
        if (PropertiesOf(item) is not { } properties) yield break;

        switch (kind)
        {
            case OfferKind.Weapon:
                yield return ("Caliber", NameService.CaliberName(properties.AmmoCaliber ?? ""));
                yield return ("Fire modes", string.Join(", ", properties.WeapFireType?.Select(NameService.FireModeName) ?? []));
                yield return ("Fire rate", $"{Number(properties.BFirerate)} rpm");
                yield return ("Ergonomics", Number(properties.Ergonomics));
                yield return ("Vertical recoil", Number(properties.RecoilForceUp));
                break;
            case OfferKind.Ammo:
                var (ammo, count) = AmmoOf(item);
                yield return ("Caliber", NameService.CaliberName(ammo?.Caliber ?? ""));
                if (count > 1) yield return ("Rounds in the box", count.ToString());
                yield return ("Penetration", Number(ammo?.PenetrationPower));
                yield return ("Damage", DamageOf(ammo));
                yield return ("Armor damage", $"{Number(ammo?.ArmorDamage)}%");
                break;
            case OfferKind.Magazine:
                yield return ("Caliber", string.Join(", ", CalibersOfMagazine(properties)));
                yield return ("Size", $"{Capacity(properties)} rounds");
                yield return ("Loading and unloading time", Change(properties.LoadUnloadModifier) + "%");
                yield return ("Checking time", Change(properties.CheckTimeModifier) + "%");
                yield return ("Ergonomics", Change(properties.Ergonomics));
                break;
            case OfferKind.Part:
                yield return ("Type", names.CategoryOf(item) ?? "");
                yield return ("Ergonomics", Change(properties.Ergonomics));
                yield return ("Recoil", Change(properties.Recoil) + "%");
                break;
            default:
                yield return ("Type", names.CategoryOf(item) ?? "");
                break;
        }
    }

    private TemplateItemProperties? PropertiesOf(MongoId item) => context.tables.Templates.Items.GetValueOrDefault(item)?.Properties;

    //The item itself, or what's inside if it's a box
    private (TemplateItemProperties? ammo, int count) AmmoOf(MongoId item)
    {
        var properties = PropertiesOf(item);
        var box = properties?.StackSlots?.FirstOrDefault();
        if (box?.Properties?.Filters?.FirstOrDefault()?.Filter?.FirstOrDefault() is not { } inside) return (properties, 1);
        return (PropertiesOf(inside), (int)(box.MaxCount ?? 1));
    }

    private static string DamageOf(TemplateItemProperties? ammo) => ammo?.ProjectileCount > 1 ? $"{ammo.ProjectileCount}x{Number(ammo.Damage)}" : Number(ammo?.Damage);

    private static int Capacity(TemplateItemProperties magazine) => (int)(magazine.Cartridges?.FirstOrDefault()?.MaxCount ?? 0);

    private List<string> CalibersOfMagazine(TemplateItemProperties magazine)
    {
        var fitting = magazine.Cartridges?.FirstOrDefault()?.Properties?.Filters?.SelectMany(filter => filter.Filter ?? []) ?? [];
        return fitting.Select(ammo => PropertiesOf(ammo)?.Caliber).OfType<string>().Distinct().Select(NameService.CaliberName).ToList();
    }

    private static string Number(double? value) => (value ?? 0).ToString("0.##", CultureInfo.InvariantCulture);
    private static string Change(double? value) => (value ?? 0).ToString("+0.##;−0.##;0", CultureInfo.InvariantCulture);
}
