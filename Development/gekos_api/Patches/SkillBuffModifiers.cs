using EFT;
using gekos_api.Helpers;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace gekos_api.Patches
{
    //UpdateRules is the only place where the game calculates the value of buffs. It sets them from scratch
    //every time, so multiplying them right after never stacks
    internal class SkillBuffModifiers : ModulePatch
    {
        private static readonly Dictionary<EBuffId, float> multipliers = Parse(ConfigHandler.GetSkillsConfig().BuffMultis);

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

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules));
        }

        [PatchPostfix]
        private static void Postfix(Skill __instance)
        {
            try
            {
                if (multipliers.Count == 0 || __instance.Buffs == null) return;

                bool elite = __instance.SummaryLevel > 50;

                foreach (SkillManager.Buff buff in __instance.Buffs)
                {
                    if (buff == null || !multipliers.TryGetValue(buff.Id, out float multiplier)) continue;
                    if (!(buff is SkillManager.FloatBuff floatBuff)) continue;

                    //Buffs that weren't just recalculated still have the multiplier applied from before
                    bool recalculated = floatBuff.BaseRuleFunc != null || (elite && floatBuff.EliteRuleFunc != null);
                    if (recalculated) floatBuff.Value *= multiplier;
                }
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Something went wrong when trying to apply skill buff multipliers! {e}");
            }
        }
    }
}
