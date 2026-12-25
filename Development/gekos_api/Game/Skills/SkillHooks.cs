using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game.Skills
{
    //Lets features change the bonuses of a skill. UpdateRules is the only place where the game calculates them.
    //It sets them from scratch every time, so changing them right after never stacks
    class BonusesHook : ModulePatch
    {
        public static event Action<Skill> Calculated;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules));
        }

        [PatchPostfix]
        private static void Postfix(Skill __instance)
        {
            try
            {
                Calculated?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the bonuses of a skill", e);
            }
        }
    }

    delegate void XpHandler(ESkillId skill, ref float xp);

    //Lets features change how much XP a skill is about to get
    class XpGainHook : ModulePatch
    {
        public static event XpHandler Gained;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Skill), nameof(Skill.UseEffectiveness));
        }

        [PatchPostfix]
        private static void Postfix(Skill __instance, ref float __result)
        {
            Gained?.Invoke(__instance.Id, ref __result);
        }
    }
}
