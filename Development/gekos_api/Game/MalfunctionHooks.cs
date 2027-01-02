using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game
{
    //Lets a feature change how likely malfunctions of the player's weapon are. Geko's Better Malfunctions replaces the chance, so this has to come after it
    class MalfunctionChanceHook : ModulePatch
    {
        public static Func<Player, float> Multiplier;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.GetTotalMalfunctionChance));
        }

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Player.FirearmController __instance, ref float __result)
        {
            try
            {
                if (Multiplier != null && __instance._player.IsYourPlayer) __result *= Multiplier(__instance._player);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the chance of a malfunction", e);
            }
        }
    }

    //A shot of the player is about to cause a malfunction. This also includes the ones that don't depend on the chance, such as at very high heat
    class MalfunctionHook : ModulePatch
    {
        //Returns true if it doesn't happen
        public static Func<Player, bool> Prevent;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.GetMalfunctionState));
        }

        [PatchPostfix]
        private static void Postfix(Player.FirearmController __instance, ref Weapon.EMalfunctionState __result)
        {
            if (__result == Weapon.EMalfunctionState.None) return;
            try
            {
                if (Prevent != null && __instance._player.IsYourPlayer && Prevent(__instance._player)) __result = Weapon.EMalfunctionState.None;
            }
            catch (Exception e)
            {
                Hooks.Failed("prevent a malfunction", e);
            }
        }
    }

    //Lets a feature keep the player's weapon from getting hotter
    class WeaponHeatHook : ModulePatch
    {
        public static Func<bool> StaysCool;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Weapon), nameof(Weapon.OnShot));
        }

        [PatchPrefix]
        private static void Prefix(Weapon __instance, ref float ammoHeatFactor)
        {
            try
            {
                if (StaysCool?.Invoke() != true || !Singleton<GameWorld>.Instantiated) return;
                Item inHands = Singleton<GameWorld>.Instance.MainPlayer?.HandsController?.Item;
                if (inHands != null && inHands.Pointer == __instance.Pointer) ammoHeatFactor = 0f;
            }
            catch (Exception e)
            {
                Hooks.Failed("keep a weapon from heating up", e);
            }
        }
    }

    static class Notifications
    {
        public static void Show(string text) => NotificationManager.DisplayMessageNotification(text);
    }
}
