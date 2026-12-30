namespace GekosBetterProgression.Web;

/// <summary>What's being edited: an option with its name and tooltip, or one of the other texts of the page</summary>
public record TextTarget(string[]? Option, string? Id);

/// <summary>
/// The part of the dev mode that changes what's written on the page. While it's on there's a pencil next to everything that can be changed
/// </summary>
public class TextEditing(Action changed)
{
    public bool IsOn { get; private set; }
    public TextTarget? Target { get; private set; }

    public void Turn(bool on)
    {
        IsOn = on;
        Target = null;
        changed();
    }

    public void Edit(TextTarget? target)
    {
        Target = target;
        changed();
    }
}
