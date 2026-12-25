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
        new(ATHLETICS, "Speed multiplier", "How much faster each level makes you walk and sprint. 2 is twice as much as in the base game, 0 is no speed at all from levels. Walking can't go past the highest walking speed of the game",
            SKILLS, MULTIPLIERS, BONUSES, "StrengthBuffSprintSpeedInc"),
        new(ATHLETICS, "Jump height multiplier", "How much higher each level makes you jump. 2 is twice as much as in the base game",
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
