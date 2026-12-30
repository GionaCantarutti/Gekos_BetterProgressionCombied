using System.Security.Cryptography;
using System.Text;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace GekosBetterProgression.Seasons;

/// <param name="Key">The name of its section in the config, which its ID is made from. Characters remember the ID, so this can't change</param>
/// <param name="AtStartOnly">It would be pointless or unfair on a character that's already being played</param>
public record OwnModifier(string Key, string Name, Func<GekoConfig.SeasonModifiers.OwnModifiers, string> Describe, Func<GekoConfig.SeasonModifiers.OwnModifiers, GekoConfig.SeasonModifiers.OwnModifier> Settings, bool AtStartOnly = false)
{
    public MongoId Id { get; } = OwnModifiers.IdOf(Key);
    public string Picture => $"/files/seasonal-perks/gekos-{Key.ToLowerInvariant()}";
}

/// <summary>
/// The modifiers that this mod adds to the ones of Seasonal Character
/// </summary>
public static class OwnModifiers
{
    public static readonly OwnModifier HeadStart = new("headStart", "Head Start",
        own => $"Start with {Count(own.headStart.extraSkillPoints, "extra skill point")}", own => own.headStart, true);

    public static readonly OwnModifier QuickLearner = new("quickLearner", "Quick Learner",
        own => $"Get an extra skill point {Every(own.quickLearner.levelsPerExtraPoint)}", own => own.quickLearner, true);

    public static readonly OwnModifier SlowLearner = new("slowLearner", "Slow Learner",
        own => $"Get one fewer skill point {Every(own.slowLearner.levelsPerLostPoint)}", own => own.slowLearner);

    public static readonly OwnModifier UnderTheCounter = new("underTheCounter", "Under the Counter",
        own => $"Traders sell guns and ammo {Levels(own.underTheCounter.loyaltyLevelsLater)} later\n• What they sell at the highest loyalty level doesn't change", own => own.underTheCounter, true);

    public static readonly OwnModifier LateBloomer = new("lateBloomer", "Late Bloomer",
        own => $"You gain no skill points until level {own.lateBloomer.firstLevelWithPoints}. After that you gain them as normal plus an additional one {Every(own.lateBloomer.levelsPerExtraPoint)}", own => own.lateBloomer, true);

    public static readonly OwnModifier MasterOfNone = new("masterOfNone", "Master of None",
        _ => "Skill points can't raise a skill above your PMC level", own => own.masterOfNone);

    public static readonly OwnModifier Haggler = new("haggler", "Haggler",
        own => $"Barter trades for guns and ammo unlock {Levels(own.haggler.loyaltyLevelsEarlier)} earlier", own => own.haggler);

    public static readonly OwnModifier CashIsTrash = new("cashIsTrash", "Cash Is Trash",
        _ => "On the flea market, other players only trade for items, never money", own => own.cashIsTrash);

    public static readonly OwnModifier[] All = [HeadStart, QuickLearner, SlowLearner, UnderTheCounter, LateBloomer, MasterOfNone, Haggler, CashIsTrash];

    /// <summary>The ones that only do something while there are skill points</summary>
    public static readonly OwnModifier[] AboutPoints = [HeadStart, QuickLearner, SlowLearner, LateBloomer, MasterOfNone];

    //Modifiers of which a character can only have one
    public static readonly OwnModifier[] Paces = [QuickLearner, SlowLearner, LateBloomer];

    public static OwnModifier? Find(MongoId id) => All.FirstOrDefault(modifier => modifier.Id == id);

    public static bool Has(PmcData? pmc, OwnModifier modifier) => pmc?.SeasonalPerks?.Contains(modifier.Id) == true;

    //Looks like one of the game's own IDs and is always the same for the same modifier
    public static MongoId IdOf(string key)
    {
        return new MongoId(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("gekosbetterprogression:" + key)))[..24]);
    }

    private static string Count(int count, string what) => count == 1 ? $"one {what}" : $"{count} {what}s";
    private static string Levels(int levels) => levels == 1 ? "one loyalty level" : $"{levels} loyalty levels";
    private static string Every(int levels) => levels <= 1 ? "every level" : levels == 2 ? "every other level" : $"every {levels} levels";
}
