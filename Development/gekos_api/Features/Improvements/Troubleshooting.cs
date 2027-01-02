using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;
using System.Globalization;
using UnityEngine;

namespace gekos_api.Features.Improvements
{
    //About malfunctions of any kind, so it works the same with the ones of Geko's Better Malfunctions
    static class Troubleshooting
    {
        private static TroubleshootingConfig config;
        private static float lastPrevention = float.NegativeInfinity;

        public static void Enable(TroubleshootingConfig troubleshooting)
        {
            config = troubleshooting;

            if (config.fewerMalfunctionsPerLevel > 0)
            {
                MalfunctionChanceHook.Multiplier = player => Math.Clamp(1f - player.Skills.TroubleShooting.BonusValue(SkillImprovements.FEWER_MALFUNCTIONS), 0f, 1f);
                Hooks.Enable(new MalfunctionChanceHook());
                SkillImprovements.Add(skills => skills.TroubleShooting, EBuffId.TroubleFixing, SkillImprovements.FEWER_MALFUNCTIONS,
                    _ => AddedSkills.NewBonus(SkillImprovements.FEWER_MALFUNCTIONS, SkillImprovements.Percent(config.fewerMalfunctionsPerLevel)));
            }

            if (!config.elitePrevention) return;
            MalfunctionHook.Prevent = Prevent;
            Hooks.Enable(new MalfunctionHook());
            if (config.noHeatMeanwhile)
            {
                WeaponHeatHook.StaysCool = () => IsImmune;
                Hooks.Enable(new WeaponHeatHook());
            }
            SkillImprovements.Add(skills => skills.TroubleShooting, EBuffId.TroubleFixingDurElite, SkillImprovements.MALFUNCTION_PREVENTION,
                _ => AddedSkills.NewEliteBonus(SkillImprovements.MALFUNCTION_PREVENTION));
        }

        private static bool IsImmune => Time.realtimeSinceStartup - lastPrevention < config.secondsWithoutMalfunctions;

        private static bool Prevent(Player player)
        {
            if (!player.Skills.TroubleShooting.HasEliteBonus(SkillImprovements.MALFUNCTION_PREVENTION)) return false;
            if (IsImmune) return true;
            if (Time.realtimeSinceStartup - lastPrevention < config.minutesBetweenPreventions * 60f) return false;

            lastPrevention = Time.realtimeSinceStartup;
            if (config.showNotification)
            {
                string seconds = config.secondsWithoutMalfunctions.ToString("0.#", CultureInfo.InvariantCulture);
                Notifications.Show($"Malfunction prevented, there can't be any others for {seconds} seconds");
            }
            return true;
        }
    }
}
