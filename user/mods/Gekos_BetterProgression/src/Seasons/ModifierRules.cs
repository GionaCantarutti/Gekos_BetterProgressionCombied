using GekosBetterProgression.Web;
using SPTarkov.Server.Core.Models.Eft.Seasons;

namespace GekosBetterProgression.Seasons;

/// <param name="Why">Completes the sentence "Hidden because..."</param>
/// <param name="Option">The setting that does it, if there is one</param>
public record Cause(string Why, string Option);

/// <summary>
/// Decides which modifiers can be picked when creating a character and which ones can be bought later
/// </summary>
public static class ModifierRules
{
    //What the modifiers of Seasonal Character do, as written in its season files
    private const string NO_FLEA = "flea_market_npc_only";
    private const string NO_SCAV_RAIDS = "scav_disabled";
    private const string NO_FIR_FOR_HIDEOUT = "hideout_fir";
    private const string NOTHING = "stub";

    //These only ever did something on the official servers
    private static readonly string[] WITHOUT_EFFECT = [NOTHING, "lucky", "unlucky"];

    //The cheat that gives as many points as anyone could need
    private const int CHEAT_POINTS = 1000;

    private static Cause FLEA => new(Texts.Of("reasons.flea"), "fleaMarketChanges.disableFleaMarket");

    /// <summary>The settings that can make modifiers pointless, apart from the ones of the modifiers themselves</summary>
    public static readonly HashSet<string> Options =
    [
        FLEA.Option, "fleaMarketChanges.barterOnly.enable", "skillChanges.enable", "skillChanges.skillPointsSystem.enable", "skillChanges.skillPointsSystem.limitToPlayerLevel",
        "misc.disableScavRaids", "misc.foundInRaid.hideout"
    ];

    /// <summary>What a modifier does. The ones from season files can have effects that the game itself doesn't know</summary>
    public static HashSet<string> EffectsOf(SeasonalPerk modifier, SeasonalCharacterMod mod)
    {
        var own = mod.CodeEffects.GetValueOrDefault(modifier.Id.ToString())?.Select(effect => effect["effectId"]?.ToString() ?? "") ?? [];
        var effects = (modifier.Effects ?? []).Select(effect => effect.EffectId).Concat(own).ToHashSet();
        if (effects.Count > 1) effects.Remove(NOTHING);
        return effects;
    }

    public static bool BlocksFlea(SeasonalPerk modifier, SeasonalCharacterMod mod) => EffectsOf(modifier, mod).Contains(NO_FLEA);

    /// <summary>Why a modifier would be pointless with these settings, or null if it isn't</summary>
    public static Cause? Pointless(GekoConfig config, SeasonalPerk modifier, SeasonalCharacterMod mod, bool later)
    {
        if (OwnModifiers.Find(modifier.Id) is { } own)
        {
            if (!own.Settings(config.seasonModifiers.ownModifiers).enable) return new(Texts.Of("reasons.ownOptions"), $"seasonModifiers.ownModifiers.{own.Key}.enable");
            if (OwnModifiers.AboutPoints.Contains(own) && !config.skillChanges.enable) return new(Texts.Of("reasons.skills"), "skillChanges.enable");
            if (OwnModifiers.AboutPoints.Contains(own) && !config.skillChanges.skillPointsSystem.enable) return new(Texts.Of("reasons.skillPoints"), "skillChanges.skillPointsSystem.enable");
            if (own == OwnModifiers.MasterOfNone && config.skillChanges.skillPointsSystem is { limitToPlayerLevel: true, playerLevelSkillCapMultiplier: <= 1 }) return new(Texts.Of("reasons.pmcLevel"), "skillChanges.skillPointsSystem.limitToPlayerLevel");
            if (own != OwnModifiers.CashIsTrash) return null;
            if (config.fleaMarketChanges.disableFleaMarket) return FLEA;
            return config.fleaMarketChanges.barterOnly is { enable: true, cashOfferPercent: <= 0 } ? new(Texts.Of("reasons.barterFlea"), "fleaMarketChanges.barterOnly.enable") : null;
        }

        var effects = EffectsOf(modifier, mod);
        if (effects.Contains(NO_FLEA) && config.fleaMarketChanges.disableFleaMarket) return FLEA;
        if (effects.Contains(NO_SCAV_RAIDS) && config.misc.disableScavRaids) return new(Texts.Of("reasons.scavs"), "misc.disableScavRaids");
        if (effects.Contains(NO_FIR_FOR_HIDEOUT) && config.misc.foundInRaid.hideout == FirRule.notRequired) return new(Texts.Of("reasons.hideoutFir"), "misc.foundInRaid.hideout");
        if (later && effects.All(WITHOUT_EFFECT.Contains)) return new(Texts.Of("reasons.noEffect"), "");
        return null;
    }

    /// <summary>Why a modifier can't be on a character that already exists no matter the settings, or null if it can</summary>
    public static string? NeverLater(SeasonalPerk modifier, SeasonalCharacterMod mod)
    {
        if (modifier.Points >= CHEAT_POINTS) return Texts.Of("reasons.cheat");
        return OwnModifiers.Find(modifier.Id)?.AtStartOnly == true || mod.AtStartOnly(modifier.Id) ? Texts.Of("reasons.newOnly") : null;
    }

    /// <summary>Why a modifier isn't offered, or null if it is</summary>
    public static string? WhyNot(GekoConfig config, SeasonalPerk modifier, SeasonalCharacterMod mod, bool later)
    {
        if (later)
        {
            if (!config.seasonModifiers.buying.enable) return Texts.Of("reasons.buyingOff");
            if (NeverLater(modifier, mod) is { } never) return never;
            if (!config.seasonModifiers.buying.allowDrawbacks && modifier.Points > 0) return Texts.Of("reasons.drawbacksOff");
        }
        var rules = later ? config.seasonModifiers.buyLater : config.seasonModifiers.pickAtCreation;
        return rules.GetValueOrDefault(modifier.Id.ToString()) switch
        {
            ModifierRule.always => null,
            ModifierRule.never => Texts.Of("reasons.never"),
            _ => Pointless(config, modifier, mod, later)?.Why
        };
    }

    /// <summary>Skill points that buying a modifier costs. Negative for drawbacks, which give points instead</summary>
    public static int PriceOf(GekoConfig config, SeasonalPerk modifier)
    {
        var buying = config.seasonModifiers.buying;
        int points = modifier.Points ?? 0;
        double multiplier = buying.individualMultipliers.GetValueOrDefault(modifier.Id.ToString(), 1) * (points < 0 ? buying.costMultiplier : buying.drawbackMultiplier);
        double price = Math.Abs(points) * Math.Max(0, multiplier);
        int rounded = (int)Math.Round(price, MidpointRounding.AwayFromZero);
        return points < 0 ? rounded : -rounded;
    }

    /// <summary>The individual multiplier that makes a modifier cost, or give, this many skill points. Null if none does</summary>
    public static double? MultiplierFor(GekoConfig config, SeasonalPerk modifier, int price)
    {
        var buying = config.seasonModifiers.buying;
        int points = modifier.Points ?? 0;
        double usual = Math.Abs(points) * (points < 0 ? buying.costMultiplier : buying.drawbackMultiplier);
        return usual > 0 ? Math.Round(Math.Max(0, price) / usual, 4) : null;
    }
}
