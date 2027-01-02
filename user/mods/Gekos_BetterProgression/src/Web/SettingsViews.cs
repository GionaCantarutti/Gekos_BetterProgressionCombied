namespace GekosBetterProgression.Web;

/// <summary>
/// One of the entries on the left of the settings page. Shows the options of a section, big sections are split between several of them
/// </summary>
public record SettingsView(string Id, params string[] Path)
{
    /// <summary>Views that aren't called like the option they show have a name among the texts of the page</summary>
    public string? TextId { get; init; }

    public string Title => TextId is null ? SettingsUi.TitleOf(Path) : Texts.Of(TextId);

    /// <summary>Only show these options of the section. Null for all of them</summary>
    public string[]? Only { get; init; }
    public string[] Except { get; init; } = [];

    /// <summary>What the trader preview starts with, for the views that have one</summary>
    public OfferKind? Offers { get; init; }
    public bool HasPreview { get; init; }

    /// <summary>Draws what the settings of a module do, for the modules that have something to show</summary>
    public Type? ModulePreview => SettingsViews.Previews.GetValueOrDefault(Id);

    public bool Includes(string option) => Only?.Contains(option) ?? !Except.Contains(option);

    /// <summary>True if an option can be found in this view</summary>
    public bool Contains(string[] path)
    {
        return path.Length >= Path.Length && path.Take(Path.Length).SequenceEqual(Path) && (path.Length == Path.Length || Includes(path[Path.Length]));
    }
}

public static class SettingsViews
{
    public const string GENERAL = "general";
    public const string SECURE_CONTAINERS = nameof(GekoConfig.secureContainerProgression);

    public const string OTHER_MODS = nameof(GekoConfig.otherMods);

    private const string REBALANCING = nameof(GekoConfig.algorithmicalRebalancing);
    private const string AMMO = nameof(GekoConfig.AlgorithmicalRebalancing.ammoRules);
    private const string WEAPONS = nameof(GekoConfig.AlgorithmicalRebalancing.weaponRules);
    private const string UPSHIFT = nameof(GekoConfig.AlgorithmicalRebalancing.WeaponRules.upshiftRules);
    private const string MAGAZINES = nameof(GekoConfig.AlgorithmicalRebalancing.WeaponRules.magazineRules);
    private static readonly string[] EXCEPTIONS = [nameof(GekoConfig.AlgorithmicalRebalancing.explicitLoyaltyDelta), nameof(GekoConfig.AlgorithmicalRebalancing.explicitLoyaltyOverride)];

    //These don't get an entry of their own, or not among the modules
    private static readonly string[] ELSEWHERE = [nameof(GekoConfig.disableVibeCodedFeatures), nameof(GekoConfig.containerVariants), REBALANCING, nameof(GekoConfig.loadOrder), nameof(GekoConfig.dev)];

    public static readonly Dictionary<string, Type> Previews = new()
    {
        [nameof(GekoConfig.fleaMarketChanges)] = typeof(FleaPreview),
        [nameof(GekoConfig.hideoutBuildsChanges)] = typeof(HideoutPreview),
        [nameof(GekoConfig.stashProgression)] = typeof(StashPreview),
        [nameof(GekoConfig.skillChanges)] = typeof(SkillsPreview),
        [nameof(GekoConfig.refChanges)] = typeof(RefPreview),
        [nameof(GekoConfig.bitcoinChanges)] = typeof(BitcoinPreview)
    };

    public static readonly SettingsView[] Modules = OptionTypes.OptionsOf(typeof(GekoConfig))
        .Where(option => !ELSEWHERE.Contains(option.Name))
        .OrderBy(option => option.PropertyType.GetProperty("enable") is null) //The ones without a switch at the end
        .Select(option => new SettingsView(option.Name, option.Name)).ToArray();

    public static readonly SettingsView[] Rebalancing =
    [
        new(REBALANCING, REBALANCING) { TextId = "views.basics", Except = [AMMO, WEAPONS, .. EXCEPTIONS], HasPreview = true },
        new("ammo", REBALANCING, AMMO) { TextId = "views.ammo", HasPreview = true, Offers = OfferKind.Ammo },
        new("weapons", REBALANCING, WEAPONS) { TextId = "views.weapons", Except = [UPSHIFT, MAGAZINES], HasPreview = true, Offers = OfferKind.Weapon },
        new("power", REBALANCING, WEAPONS, UPSHIFT) { TextId = "views.power", HasPreview = true, Offers = OfferKind.Weapon },
        new("magazines", REBALANCING, WEAPONS, MAGAZINES) { TextId = "views.magazines", HasPreview = true, Offers = OfferKind.Magazine },
        new("exceptions", REBALANCING) { TextId = "views.exceptions", Only = EXCEPTIONS, HasPreview = true }
    ];

    public static readonly SettingsView[] Other = [new(nameof(GekoConfig.loadOrder), nameof(GekoConfig.loadOrder)), new(nameof(GekoConfig.dev), nameof(GekoConfig.dev))];

    public static readonly SettingsView[] All = [.. Modules, .. Rebalancing, .. Other];

    public static SettingsView? Of(string[] path)
    {
        if (path[0] == nameof(GekoConfig.containerVariants)) return All.First(view => view.Id == SECURE_CONTAINERS);
        return All.Where(view => view.Contains(path)).MaxBy(view => view.Path.Length);
    }
}
