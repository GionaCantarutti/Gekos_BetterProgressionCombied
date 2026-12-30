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

    //Lets features make a skill stop levelling up whenever another one does. Seasonal modifiers can do that to a character
    class SkillBlockedHook : ModulePatch
    {
        public static ESkillId Skill;
        public static ESkillId SameAs;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PerkManager), nameof(PerkManager.IsSkillProgressionBlocked), new[] { typeof(ESkillId), typeof(int) });
        }

        [PatchPrefix]
        private static void Prefix(ref ESkillId skillId)
        {
            if (skillId == Skill) skillId = SameAs;
        }
    }

    //While a bot is being created the game checks all of its magazines, which gives it Mag Drills XP, and only afterwards marks it as a bot.
    //If that XP is enough to level up, which takes very high XP multipliers, the player gets notified as if it was their own skill.
    //All that the original method does is show that notification
    class BotLevelUpNotificationHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(LocalPlayer), nameof(LocalPlayer.OnSkillLevelChanged));
        }

        [PatchPrefix]
        private static bool Prefix(LocalPlayer __instance) => __instance.IsYourPlayer;
    }
}
