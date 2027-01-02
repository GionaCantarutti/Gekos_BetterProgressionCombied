using SPTarkov.Server.Core.Models.Eft.Profile;

namespace GekosBetterProgression;

/// <summary>What the mod writes down in the profiles themselves. The server saves and loads it together with them</summary>
public static class ProfileNotes
{
    /// <summary>Null if nothing was written down. Right after loading it's how the JSON library read it, not what was given to it</summary>
    public static object? ReadNote(this SptProfile profile, string name) => profile.SptData?.ExtensionData?.GetValueOrDefault(name);

    public static void WriteNote(this SptProfile profile, string name, object note) => (profile.SptData!.ExtensionData ??= [])[name] = note;
}
