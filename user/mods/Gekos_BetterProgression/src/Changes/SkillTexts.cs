using System.Globalization;

namespace GekosBetterProgression.Changes;

/// <summary>
/// What the tooltips of the improved skills say. The bonuses themselves are made by the client. New ones have to take over IDs that the game knows but doesn't use,
/// those have to match SkillImprovements.cs in the client
/// </summary>
public static class SkillTexts
{
    public static bool IsNeeded(GekoConfig config) => config.skillChanges.enable && config.skillChanges.improvements.enable;

    public static bool Apply(Context context)
    {
        var (texts, english) = TextsFor(context.config);
        foreach (var (language, locale) in context.tables.Locales.Global)
        {
            locale.AddTransformer(known =>
            {
                if (known is null) return known;
                foreach (var (key, text) in texts) known[key] = text;
                if (language == "en") foreach (var (key, text) in english) known[key] = text;
                return known;
            });
        }
        return true;
    }

    //The second ones only replace descriptions in English, the other languages keep the ones of the game
    private static (Dictionary<string, string> texts, Dictionary<string, string> english) TextsFor(GekoConfig config)
    {
        var improvements = config.skillChanges.improvements;
        Dictionary<string, string> texts = [], english = [];
        if (!improvements.enable) return (texts, english);

        if (improvements.searchAndAttention.separateRoles)
        {
            texts["AttentionLootSpeed"] = "Increases the speed of opening containers and bodies by [{0:0.#%}]";
            //The game has no text for this one
            texts["SearchSpeed"] = "Increases the speed of finding items in containers and bodies by [{0:0.#%}]";
            texts["CharismaBuff2"] = "Each item has a chance of [{0:0.#%}] to be found instantly";
            english["AttentionDescription"] = "Attention allows you to open containers and bodies faster, and sometimes you notice an item right away.";
            english["SearchDescription"] = "The Search skill allows you to find the items in bodies and containers faster.";
        }

        if (improvements.perception.enable)
        {
            texts["AimMasterWiggle"] = "Your own steps sound [{0:0.#%}] quieter to you. Everyone else still hears them as usual";
            english["PerceptionDescription"] = "Perception allows you to hear others from further away, and your own steps distract you less.";
        }

        if (improvements.vitality.enable)
        {
            string rate = improvements.vitality.healingMultiplier == 1 ? "as fast as" : $"[{Number(improvements.vitality.healingMultiplier)}] times as fast as";
            texts["VitalityBuffRegeneration"] = $"Regenerates health in raids {rate} in the hideout, as long as you're not bleeding";
        }

        if (improvements.surgery.enable)
        {
            texts["RecoilControlElite"] = $"Limbs come back with [{Number(improvements.surgery.limbHealthPercent)}%] of their health after surgery{(improvements.surgery.canMove ? ", and you can walk during it" : "")}";
        }

        if (improvements.throwables.enable)
        {
            texts["ThrowingSpeedBuff"] = "Increases the speed of taking out and throwing grenades by [{0:0.#%}]";
            texts["RecoilControlImprove"] = "Tap the grenade key to throw a grenade right away. Hold it to take the grenade out as usual";
        }

        var troubleshooting = improvements.troubleshootingSkill;
        if (troubleshooting.enable)
        {
            texts["AimMasterSpeed"] = "Reduces the chance of malfunctions by [{0:0.#%}]";
            texts["AimMasterElite"] = $"Prevents a malfunction every [{Number(troubleshooting.minutesBetweenPreventions)}] minutes. After that there can't be any for [{Number(troubleshooting.secondsWithoutMalfunctions)}] seconds";
            english["TroubleShootingDescription"] = "Troubleshooting skill makes weapon malfunctions less common and easier to fix.";
        }

        return (texts, english);
    }

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
