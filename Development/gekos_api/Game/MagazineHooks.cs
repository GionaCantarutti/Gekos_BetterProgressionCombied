using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;

namespace gekos_api.Game
{
    //Gets the time per round the game came up with, the time it started from and the modifier of the magazine
    delegate float MagazineTimeRule(float gameTime, float baseTime, float magazineModifier);

    //Lets a feature decide how long it takes to load a round into a magazine
    class LoadMagazineHook : ModulePatch
    {
        public static MagazineTimeRule Time;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.LoadMagazineProcess), false)
                .Single(c => c.GetParameters().Any(p => p.Name == "loadOneAmmoSpeed"));
        }

        [PatchPrefix]
        private static void Prefix(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            if (Time != null) loadOneAmmoSpeed = Time(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseLoadTime, magazine.LoadUnloadModifier);
        }
    }

    //Same as above but for unloading
    class UnloadMagazineHook : ModulePatch
    {
        public static MagazineTimeRule Time;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.UnloadMagazineProcess), false)
                .Single(c => c.GetParameters().Any(p => p.Name == "loadOneAmmoSpeed"));
        }

        [PatchPrefix]
        private static void Prefix(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            if (Time != null) loadOneAmmoSpeed = Time(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseUnloadTime, magazine.LoadUnloadModifier);
        }
    }

    //Checking shares its time with the animation, and both are set in the middle of the method. Because of that a feature can't
    //set the time, but it can swap the bonus for another one that is only in effect while the method runs
    class CheckMagazineHook : ModulePatch
    {
        //Gets the modifier of the magazine and the actual bonus
        public static Func<float, float, float> Bonus;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.InventoryCheckMagazine));
        }

        [PatchPrefix]
        private static void Prefix(Player.PlayerInventoryController __instance, Magazine magazine, out float? __state)
        {
            __state = null;
            if (Bonus == null) return;
            try
            {
                SkillManager.FloatBuff buff = __instance.Profile.Skills.MagDrillsInventoryCheckSpeed;
                float original = buff.Value;
                buff.Value = Bonus(magazine.CheckTimeModifier, original);
                __state = original;
            }
            catch (Exception e)
            {
                Hooks.Failed("adjust the time it takes to check a magazine", e);
            }
        }

        [PatchFinalizer]
        private static void Finalizer(Player.PlayerInventoryController __instance, float? __state)
        {
            if (__state.HasValue) __instance.Profile.Skills.MagDrillsInventoryCheckSpeed.Value = __state.Value;
        }
    }
}
