using EFT;
using EFT.Hideout;
using gekos_api.Logic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;

namespace gekos_api.Patches
{
    //Adds the allocated points to the level of the PMC's skills
    class AdditionalSkillLevels : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            //The compiler copied the body of the Level getter into most of its callers, so patching the getter does nothing.
            //All of those copies still call this virtual method. Weapon masteries and FakeSkill have their own version of it
            return AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.GetLevelForValue));
        }

        [PatchPostfix]
        static void Postfix(BaseSkill __instance, ref int __result)
        {
            if (LevelMode.Native) return;
            if (!(__instance is Skill skill)) return;

            float allocated = SkillPointsState.Allocated(skill.Id);
            if (allocated <= 0 || !SkillPointsState.IsOwned(skill)) return;

            __result = SkillMath.EffectiveLevel(__result, allocated);
        }
    }

    //Keeps track of which profile every set of skills belongs to
    class ProfileRegistration : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(Profile), new[] { typeof(ProfileDescriptor) });
        }

        [PatchPostfix]
        static void Postfix(Profile __instance)
        {
            try
            {
                SkillPointsState.Register(__instance);
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to register a profile: {e}");
            }
        }
    }

    //Decides whether reading a level gives the native one or the one including allocated points.
    //XP calculations need the native level while bonuses need the total one, and the two call into each other,
    //so every patched method restores whatever was in effect before it, even if it throws
    static class LevelMode
    {
        [ThreadStatic]
        private static bool native;

        public static bool Native
        {
            get => native;
            set => native = value;
        }

        public static void Apply()
        {
            MethodBase[] usingNative =
            {
                AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.LevelExp)),
                AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.BaseProgress)),
                AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.ProgressValue)),
                AccessTools.PropertyGetter(typeof(BaseSkill), nameof(BaseSkill.LevelProgress)),
                AccessTools.Method(typeof(Skill), nameof(Skill.CalculateExpOnFirstLevels)),
                AccessTools.Method(typeof(Skill), nameof(Skill.CalculateRealEarnedExpForLobby)),
                AccessTools.Method(typeof(Skill), nameof(Skill.OnTrigger)),
                //Server updates are compared against a temporary copy of the skills that has no allocated points.
                //Comparing total levels would announce a level up on every single update
                AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.UpdateFromAnother)),
                //The hideout gym stops giving XP to elite skills and scales XP by level
                AccessTools.Method(typeof(WorkoutBehaviour), nameof(WorkoutBehaviour.CalculateExperience))
            };

            MethodBase[] usingTotal =
            {
                //A native level up happens in the middle of XP calculations, but whatever reacts to it needs the total level
                AccessTools.Method(typeof(Skill), nameof(Skill.LevelChanged)),
                AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules))
            };

            foreach (MethodBase method in usingNative) new UseNativeLevel(method).Enable();
            foreach (MethodBase method in usingTotal) new UseTotalLevel(method).Enable();

            new TrackUpdateRules().Enable();
            new KeepEarningXp().Enable();
        }
    }

    class UseNativeLevel(MethodBase target) : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => target;

        [PatchPrefix]
        private static void Prefix(out bool __state)
        {
            __state = LevelMode.Native;
            LevelMode.Native = true;
        }

        [PatchFinalizer]
        private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class UseTotalLevel(MethodBase target) : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => target;

        [PatchPrefix]
        private static void Prefix(out bool __state)
        {
            __state = LevelMode.Native;
            LevelMode.Native = false;
        }

        [PatchFinalizer]
        private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class TrackUpdateRules : ModulePatch
    {
        [ThreadStatic]
        private static bool running;

        public static bool Running => running;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules));

        [PatchPrefix]
        private static void Prefix(out bool __state)
        {
            __state = running;
            running = true;
        }

        [PatchFinalizer]
        private static void Finalizer(bool __state) => running = __state;
    }

    //UpdateRules stops a skill past level 50 from earning XP by unsubscribing it, going by its total level.
    //That has to be judged on the native level instead. Other callers unsubscribe skills for their own reasons
    class KeepEarningXp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.Unsubscribe));

        [PatchPrefix]
        private static bool Prefix(BaseSkill __instance)
        {
            return !TrackUpdateRules.Running || SkillPointsState.NativeLevel(__instance) > 50;
        }
    }
}
