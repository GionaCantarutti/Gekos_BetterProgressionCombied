namespace GekosBetterProgression.Web;

/// <summary>
/// Handed down to everything on the page that shows or edits options
/// </summary>
public class EditorState(SettingsDraft draft, SettingsService settings, Action changed)
{
    public SettingsDraft Draft { get; } = draft;

    /// <summary>Has to be called after every change to the draft, to redraw the page</summary>
    public void Changed() => changed();

    private GekoConfig? config;
    private int configVersion = -1;

    /// <summary>What the mod would end up with. Null if a value isn't valid</summary>
    public GekoConfig? Config
    {
        get
        {
            if (configVersion == Draft.Version) return config;
            configVersion = Draft.Version;
            try
            {
                config = Draft.Build();
            }
            catch (Exception)
            {
                config = null;
            }
            return config;
        }
    }

    /// <summary>Vibe-coded options don't show up at all while they are turned off</summary>
    public bool IsHidden(IEnumerable<string> path) => Draft.IsOn(nameof(GekoConfig.disableVibeCodedFeatures)) && settings.IsVibeCoded(path);

    /// <summary>If Athletics will be in the game with the settings on the page, saved or not. Everything that turns it off counts</summary>
    public bool HasAthletics => !Draft.IsOn(nameof(GekoConfig.disableVibeCodedFeatures))
        && Draft.IsOn(nameof(GekoConfig.skillChanges), nameof(GekoConfig.SkillChanges.enable))
        && Draft.IsOn(nameof(GekoConfig.skillChanges), nameof(GekoConfig.SkillChanges.athletics), nameof(GekoConfig.SkillChanges.athletics.enable));
}
