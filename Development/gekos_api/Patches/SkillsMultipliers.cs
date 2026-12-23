using EFT;
using gekos_api.Helpers;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System.Reflection;

namespace gekos_api.Patches
{
    internal class SkillsMultipliers : ModulePatch
    {
        private static readonly SkillsConfig config = ConfigHandler.GetSkillsConfig();

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Skill), nameof(Skill.UseEffectiveness));
        }

        [PatchPostfix]
        private static void Postfix(Skill __instance, ref float __result)
        {
            if (!config.SkillMultipliers.TryGetValue(__instance.Id.ToString(), out float multiplier)) multiplier = 1;

            __result *= multiplier * config.GlobalMultiplier;
        }
    }
}
