using System.Text.RegularExpressions;

namespace GekosBetterProgression.Web;

/// <summary>
/// A bonus that comes from a skill. Its skill can depend on whether Athletics is enabled, and it's null if no skill of the game uses the bonus.
/// The ones that are on/off can't be multiplied
/// </summary>
public record SkillBuff(string Id, string Description, bool IsOnOff, string? Skill, string? SkillWithoutAthletics)
{
    public string? SkillWhen(bool athletics) => athletics ? Skill : SkillWithoutAthletics;

    public bool Matches(string text, bool athletics)
    {
        return Id.Contains(text, StringComparison.OrdinalIgnoreCase)
            || Description.Contains(text, StringComparison.OrdinalIgnoreCase)
            || (SkillWhen(athletics) ?? SkillBuffs.UNUSED).Contains(text, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// The server knows nothing about these, but the comments of config.json5 have the complete list, grouped by skill:
/// <code>
/// //[Strength]
/// //StrengthBuffElite: What it does (on/off)
/// //[Athletics, or Strength if Athletics is off]
/// </code>
/// </summary>
public static partial class SkillBuffs
{
    public const string UNUSED = "unused";
    private const string ON_OFF = " (on/off)";

    //These can also be set for just one of the weapon skills, by writing its name first
    private static readonly string[] WEAPON_BONUSES = ["WeaponReloadBuff", "WeaponSwapBuff", "WeaponRecoilBuff", "WeaponErgonomicsBuff"];

    //By ID, with the names that the config's comments use as well
    private static readonly Dictionary<string, string> WEAPON_SKILLS = new()
    {
        ["Pistol"] = "Pistols", ["Revolver"] = "Revolvers", ["SMG"] = "Submachine guns", ["Assault"] = "Assault rifles", ["Shotgun"] = "Shotguns", ["Sniper"] = "Bolt-action rifles",
        ["LMG"] = "Light machine guns", ["HMG"] = "Heavy machine guns", ["DMR"] = "Marksman rifles", ["Launcher"] = "Grenade launchers", ["AttachedLauncher"] = "Underbarrel grenade launchers"
    };

    private static readonly Lazy<Dictionary<string, SkillBuff>> all = new(() => WithWeaponSkills(Read(ConfigLoader.DefaultsText).ToList()).ToDictionary(buff => buff.Id));

    public static IEnumerable<SkillBuff> All => all.Value.Values;
    public static SkillBuff? Find(string id) => all.Value.GetValueOrDefault(id);

    private static IEnumerable<SkillBuff> WithWeaponSkills(List<SkillBuff> buffs)
    {
        return buffs.Concat(WEAPON_SKILLS.SelectMany(skill => WEAPON_BONUSES.Select(bonus => buffs.First(buff => buff.Id == bonus) with
        {
            Id = $"{skill.Key}.{bonus}",
            Skill = skill.Value,
            SkillWithoutAthletics = skill.Value
        })));
    }

    private static IEnumerable<SkillBuff> Read(string config)
    {
        int start = config.IndexOf($"\"{nameof(GekoConfig.SkillChanges.CustomMultipliers.skillBuffMultipliers)}\"");
        string? skill = null, withoutAthletics = null;

        foreach (string line in config[start..config.IndexOf('}', start)].Split('\n'))
        {
            if (Group().Match(line) is { Success: true } group)
            {
                skill = SkillIn(group.Groups[1].Value);
                withoutAthletics = group.Groups[2].Success ? SkillIn(group.Groups[2].Value) : skill;
            }
            else if (Buff().Match(line) is { Success: true } buff)
            {
                string description = buff.Groups[2].Value;
                bool isOnOff = description.EndsWith(ON_OFF);
                yield return new SkillBuff(buff.Groups[1].Value, isOnOff ? description[..^ON_OFF.Length] : description, isOnOff, skill, withoutAthletics);
            }
        }
    }

    private static string? SkillIn(string name) => name == UNUSED ? null : name;

    [GeneratedRegex(@"^\s*//\[(.+?)(?:, or (.+) if Athletics is off)?\]\s*$")]
    private static partial Regex Group();

    [GeneratedRegex(@"^\s*//([A-Z][A-Za-z0-9]+): (.*?)\s*$")]
    private static partial Regex Buff();
}
