using SPTushonka.Common.Http;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace gekos_api.Helpers
{
    static class ConfigHandler
    {
        private static readonly JsonSerializerOptions options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private static readonly Lazy<SkillsConfig> skills = new Lazy<SkillsConfig>(() => Get<SkillsConfig>("/server-config-router/skillsconfig"));
        private static readonly Lazy<PointsConfig> points = new Lazy<PointsConfig>(() => Get<PointsConfig>("/server-config-router/skillpoints"));

        private static readonly Lazy<MiscConfig> misc = new Lazy<MiscConfig>(() => Get<MiscConfig>("/server-config-router/misc"));

        private static readonly Lazy<AthleticsConfig> athletics = new Lazy<AthleticsConfig>(() => Get<AthleticsConfig>("/server-config-router/athletics"));

        //Not remembered, the port can be different after restarting the server
        public static SettingsPageConfig GetSettingsPage() => Get<SettingsPageConfig>("/server-config-router/settingspage");

        public static MiscConfig GetMiscConfig() => misc.Value;

        public static SkillsConfig GetSkillsConfig() => skills.Value;

        public static PointsConfig GetPointsConfig() => points.Value;

        public static AthleticsConfig GetAthleticsConfig() => athletics.Value;

        private static T Get<T>(string route)
        {
            return JsonSerializer.Deserialize<T>(RequestHandler.GetJson(route), options)
                ?? throw new Exception($"The server sent an empty config for {route}");
        }
    }

    public class SkillsConfig
    {
        public bool enable { get; set; }

        [JsonPropertyName("globalXPMultiplier")]
        public float GlobalMultiplier { get; set; } = 1;

        [JsonPropertyName("skillXPMultipliers")]
        public Dictionary<string, float> SkillMultipliers { get; set; } = new Dictionary<string, float>();

        [JsonPropertyName("skillBuffMultipliers")]
        public Dictionary<string, float> BuffMultis { get; set; } = new Dictionary<string, float>();
    }

    public class PointsConfig
    {
        public bool enable { get; set; }
        public float skillPointsPerLevel { get; set; }
        public bool automaticallyRefundOverflows { get; set; }
        public bool enableDeallocation { get; set; }
        public bool limitToPlayerLevel { get; set; }
        public float playerLevelSkillCapMultiplier { get; set; } = 1;
    }

    public class AthleticsConfig
    {
        public bool enable { get; set; }
        public float inertiaReductionPerLevel { get; set; }
        public bool eliteRemovesInertia { get; set; }
        public bool affectsPlayerScav { get; set; }
        public AthleticsXpConfig xp { get; set; } = new AthleticsXpConfig();
    }

    public class AthleticsXpConfig
    {
        public float perMeterFromSpawn { get; set; }
        public float perMeterInCombat { get; set; }
        public float perVault { get; set; }
        public float combatSecondsAfterScavShots { get; set; }
        public float combatSecondsAfterPmcShots { get; set; }
        public bool logAfterRaid { get; set; }
    }

    public class SettingsPageConfig
    {
        public string path { get; set; } = "";
        public int localPort { get; set; }
    }

    public class MiscConfig
    {
        public bool disableScavRaids { get; set; }
        public DogtagsConfig refDogtags { get; set; } = new DogtagsConfig();
    }

    public class DogtagsConfig
    {
        public string traderId { get; set; } = "";
        public double priceMultiplier { get; set; } = 1;
        public HashSet<string> dogtags { get; set; } = new HashSet<string>();
    }
}
