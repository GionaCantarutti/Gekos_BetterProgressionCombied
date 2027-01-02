using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;
using System.Collections.Generic;

namespace gekos_api.Features.Improvements
{
    //Gives more to do to skills that barely do anything. The new bonuses have to take over IDs that the game knows but doesn't use.
    //What they say in the tooltips comes from SkillTexts.cs on the server, which has to use the same ones
    static class SkillImprovements
    {
        public const EBuffId HEARING = EBuffId.PerceptionHearing;
        public const EBuffId QUIETER_STEPS = EBuffId.AimMasterWiggle;
        public const EBuffId INSTANT_ITEMS = EBuffId.CharismaBuff2;
        public const EBuffId THROW_SPEED = EBuffId.ThrowingSpeedBuff;
        public const EBuffId QUICK_THROW = EBuffId.RecoilControlImprove;
        public const EBuffId HEALTHY_LIMBS = EBuffId.RecoilControlElite;
        public const EBuffId FEWER_MALFUNCTIONS = EBuffId.AimMasterSpeed;
        public const EBuffId MALFUNCTION_PREVENTION = EBuffId.AimMasterElite;

        private static readonly List<Action<SkillManager>> additions = new List<Action<SkillManager>>();
        private static readonly List<(EBuffId from, EBuffId to)> icons = new List<(EBuffId from, EBuffId to)>();

        public static void Enable(ImprovementsConfig config)
        {
            PlayerSkills.Enable();
            Hooks.Enable(new SkillsCreatedHook(), new BonusesHook());
            SkillsCreatedHook.Created += skills =>
            {
                foreach (Action<SkillManager> add in additions) add(skills);
            };
            PmcSkills.Loading += _ => AddIcons();

            //Each of them works without the others
            Plugin.Try("Search and Attention", () => SearchAndAttention.Enable(config.searchAndAttention));
            if (config.perception.enable) Plugin.Try("Perception", () => Perception.Enable(config.perception));
            if (config.vitality.enable) Plugin.Try("elite Vitality", () => EliteVitality.Enable(config.vitality));
            if (config.surgery.enable) Plugin.Try("elite Surgery", () => EliteSurgery.Enable(config.surgery));
            if (config.throwables.enable) Plugin.Try("Throwables", () => Throwables.Enable(config.throwables));
            if (config.troubleshootingSkill.enable) Plugin.Try("Troubleshooting", () => Troubleshooting.Enable(config.troubleshootingSkill));
        }

        //The icon is borrowed from another bonus
        public static void Add(Func<SkillManager, Skill> skill, EBuffId icon, EBuffId bonus, Func<SkillManager, SkillManager.Buff> create)
        {
            additions.Add(skills => skill(skills)?.AddBonus(create(skills)));
            icons.Add((icon, bonus));
        }

        public static float Percent(float perLevel) => perLevel / 100f;

        private static void AddIcons()
        {
            foreach ((EBuffId from, EBuffId to) in icons)
            {
                try
                {
                    AddedSkills.CopyIcon(from, to);
                }
                catch (Exception e)
                {
                    Hooks.Failed($"add the icon of {to}", e);
                }
            }
        }
    }
}
