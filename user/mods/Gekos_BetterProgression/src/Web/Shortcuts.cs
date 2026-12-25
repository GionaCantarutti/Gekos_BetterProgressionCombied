namespace GekosBetterProgression.Web;

/// <summary>
/// An option that is also shown in another section, where it's easier to find and has a name that makes sense there.
/// There's only one value, so changing it in one place also changes it in the other
/// </summary>
public record Shortcut(string Section, string Title, string Doc, params string[] Target)
{
    public string Id => string.Join('.', Target);
}

public static class Shortcuts
{
    private const string SKILLS = nameof(GekoConfig.skillChanges);
    private const string MULTIPLIERS = nameof(GekoConfig.SkillChanges.customMultipliers);
    private const string BONUSES = nameof(GekoConfig.SkillChanges.CustomMultipliers.skillBuffMultipliers);
    private const string XP = nameof(GekoConfig.SkillChanges.CustomMultipliers.skillXPMultipliers);
    private const string ATHLETICS = $"{SKILLS}.{nameof(GekoConfig.SkillChanges.athletics)}";

    //All of these are multipliers, which are 1 when they aren't listed
    private static readonly Shortcut[] ALL =
    [
        new(ATHLETICS, "Speed multiplier", "Multiplies only the extra speed you get from levels, not your whole speed. In the base game level 50 makes you walk about 12% and sprint about 28% faster than level 0. With 2 those become about 25% and 56%, with 0 levels don't make you any faster. Your speed at level 0 never changes, and walking can't go past the highest walking speed of the game",
            SKILLS, MULTIPLIERS, BONUSES, "StrengthBuffSprintSpeedInc"),
        new(ATHLETICS, "Jump height multiplier", "Multiplies only the extra height you get from levels, not the whole jump. In the base game level 50 makes you jump 20% higher than level 0. With 2 that becomes 40%, with 0 levels don't make you jump any higher. Your jump at level 0 never changes",
            SKILLS, MULTIPLIERS, BONUSES, "StrengthBuffJumpHeightInc"),
        new(ATHLETICS, "XP multiplier", "Applied to all the XP that Athletics gets, whatever it comes from",
            SKILLS, MULTIPLIERS, XP, "Taskperformance")
    ];

    public static IEnumerable<Shortcut> In(IEnumerable<string> section)
    {
        string path = string.Join('.', section);
        return ALL.Where(shortcut => shortcut.Section == path);
    }
}
