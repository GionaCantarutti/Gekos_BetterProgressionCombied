using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;

namespace gekos_api.Features.Improvements
{
    static class Perception
    {
        public static void Enable(PerceptionConfig config)
        {
            //The game knows this bonus, but no skill gives it anymore
            if (config.hearingRangePerLevel > 0)
            {
                Hearing.Range = () => 1f + (Characters.InCurrentRaid()?.Skills.PerceptionHearing.Value ?? 0f);
                Hooks.Enable(new StepRangeHook(), new StepCheckHook());
                SkillImprovements.Add(skills => skills.Perception, EBuffId.PerceptionLootDot, SkillImprovements.HEARING,
                    skills => skills.PerceptionHearing.PerLevel(SkillImprovements.Percent(config.hearingRangePerLevel)));
            }

            if (config.quieterOwnStepsPerLevel <= 0) return;
            OwnStepsHook.Volume = player => Math.Max(0f, 1f - player.Skills.Perception.BonusValue(SkillImprovements.QUIETER_STEPS));
            Hooks.Enable(new OwnStepsHook());
            SkillImprovements.Add(skills => skills.Perception, EBuffId.CovertMovementSoundVolume, SkillImprovements.QUIETER_STEPS,
                _ => AddedSkills.NewBonus(SkillImprovements.QUIETER_STEPS, SkillImprovements.Percent(config.quieterOwnStepsPerLevel)));
        }
    }
}
