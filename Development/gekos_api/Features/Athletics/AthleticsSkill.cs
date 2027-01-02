using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace gekos_api.Features.Athletics
{
    //Splits Strength in two. Speed and jumping go by the level of Athletics, which also reduces inertia
    static class AthleticsSkill
    {
        //Neither the game nor any mod we know of uses these
        public const ESkillId ID = ESkillId.Taskperformance;
        public const string CLASSIC_MOVEMENT = "com.boogle.classicmovement";
        private const EBuffId INERTIA = EBuffId.MetabolismPhysicsForget2;
        private const EBuffId INERTIA_ELITE = EBuffId.PerceptionFov;

        private static AthleticsConfig config;
        private static bool reducesInertia;
        private static bool reportedConflict;

        //Has to be enabled after skill points, so that they are done with the level of Strength when it gets replaced
        public static void Enable(AthleticsConfig athletics)
        {
            config = athletics;
            //Classic Movement has its own inertia
            InertiaChoice choice = ConfigHandler.GetSkillsConfig().classicMovement.athleticsChangesInertia;
            reducesInertia = choice == InertiaChoice.always || (choice == InertiaChoice.automatic && !Plugin.IsInstalled(CLASSIC_MOVEMENT));

            PmcSkills.Enable();
            if (config.affectsPlayerScav) PlayerScavSkills.Enable();
            Hooks.Enable([.. SpeedCalculation.Hooks(), new LevelChangedHook(), new SkillsCreatedHook()]);
            if (reducesInertia) Hooks.Enable(new InertiaHook());

            SkillBlockedHook.Skill = ID;
            SkillBlockedHook.SameAs = ESkillId.Strength;
            Hooks.Enable(new SkillBlockedHook());

            SkillsCreatedHook.Created += AddTo;
            LevelReadHook.LevelRead += ChangeLevel;
            BonusesHook.Calculated += FollowStrength;
            LevelChangedHook.Changed += LevelChanged;
            InertiaHook.Rule = ReduceInertia;
            PmcSkills.Loading += _ => AddIcons();
        }

        //The PMC always does, the player's Scav only if it was turned on and bots never do. For those that don't, Strength keeps doing everything
        public static bool HasOwnLevel(Skill skill) => PmcSkills.Owns(skill) || (config.affectsPlayerScav && PlayerScavSkills.Owns(skill));

        public static Skill Of(SkillManager skills) => skills.Find(ID);

        //Other mods can change the bonuses of Strength, or even add skills of their own.
        //Whatever they did to the bonuses that we need still applies, but there's nothing to split if those are gone
        private static void AddTo(SkillManager skills)
        {
            Skill strength = skills.Strength;
            SkillManager.Buff jump = strength?.Bonus(EBuffId.StrengthBuffJumpHeightInc);
            SkillManager.Buff speed = strength?.Bonus(EBuffId.StrengthBuffSprintSpeedInc);

            if (jump == null || speed == null || Of(skills) != null)
            {
                if (!reportedConflict) Plugin.LogSource.LogWarning("Another mod changes Strength in a way that doesn't work with Athletics, so Athletics is disabled");
                reportedConflict = true;
                return;
            }

            strength.TakeBonus(jump);
            strength.TakeBonus(speed);
            var bonuses = new List<SkillManager.Buff> { speed, jump };
            if (reducesInertia) bonuses.Add(AddedSkills.NewBonus(INERTIA, config.inertiaReductionPerLevel));
            if (reducesInertia && config.eliteRemovesInertia) bonuses.Add(AddedSkills.NewEliteBonus(INERTIA_ELITE));
            skills.AddAfter(strength, ID, bonuses);
        }

        private static void ChangeLevel(Skill skill, ref int level)
        {
            if (skill.Id == ESkillId.Strength)
            {
                if (!SpeedCalculation.Running || !HasOwnLevel(skill)) return;
                Skill athletics = Of(skill.SkillManager);
                if (athletics != null) level = athletics.Level;
            }
            //Everyone else only has a level of Strength, and it keeps doing everything for them
            else if (skill.Id == ID && skill.IsReal() && !HasOwnLevel(skill))
            {
                level = skill.SkillManager.Strength.Level;
            }
        }

        //Whatever boosts Strength for a while, such as a stimulant, does the same to Athletics
        private static void FollowStrength(Skill skill)
        {
            if (skill.Id != ESkillId.Strength || !skill.IsReal()) return;
            Skill athletics = Of(skill.SkillManager);
            if (athletics == null) return;

            //Setting it also recalculates the bonuses
            if (athletics.Buff != skill.Buff) athletics.Buff = skill.Buff;
            else athletics.UpdateRules();
        }

        private static void LevelChanged(Skill skill)
        {
            if (skill.Id != ID || !HasOwnLevel(skill)) return;
            skill.AnnounceLevelUp();

            Player player = Characters.InCurrentRaid();
            if (player != null && player.Skills.Pointer == skill.OwnerPointer()) Movement.Recalculate(player);
        }

        private static float ReduceInertia(SkillManager skills, float inertia, float weight, Vector2 overweightLimits)
        {
            Skill athletics = Of(skills);
            if (athletics == null || !HasOwnLevel(athletics)) return inertia;

            return InertiaMath.Reduce(inertia, athletics.BonusValue(INERTIA), athletics.HasEliteBonus(INERTIA_ELITE), weight, overweightLimits.x, overweightLimits.y);
        }

        private static void AddIcons()
        {
            try
            {
                AddedSkills.SetIcon(ID, EmbeddedSprite.Load("athletics.png"));
                AddedSkills.CopyIcon(EBuffId.CovertMovementSpeed, INERTIA);
                AddedSkills.CopyIcon(EBuffId.CovertMovementSpeed, INERTIA_ELITE);
            }
            catch (Exception e)
            {
                Hooks.Failed("add the icons of Athletics", e);
            }
        }
    }
}
