using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using gekos_api.Logic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;

namespace gekos_api.Patches
{
    //The game subtracts the Mag Drills bonus from the time magazine actions take, so a high enough bonus
    //makes them take no time or even a negative one. This makes the bonus divide the time instead
    class LoadMagazineSpeed : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.LoadMagazineProcess), false)
                .Single(c => c.GetParameters().Any(p => p.Name == "loadOneAmmoSpeed"));
        }

        [PatchPrefix]
        private static void Prefix(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            loadOneAmmoSpeed = SkillMath.ConvertVanillaMagazineTime(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseLoadTime, magazine.LoadUnloadModifier);
        }
    }

    class UnloadMagazineSpeed : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.UnloadMagazineProcess), false)
                .Single(c => c.GetParameters().Any(p => p.Name == "loadOneAmmoSpeed"));
        }

        [PatchPrefix]
        private static void Prefix(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            loadOneAmmoSpeed = SkillMath.ConvertVanillaMagazineTime(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseUnloadTime, magazine.LoadUnloadModifier);
        }
    }

    //Checking shares its time with the animation, and both are set in the middle of the method. The bonus gets
    //swapped, only while the method runs, for the one that makes the game's formula give the time we want
    class CheckMagazineSpeed : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.InventoryCheckMagazine));
        }

        [PatchPrefix]
        private static void Prefix(Player.PlayerInventoryController __instance, Magazine magazine, out float? __state)
        {
            __state = null;
            try
            {
                SkillManager.FloatBuff buff = __instance.Profile.Skills.MagDrillsInventoryCheckSpeed;
                float original = buff.Value;
                buff.Value = SkillMath.EquivalentVanillaBonus(magazine.CheckTimeModifier, original);
                __state = original;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to adjust the time it takes to check a magazine: {e}");
            }
        }

        [PatchFinalizer]
        private static void Finalizer(Player.PlayerInventoryController __instance, float? __state)
        {
            if (__state.HasValue) __instance.Profile.Skills.MagDrillsInventoryCheckSpeed.Value = __state.Value;
        }
    }
}
