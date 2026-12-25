using EFT;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;
using System.Collections.Generic;

namespace gekos_api.Features
{
    static class SkillBonusMultipliers
    {
        public static void Enable()
        {
            Dictionary<EBuffId, float> multipliers = Parse(ConfigHandler.GetSkillsConfig().BuffMultis);
            if (multipliers.Count > 0) BonusesHook.Calculated += skill => skill.MultiplyBonuses(multipliers);
        }

        private static Dictionary<EBuffId, float> Parse(Dictionary<string, float> config)
        {
            var parsed = new Dictionary<EBuffId, float>();
            foreach (KeyValuePair<string, float> entry in config)
            {
                if (Enum.TryParse(entry.Key, out EBuffId id)) parsed[id] = entry.Value;
                else Plugin.LogSource.LogWarning($"There's no skill buff called {entry.Key}, its multiplier will be ignored");
            }
            return parsed;
        }
    }
}
