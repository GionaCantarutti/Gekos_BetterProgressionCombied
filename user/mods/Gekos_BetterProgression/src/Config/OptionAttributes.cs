namespace GekosBetterProgression;

public enum IdKind
{
    None, Item, ItemCategory, ItemOrCategory, Container, SecureContainer, Weapon, Offer, Trader,
    Caliber, WeaponClass, FireMode, Skill, SkillBuff, MagazineStat, Modifier, Mod, Quest, Boss
}

/// <summary>
/// What the text in an option refers to. In dictionaries that's the keys, "Values" is for dictionaries that also have IDs on the other side.
/// The settings page uses it to suggest and check them
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class IdsAttribute(IdKind kind) : Attribute
{
    public IdKind Kind { get; } = kind;
    public IdKind Values { get; set; } = IdKind.None;
}

/// <summary>Pairs of numbers that are the width and height of a container instead of a range</summary>
[AttributeUsage(AttributeTargets.Property)]
public class GridSizeAttribute : Attribute;

/// <summary>Kinds of items that new characters start with, which get checkboxes</summary>
[AttributeUsage(AttributeTargets.Property)]
public class StartingItemsAttribute : Attribute;

/// <summary>A list where every position has a meaning, so nothing can be added or removed</summary>
[AttributeUsage(AttributeTargets.Property)]
public class FixedListAttribute(string entryName) : Attribute
{
    public string EntryName { get; } = entryName;
}

/// <summary>A section that is a feature of its own. It's shown on its own before everything around it, which gets the given title</summary>
[AttributeUsage(AttributeTargets.Property)]
public class FeaturedAttribute(string titleOfTheRest) : Attribute
{
    public string TitleOfTheRest { get; } = titleOfTheRest;
}
