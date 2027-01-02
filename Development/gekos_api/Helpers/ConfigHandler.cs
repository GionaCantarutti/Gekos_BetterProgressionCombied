using gekos_api.Logic;
using SPTushonka.Common.Http;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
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

        //How many points the player put into each skill, the server needs them for the bonuses that it works out by itself
        public static void SendAllocatedPoints(Dictionary<string, float> points)
        {
            RequestHandler.PostJson("/gekos-better-progression/skillpoints/allocated", JsonSerializer.Serialize(new { points }));
        }

        //These depend on the character
        public static ModifiersInfo GetModifiers() => Get<ModifiersInfo>("/gekos-better-progression/modifiers");

        public static EventsInfo GetEvents() => Get<EventsInfo>("/gekos-better-progression/events");

        //action is either buy or undo
        public static JsonObject ChangeModifier(string action, string id, int price, int availablePoints)
        {
            var request = new JsonObject { ["id"] = id, ["price"] = price, ["availablePoints"] = availablePoints };
            return JsonNode.Parse(RequestHandler.PostJson("/gekos-better-progression/modifiers/" + action, request.ToJsonString())).AsObject();
        }

        //season is empty for the usual one
        public static void PickTheme(List<string> events, string season)
        {
            RequestHandler.PostJson("/gekos-better-progression/events/new-character", JsonSerializer.Serialize(new { events, season }));
        }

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

        public bool showEliteEffects { get; set; }
        public ImprovementsConfig improvements { get; set; } = new ImprovementsConfig();
        public SkillsExtendedConfig skillsExtended { get; set; } = new SkillsExtendedConfig();
        public ClassicMovementConfig classicMovement { get; set; } = new ClassicMovementConfig();
    }

    //What each of these does is explained in the config.json5 of the server. Everything that's per level is in percent
    public class ImprovementsConfig
    {
        public bool enable { get; set; }
        public SearchConfig searchAndAttention { get; set; } = new SearchConfig();
        public PerceptionConfig perception { get; set; } = new PerceptionConfig();
        public VitalityConfig vitality { get; set; } = new VitalityConfig();
        public SurgeryConfig surgery { get; set; } = new SurgeryConfig();
        public ThrowablesConfig throwables { get; set; } = new ThrowablesConfig();
        public TroubleshootingConfig troubleshootingSkill { get; set; } = new TroubleshootingConfig();
    }

    public class SearchConfig
    {
        public bool separateRoles { get; set; }
        public float instantItemChancePerLevel { get; set; }
        public bool searchAffectsContainers { get; set; }
    }

    public class PerceptionConfig
    {
        public bool enable { get; set; }
        public float hearingRangePerLevel { get; set; }
        public float quieterOwnStepsPerLevel { get; set; }
    }

    public class VitalityConfig
    {
        public bool enable { get; set; }
        public float healingMultiplier { get; set; }
        public bool useHideoutBonuses { get; set; }
        public bool focusOnHurtParts { get; set; }
    }

    public class SurgeryConfig
    {
        public bool enable { get; set; }
        public float limbHealthPercent { get; set; }
        public bool canMove { get; set; }
    }

    public class ThrowablesConfig
    {
        public bool enable { get; set; }
        public float throwSpeedPerLevel { get; set; }
        public bool throwStrengthWorks { get; set; }
        public bool quickThrow { get; set; }
        public float quickThrowMaxSeconds { get; set; }
    }

    public class TroubleshootingConfig
    {
        public bool enable { get; set; }
        public float fewerMalfunctionsPerLevel { get; set; }
        public bool elitePrevention { get; set; }
        public float minutesBetweenPreventions { get; set; }
        public float secondsWithoutMalfunctions { get; set; }
        public bool noHeatMeanwhile { get; set; }
        public bool showNotification { get; set; }
    }

    //The server sends these as numbers, the order has to be the same as there
    public enum SprintSpeedRule { skillsExtended, thisMod, both }
    public enum InertiaChoice { automatic, always, never }

    public class SkillsExtendedConfig
    {
        public SprintSpeedRule whoseSprintSpeed { get; set; }
    }

    public class ClassicMovementConfig
    {
        public InertiaChoice athleticsChangesInertia { get; set; }
    }

    public class PointsConfig
    {
        public bool enable { get; set; }
        public float skillPointsPerLevel { get; set; }
        public bool automaticallyRefundOverflows { get; set; }
        public bool enableDeallocation { get; set; }
        public bool limitToPlayerLevel { get; set; }
        public float playerLevelSkillCapMultiplier { get; set; } = 1;
        public bool showPointsOnTab { get; set; }
    }

    public class ModifiersInfo
    {
        public bool enable { get; set; }
        public bool buying { get; set; }
        public bool undoing { get; set; }
        public int spentPoints { get; set; }
        //From coins and achievements
        public int extraPoints { get; set; }
        //What using each kind of skill coin gives
        public Dictionary<string, int> coins { get; set; } = new Dictionary<string, int>();
        public PointRules points { get; set; } = new PointRules();
        //Skills that points can't be put into, and the highest level they can bring the others to
        public List<string> blockedSkills { get; set; } = new List<string>();
        public Dictionary<string, int> cappedSkills { get; set; } = new Dictionary<string, int>();
        public List<ModifierOffer> offers { get; set; } = new List<ModifierOffer>();
        public Dictionary<string, int> bought { get; set; } = new Dictionary<string, int>();
        public List<string> notLater { get; set; } = new List<string>();
        public List<string> notPickable { get; set; } = new List<string>();
        public int freePoints { get; set; }
        //For each modifier that's in several seasons its versions, starting with the one that counts. Empty if players choose
        public List<List<string>> versionOrder { get; set; } = new List<List<string>>();
    }

    public class ModifierOffer
    {
        public string id { get; set; } = "";
        public int price { get; set; }
        public bool canUndo { get; set; }
    }

    public class EventsInfo
    {
        public bool enable { get; set; }
        public int maxEvents { get; set; }
        public List<SeasonalEvent> events { get; set; } = new List<SeasonalEvent>();

        //What the character had before a prestige, empty for new characters
        public List<string> beforePrestige { get; set; } = new List<string>();

        //Empty if they can't be picked
        public List<WeatherSeason> seasons { get; set; } = new List<WeatherSeason>();
        public string seasonBeforePrestige { get; set; } = "";
    }

    public class WeatherSeason
    {
        public string id { get; set; } = "";
        public string name { get; set; } = "";
    }

    public class SeasonalEvent
    {
        public string id { get; set; } = "";
        public string name { get; set; } = "";
        public string description { get; set; } = "";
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
