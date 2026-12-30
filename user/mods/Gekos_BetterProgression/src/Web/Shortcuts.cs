namespace GekosBetterProgression.Web;

/// <summary>
/// An option that is also shown in another section, where it's easier to find and has a name that makes sense there.
/// There's only one value, so changing it in one place also changes it in the other
/// </summary>
public record Shortcut(string Section, string TextId, params string[] Target)
{
    public string TitleId => TextId + ".title";
    public string DocId => TextId + ".tooltip";
    public string Title => Texts.Of(TitleId);
    public string Doc => Texts.Of(DocId);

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
        new(ATHLETICS, "shortcuts.speed",
            SKILLS, MULTIPLIERS, BONUSES, "StrengthBuffSprintSpeedInc"),
        new(ATHLETICS, "shortcuts.jump",
            SKILLS, MULTIPLIERS, BONUSES, "StrengthBuffJumpHeightInc"),
        new(ATHLETICS, "shortcuts.xp",
            SKILLS, MULTIPLIERS, XP, "Taskperformance")
    ];

    public static IEnumerable<Shortcut> In(IEnumerable<string> section)
    {
        string path = string.Join('.', section);
        return ALL.Where(shortcut => shortcut.Section == path);
    }
}
