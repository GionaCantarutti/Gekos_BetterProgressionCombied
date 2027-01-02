using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;
using System.Collections.Generic;

namespace gekos_api.Features
{
    static class SkillBonusMultipliers
    {
        public const string SKILLS_EXTENDED = "com.cj.skillsextended";

        //The game multiplies something by 1 minus these, past 100% it would do the opposite of what it says
        private static readonly HashSet<EBuffId> reductions = new HashSet<EBuffId>
        {
            EBuffId.EnduranceBuffJumpCostRed, EBuffId.StrengthBuffAim, EBuffId.HealthEnergy, EBuffId.HealthHydration, EBuffId.StressPainChance,
            EBuffId.CharismaDailyQuestsRerollDiscount, EBuffId.CharismaHealingDiscount, EBuffId.CharismaExfiltrationDiscount, EBuffId.CharismaScavCaseDiscount,
            EBuffId.CharismaFenceRepPenaltyReduction, EBuffId.ImmunityMiscEffects, EBuffId.ImmunityPoisonBuff, EBuffId.MetabolismMiscDebuffTime, EBuffId.MetabolismPoisonTime,
            EBuffId.ThrowingEnergyExpenses, EBuffId.DrawSound, EBuffId.CovertMovementSoundVolume, EBuffId.CovertMovementLoud, EBuffId.CovertMovementEquipment,
            EBuffId.SurgeryReducePenalty, EBuffId.WeaponRecoilBuff, EBuffId.WeaponDurabilityLossOnShotReduce, EBuffId.WearAmountRepairGunsReducePerLevel,
            EBuffId.LightVestMoveSpeedPenaltyReduction, EBuffId.LightVestMeleeWeaponDamageReduction, EBuffId.LightVestRepairDegradationReduction,
            EBuffId.LightVestBleedingProtection, EBuffId.LightVestDeteriorationChanceOnRepairReduce, EBuffId.HeavyVestMoveSpeedPenaltyReduction,
            EBuffId.HeavyVestBluntThroughputDamageReduction, EBuffId.HeavyVestRepairDegradationReduction, EBuffId.HeavyVestDeteriorationChanceOnRepairReduce
        };

        //Every weapon skill has all of these. Bots also have them, and they would get better too
        private static readonly HashSet<EBuffId> weaponBonuses = new HashSet<EBuffId>
        {
            EBuffId.WeaponReloadBuff, EBuffId.WeaponSwapBuff, EBuffId.WeaponRecoilBuff, EBuffId.WeaponErgonomicsBuff,
            EBuffId.WeaponDoubleMastering, EBuffId.WeaponDoubleActionRecoilReduceBuff
        };

        private static readonly Dictionary<EBuffId, float> everywhere = new Dictionary<EBuffId, float>();
        //These win over the ones above
        private static readonly Dictionary<(ESkillId, EBuffId), float> ofOneSkill = new Dictionary<(ESkillId, EBuffId), float>();

        public static void Enable()
        {
            Parse(ConfigHandler.GetSkillsConfig().BuffMultis);
            if (everywhere.Count == 0 && ofOneSkill.Count == 0) return;

            PlayerSkills.Enable();
            BonusesHook.Calculated += skill => skill.ChangeBonuses(Multiply);
        }

        public static float Of(Skill skill, EBuffId bonus)
        {
            if (!ofOneSkill.TryGetValue((skill.Id, bonus), out float multiplier) && !everywhere.TryGetValue(bonus, out multiplier)) return 1f;
            return weaponBonuses.Contains(bonus) && !PlayerSkills.Owns(skill) ? 1f : multiplier;
        }

        private static float Multiply(Skill skill, EBuffId bonus, float value)
        {
            value *= Of(skill, bonus);
            if (bonus == EBuffId.CharismaHealingDiscount) return Math.Min(value, 1f - skill.LoyaltyHealingDiscount());
            return reductions.Contains(bonus) ? Math.Min(value, 1f) : value;
        }

        //The game only shows this bonus, the actual speed comes straight from the level. This makes the two agree
        public static void EnableSpeed()
        {
            SkillsConfig config = ConfigHandler.GetSkillsConfig();
            float multiplier = everywhere.TryGetValue(EBuffId.StrengthBuffSprintSpeedInc, out float value) ? value : 1f;

            //Skills Extended does make the speed follow the bonus, which already has the multiplier
            bool skillsExtended = Plugin.IsInstalled(SKILLS_EXTENDED);
            SprintSpeedRule rule = skillsExtended ? config.skillsExtended.whoseSprintSpeed : SprintSpeedRule.both;
            if (rule == SprintSpeedRule.skillsExtended || (multiplier == 1f && rule == SprintSpeedRule.both)) return;

            PmcSkills.Enable();
            SpeedGainHook.Multiplier = skills => HasMultipliedSpeed(skills.Strength) ? multiplier : 1f;
            SpeedGainHook.IgnoreOtherMods = rule == SprintSpeedRule.thisMod;
            Hooks.Enable(new GameSpeedHook(), new SpeedGainHook(), new SpeedLimiterHook());
        }

        private static bool HasMultipliedSpeed(Skill strength)
        {
            return PmcSkills.Owns(strength) || (ConfigHandler.GetAthleticsConfig() is { enable: true, affectsPlayerScav: true } && PlayerScavSkills.Owns(strength));
        }

        //Names of bonuses, or of a skill and one of its bonuses such as Shotgun.WeaponReloadBuff
        private static void Parse(Dictionary<string, float> config)
        {
            foreach (KeyValuePair<string, float> entry in config)
            {
                string[] parts = entry.Key.Split('.');
                if (!Enum.TryParse(parts[^1], out EBuffId bonus) || parts.Length > 2)
                {
                    Plugin.LogSource.LogWarning($"There's no skill buff called {entry.Key}, its multiplier will be ignored");
                }
                else if (parts.Length == 1) everywhere[bonus] = entry.Value;
                else if (Enum.TryParse(parts[0], out ESkillId skill)) ofOneSkill[(skill, bonus)] = entry.Value;
                else Plugin.LogSource.LogWarning($"There's no skill called {parts[0]}, the multiplier of {entry.Key} will be ignored");
            }
        }
    }
}
