namespace GekosBetterProgression.Web;

/// <summary>
/// Handed down to everything on the page that shows or edits options
/// </summary>
public class EditorState(SettingsDraft draft, SettingsService settings, Action changed)
{
    public SettingsDraft Draft { get; } = draft;

    /// <summary>Has to be called after every change to the draft, to redraw the page</summary>
    public void Changed() => changed();

    /// <summary>Vibe-coded options don't show up at all while they are turned off</summary>
    public bool IsHidden(IEnumerable<string> path) => Draft.IsOn(nameof(GekoConfig.disableVibeCodedFeatures)) && settings.IsVibeCoded(path);
}
