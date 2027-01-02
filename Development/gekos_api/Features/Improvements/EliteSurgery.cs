using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;

namespace gekos_api.Features.Improvements
{
    static class EliteSurgery
    {
        public static void Enable(SurgeryConfig config)
        {
            float share = Math.Clamp(config.limbHealthPercent / 100f, 0f, 1f);
            LimbRestoredHook.Restored += (player, part) =>
            {
                if (!IsElite(player)) return;
                Limb limb = player.Limb(part);
                player.AddHealth(part, limb.Maximum * share - limb.Health);
            };
            Hooks.Enable(new LimbRestoredHook());

            if (config.canMove)
            {
                SurgeryMovementHook.CanMove = IsElite;
                Hooks.Enable(new SurgeryMovementHook());
            }

            SkillImprovements.Add(skills => skills.Surgery, EBuffId.SurgeryReducePenalty, SkillImprovements.HEALTHY_LIMBS, _ => AddedSkills.NewEliteBonus(SkillImprovements.HEALTHY_LIMBS));
        }

        private static bool IsElite(Player player) => player.IsYourPlayer && player.Skills.Surgery.HasEliteBonus(SkillImprovements.HEALTHY_LIMBS);
    }
}
