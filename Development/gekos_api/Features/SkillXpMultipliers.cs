using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;

namespace gekos_api.Features
{
    static class SkillXpMultipliers
    {
        private static SkillsConfig config;

        public static void Enable()
        {
            config = ConfigHandler.GetSkillsConfig();
            XpGainHook.Gained += Multiply;
            Hooks.Enable(new XpGainHook());
        }

        private static void Multiply(ESkillId skill, ref float xp)
        {
            if (!config.SkillMultipliers.TryGetValue(skill.ToString(), out float multiplier)) multiplier = 1;

            xp *= multiplier * config.GlobalMultiplier;
        }
    }
}
