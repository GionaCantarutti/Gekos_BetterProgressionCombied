using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game.Skills
{
    //The game hides the effects of the elite level in the tooltip of a skill until it's reached. This shows them greyed out
    class EliteEffectsHook : ModulePatch
    {
        private const float GREYED_OUT = .45f;

        //What a bonus gets multiplied by
        public static Func<Skill, EBuffId, float> Multiplier = (_, _) => 1f;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BuffThumb), nameof(BuffThumb.UpdateVisibility));
        }

        [PatchPostfix]
        private static void Postfix(BuffThumb __instance)
        {
            if (__instance is not BuffPanel panel) return;
            try
            {
                SkillManager.Buff buff = panel.Buff;
                Skill skill = panel.Skill;
                bool early = buff.BuffType == SkillManager.EBuffType.Elite && !skill.IsEliteLevel && !buff.HidenForPlayers;

                panel._description.alpha = early ? GREYED_OUT : 1f;
                if (!early) return;
                panel._description.text = "At elite level: " + DescriptionAtElite(skill, buff);
                panel.gameObject.SetActive(true);
            }
            catch (Exception e)
            {
                Hooks.Failed("show the effect of an elite level", e);
            }
        }

        private static string DescriptionAtElite(Skill skill, SkillManager.Buff buff)
        {
            //Its value is still the one of the current level
            if (buff is not SkillManager.FloatBuff number || number.EliteRuleFunc == null) return BuffIcon.GetBuffDescription(buff);

            float value = number.Value;
            try
            {
                number.EliteRuleFunc.Invoke();
                number.Value *= Multiplier(skill, buff.Id);
                return BuffIcon.GetBuffDescription(buff);
            }
            finally
            {
                number.Value = value;
            }
        }
    }
}
