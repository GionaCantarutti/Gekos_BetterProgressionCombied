using System.Reflection;
using System.Reflection.Metadata;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Services.Server;

namespace GekosBetterProgression.Events;

/// <summary>
/// Finds mods that decide on the weather season themselves. It goes by what their code uses, so it also works for mods that nobody here has heard of
/// </summary>
public static class SeasonMods
{
    private static readonly HashSet<string> CHANGES = ["set_" + nameof(WeatherConfig.OverrideSeason), "set_" + nameof(WeatherConfig.SeasonDates), "get_" + nameof(WeatherConfig.SeasonDates)];

    public static List<SptMod> Find(IEnumerable<SptMod> mods)
    {
        var self = Assembly.GetExecutingAssembly();
        return mods.Where(mod => mod.Assemblies.Any(assembly => assembly != self && ChangesSeason(assembly))).ToList();
    }

    private static unsafe bool ChangesSeason(Assembly assembly)
    {
        if (!assembly.TryGetRawMetadata(out byte* start, out int length)) return false;
        var code = new MetadataReader(start, length);

        foreach (var handle in code.MemberReferences)
        {
            if (CHANGES.Contains(code.GetString(code.GetMemberReference(handle).Name))) return true;
        }

        //Patches name the method they replace in a text
        for (var text = System.Reflection.Metadata.Ecma335.MetadataTokens.UserStringHandle(1); !text.IsNil; text = System.Reflection.Metadata.Ecma335.MetadataReaderExtensions.GetNextHandle(code, text))
        {
            if (code.GetUserString(text) == nameof(SeasonalEventService.GetActiveWeatherSeason)) return true;
        }
        return false;
    }
}
