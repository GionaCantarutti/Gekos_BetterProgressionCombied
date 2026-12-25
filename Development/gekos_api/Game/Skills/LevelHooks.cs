using EFT;
using EFT.Hideout;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game.Skills
{
    delegate void LevelReadHandler(Skill skill, ref int level);

    //Lets features change the level that the game sees for a skill
    class LevelReadHook : ModulePatch
    {
        //Called every time the game reads a level, so whatever listens has to be fast
        public static event LevelReadHandler LevelRead;

        protected override MethodBase GetTargetMethod()
        {
            //The compiler copied the body of the Level getter into most of its callers, so patching the getter does nothing.
            //All of those copies still call this virtual method. Weapon masteries and FakeSkill have their own version of it
            return AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.GetLevelForValue));
        }

        [PatchPostfix]
        private static void Postfix(BaseSkill __instance, ref int __result)
        {
            if (LevelMode.Native) return;
            if (__instance is Skill skill) LevelRead?.Invoke(skill, ref __result);
        }
    }

    //Decides whether reading a level gives the native one or the one that features have changed.
    //XP calculations need the native level while bonuses need the total one, and the two call into each other,
    //so every hooked method restores whatever was in effect before it, even if it throws
    static class LevelMode
    {
        [ThreadStatic]
        private static bool native;

        public static bool Native
        {
            get => native;
            set => native = value;
        }

        //Returns what to restore afterwards
        public static bool Switch(bool toNative)
        {
            bool previous = native;
            native = toNative;
            return previous;
        }

        //Without all of these the added levels would corrupt XP gains.
        //They are separate classes so that the build can check each one of them against the game
        public static ModulePatch[] Hooks() => new ModulePatch[]
        {
            new NativeInLevelExp(), new NativeInBaseProgress(), new NativeInProgressValue(), new NativeInLevelProgress(),
            new NativeInFirstLevelsExp(), new NativeInLobbyExp(), new NativeInXpGain(), new NativeInServerUpdate(), new NativeInWorkout(),
            new TotalInLevelUp(), new TotalInBonuses(), new KeepEarningXp()
        };
    }

    class NativeInLevelExp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.LevelExp));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInBaseProgress : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.BaseProgress));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInProgressValue : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.PropertyGetter(typeof(Skill), nameof(Skill.ProgressValue));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInLevelProgress : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.PropertyGetter(typeof(BaseSkill), nameof(BaseSkill.LevelProgress));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInFirstLevelsExp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.CalculateExpOnFirstLevels));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInLobbyExp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.CalculateRealEarnedExpForLobby));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class NativeInXpGain : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.OnTrigger));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    //Server updates are compared against a temporary copy of the skills that has no allocated points.
    //Comparing total levels would announce a level up on every single update
    class NativeInServerUpdate : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.UpdateFromAnother));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    //The hideout gym stops giving XP to elite skills and scales XP by level
    class NativeInWorkout : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WorkoutBehaviour), nameof(WorkoutBehaviour.CalculateExperience));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(true);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    //A native level up happens in the middle of XP calculations, but whatever reacts to it needs the total level
    class TotalInLevelUp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.LevelChanged));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = LevelMode.Switch(false);
        [PatchFinalizer] private static void Finalizer(bool __state) => LevelMode.Native = __state;
    }

    class TotalInBonuses : ModulePatch
    {
        [ThreadStatic]
        private static bool running;

        public static bool Running => running;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Skill), nameof(Skill.UpdateRules));

        [PatchPrefix]
        private static void Prefix(out (bool native, bool running) __state)
        {
            __state = (LevelMode.Switch(false), running);
            running = true;
        }

        [PatchFinalizer]
        private static void Finalizer((bool native, bool running) __state)
        {
            LevelMode.Native = __state.native;
            running = __state.running;
        }
    }

    //UpdateRules stops a skill past level 50 from earning XP by unsubscribing it, going by its total level.
    //That has to be judged on the native level instead. Other callers unsubscribe skills for their own reasons
    class KeepEarningXp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BaseSkill), nameof(BaseSkill.Unsubscribe));

        [PatchPrefix]
        private static bool Prefix(BaseSkill __instance)
        {
            return !TotalInBonuses.Running || __instance.NativeLevel() > 50;
        }
    }
}
