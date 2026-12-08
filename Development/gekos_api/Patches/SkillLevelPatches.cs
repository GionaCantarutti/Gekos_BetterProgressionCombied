using EFT;
using EFT.Hideout;
using gekos_api.Logic;
using HarmonyLib;
using SPT.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace gekos_api.Patches
{
    //Adds the allocated points to the level of the PMC's skills
    class AdditionalSkillLevels : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            //Level is declared on the base class, which weapon masteries share
            return AccessTools.PropertyGetter(typeof(BaseSkill), nameof(BaseSkill.Level));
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
            return AccessTools.GetDeclaredConstructors(typeof(Profile), false).Single(c => c.GetParameters().Length == 1);
        }

        [PatchPostfix]
        static void Postfix(Profile __instance)
        {
            SkillPointsState.Register(__instance);
        }
    }

    //Decides whether reading a level gives the native one or the one including allocated points.
    //XP calculations need the native level while bonuses need the total one, and the two call into each other,
    //so every patched method restores whatever was in effect before it, even if it throws
    static class LevelMode
    {
        [ThreadStatic]
        private static bool native;

        public static bool Native => native;

        public static void Apply()
        {
            var harmony = new Harmony("gekos_api.levelmode");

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

            var restore = new HarmonyMethod(typeof(LevelMode), nameof(Restore));

            foreach (MethodBase method in usingNative)
            {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(LevelMode), nameof(EnterNative)), finalizer: restore);
            }

            foreach (MethodBase method in usingTotal)
            {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(LevelMode), nameof(EnterTotal)), finalizer: restore);
            }

            //The game stops giving XP to a skill past level 50, which has to be judged on the native level
            harmony.Patch(AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules)),
                transpiler: new HarmonyMethod(typeof(LevelMode), nameof(JudgeXpStopOnNativeLevel)));
        }

        private static void EnterNative(out bool __state)
        {
            __state = native;
            native = true;
        }

        private static void EnterTotal(out bool __state)
        {
            __state = native;
            native = false;
        }

        private static void Restore(bool __state)
        {
            native = __state;
        }

        private static IEnumerable<CodeInstruction> JudgeXpStopOnNativeLevel(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo level = AccessTools.PropertyGetter(typeof(BaseSkill), nameof(BaseSkill.Level));
            MethodInfo nativeLevel = AccessTools.Method(typeof(SkillPointsState), nameof(SkillPointsState.NativeLevel));

            int replaced = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(level))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = nativeLevel;
                    replaced++;
                }
                yield return instruction;
            }

            if (replaced != 1)
            {
                Plugin.LogSource.LogError($"Expected to find one level check in Skill.UpdateRules but found {replaced}, XP past level 51 may not work correctly");
            }
        }
    }
}
